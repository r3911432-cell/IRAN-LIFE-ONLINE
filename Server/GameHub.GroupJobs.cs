using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed partial class GameHub
{
    private const int MaximumGroupJobMembers = 4;
    private static readonly TimeSpan GroupInviteLifetime = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan GroupActionCooldown = TimeSpan.FromMilliseconds(800);
    private readonly object _groupsLock = new();
    private readonly Dictionary<Guid, GroupJob> _groupJobs = new();
    private readonly Dictionary<Guid, Guid> _playerGroupIds = new();
    private readonly Dictionary<Guid, PendingGroupInvite> _pendingGroupInvites = new();
    private readonly Dictionary<Guid, DateTimeOffset> _lastGroupActionAt = new();

    private async Task HandleGroupJobAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "action", 24, out var action))
        {
            await SendErrorAsync(session, "invalid_group_action", "A group-job action is required.", cancellationToken);
            return;
        }

        var rateLimited = false;
        lock (_groupsLock)
        {
            var now = DateTimeOffset.UtcNow;
            if (_lastGroupActionAt.TryGetValue(session.State.PlayerId, out var previous) &&
                now - previous < GroupActionCooldown)
            {
                rateLimited = true;
            }
            else
            {
                _lastGroupActionAt[session.State.PlayerId] = now;
            }
        }

        if (rateLimited)
        {
            await SendErrorAsync(session, "group_rate_limited", "Please wait before sending another group action.", cancellationToken);
            return;
        }

        switch (action.ToLowerInvariant())
        {
            case "create":
                await CreateGroupJobAsync(session, root, cancellationToken);
                break;
            case "invite":
                await InviteGroupMemberAsync(session, root, cancellationToken);
                break;
            case "accept":
                await AcceptGroupInviteAsync(session, root, cancellationToken);
                break;
            case "decline":
                await DeclineGroupInviteAsync(session, cancellationToken);
                break;
            case "start":
                await StartGroupJobAsync(session, cancellationToken);
                break;
            case "complete":
                await CompleteGroupObjectiveAsync(session, root, cancellationToken);
                break;
            case "leave":
                await LeaveGroupJobAsync(session, cancellationToken);
                break;
            case "cancel":
                await CancelGroupJobAsync(session, cancellationToken);
                break;
            default:
                await SendErrorAsync(session, "invalid_group_action", "Supported group actions are create, invite, accept, decline, start, complete, leave and cancel.", cancellationToken);
                break;
        }
    }

    private async Task CreateGroupJobAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "jobId", 32, out var jobId) ||
            !JobCatalog.TryGet(jobId, out var definition))
        {
            await SendErrorAsync(session, "unknown_group_job", "Choose an available route for the group.", cancellationToken);
            return;
        }

        var activeMission = await _careers.GetMissionSnapshotAsync(
            session.State.PlayerId,
            cancellationToken);
        if (activeMission.ActiveMissionId is not null)
        {
            await SendErrorAsync(session, "mission_active",
                "Finish or cancel your active story mission before creating a work group.",
                cancellationToken);
            return;
        }

        var individualCareer = await _careers.GetSnapshotAsync(session.State.PlayerId, cancellationToken);
        if (individualCareer.ActiveJobId is not null)
        {
            await SendErrorAsync(session, "individual_job_active", "Finish or cancel your individual job before creating a group route.", cancellationToken);
            return;
        }

        if (!IsAtMainOutdoorDepot(session.State, definition))
        {
            await SendErrorAsync(session, "group_job_depot_required", "Move to the chosen job depot before creating a team.", cancellationToken);
            return;
        }

        GroupJob group;
        lock (_groupsLock)
        {
            if (_playerGroupIds.ContainsKey(session.State.PlayerId))
            {
                group = null!;
            }
            else
            {
                group = new GroupJob(Guid.NewGuid(), definition.JobId, session.State.PlayerId);
                _groupJobs.Add(group.GroupId, group);
                _playerGroupIds[session.State.PlayerId] = group.GroupId;
            }
        }

        if (group is null)
        {
            await SendErrorAsync(session, "already_in_group", "Leave your current group before creating another.", cancellationToken);
            return;
        }

        await SendGroupStateToMembersAsync(group, "Team created. Invite nearby players, then start the route.", cancellationToken);
    }

    private async Task InviteGroupMemberAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "targetDisplayName", 48, out var targetName))
        {
            await SendErrorAsync(session, "invalid_group_invite", "Enter the exact display name of a nearby player.", cancellationToken);
            return;
        }

        var matches = GetPlayers()
            .Where(player => string.Equals(player.State.DisplayName, targetName, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (matches.Length != 1)
        {
            await SendErrorAsync(session,
                matches.Length == 0 ? "group_target_unavailable" : "group_target_name_ambiguous",
                matches.Length == 0 ? "That player is not online." : "More than one online player has that display name. Ask them to choose a unique display name.",
                cancellationToken);
            return;
        }

        var target = matches[0];
        var targetId = target.State.PlayerId;
        if (targetId == session.State.PlayerId)
        {
            await SendErrorAsync(session, "group_target_unavailable", "That player is not available for an invite.", cancellationToken);
            return;
        }

        if (!AreCloseInSameArea(session.State, target.State, 20f))
        {
            await SendErrorAsync(session, "group_target_too_far", "Stand near the player before inviting them.", cancellationToken);
            return;
        }

        GroupJob? group;
        lock (_groupsLock)
        {
            group = GetGroupForPlayerLocked(session.State.PlayerId);
            if (group is null || group.LeaderPlayerId != session.State.PlayerId || group.Started ||
                _playerGroupIds.ContainsKey(targetId) || group.Members.Count >= MaximumGroupJobMembers)
            {
                group = null;
            }
            else
            {
                _pendingGroupInvites[targetId] = new PendingGroupInvite(
                    group.GroupId,
                    session.State.PlayerId,
                    DateTimeOffset.UtcNow.Add(GroupInviteLifetime));
            }
        }

        if (group is null)
        {
            await SendErrorAsync(session, "group_invite_not_allowed", "Only the team leader can invite players before the route starts. The team must have an open slot.", cancellationToken);
            return;
        }

        await SendAsync(target, new
        {
            type = "groupInvite",
            groupId = group.GroupId,
            jobId = group.JobId,
            jobTitle = JobCatalog.TryGet(group.JobId, out var job) ? job.Title : group.JobId,
            leaderPlayerId = session.State.PlayerId,
            leaderDisplayName = session.State.DisplayName,
            expiresAtUtc = DateTimeOffset.UtcNow.Add(GroupInviteLifetime)
        }, cancellationToken);
        await SendAsync(session, new
        {
            type = "groupNotice",
            notice = "Group invite sent to " + target.State.DisplayName + "."
        }, cancellationToken);
    }

    private async Task AcceptGroupInviteAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "groupId", 40, out var groupText) ||
            !Guid.TryParse(groupText, out var groupId))
        {
            await SendErrorAsync(session, "invalid_group_invite", "The invitation ID is invalid.", cancellationToken);
            return;
        }

        var missionCareer = await _careers.GetMissionSnapshotAsync(
            session.State.PlayerId,
            cancellationToken);
        if (missionCareer.ActiveMissionId is not null)
        {
            await SendErrorAsync(session, "mission_active",
                "Finish or cancel your active story mission before joining a work group.",
                cancellationToken);
            return;
        }

        var individualCareer = await _careers.GetSnapshotAsync(session.State.PlayerId, cancellationToken);
        if (individualCareer.ActiveJobId is not null)
        {
            await SendErrorAsync(session, "individual_job_active", "Finish or cancel your individual job before joining a group route.", cancellationToken);
            return;
        }

        GroupJob? group;
        lock (_groupsLock)
        {
            group = null;
            if (_pendingGroupInvites.TryGetValue(session.State.PlayerId, out var invitation) &&
                invitation.GroupId == groupId &&
                invitation.ExpiresAtUtc > DateTimeOffset.UtcNow &&
                _groupJobs.TryGetValue(groupId, out var candidate) &&
                !candidate.Started &&
                candidate.Members.Count < MaximumGroupJobMembers &&
                !_playerGroupIds.ContainsKey(session.State.PlayerId))
            {
                var leader = GetPlayers().FirstOrDefault(player => player.State.PlayerId == candidate.LeaderPlayerId);
                if (leader is not null && AreCloseInSameArea(session.State, leader.State, 20f))
                {
                    candidate.Members.Add(session.State.PlayerId);
                    _playerGroupIds[session.State.PlayerId] = candidate.GroupId;
                    group = candidate;
                }
            }

            _pendingGroupInvites.Remove(session.State.PlayerId);
        }

        if (group is null)
        {
            await SendErrorAsync(session, "group_invite_expired", "The invitation expired or the team is no longer available.", cancellationToken);
            return;
        }

        await SendGroupStateToMembersAsync(group, session.State.DisplayName + " joined the team.", cancellationToken);
    }

    private async Task DeclineGroupInviteAsync(
        PlayerSession session,
        CancellationToken cancellationToken)
    {
        lock (_groupsLock)
        {
            _pendingGroupInvites.Remove(session.State.PlayerId);
        }

        await SendAsync(session, new { type = "groupNotice", notice = "Group invitation declined." }, cancellationToken);
    }

    private async Task StartGroupJobAsync(
        PlayerSession session,
        CancellationToken cancellationToken)
    {
        GroupJob? group;
        lock (_groupsLock)
        {
            group = GetGroupForPlayerLocked(session.State.PlayerId);
            if (group is null || group.LeaderPlayerId != session.State.PlayerId ||
                group.Started || group.Members.Count < 2)
            {
                group = null;
            }
            else
            {
                var onlineMembers = group.Members
                    .Select(id => GetPlayers().FirstOrDefault(player => player.State.PlayerId == id))
                    .ToArray();
                var leader = onlineMembers.FirstOrDefault(player => player?.State.PlayerId == group.LeaderPlayerId);
                var allReady = leader is not null &&
                    onlineMembers.All(player => player is not null &&
                        AreCloseInSameArea(leader.State, player.State, 30f));
                if (!allReady || !JobCatalog.TryGet(group.JobId, out var definition) ||
                    !IsAtMainOutdoorDepot(leader!.State, definition))
                {
                    group = null;
                }
                else
                {
                    group.Started = true;
                    group.LastProgressAtUtc = DateTimeOffset.UtcNow;
                }
            }
        }

        if (group is null)
        {
            await SendErrorAsync(session, "group_not_ready", "A team needs at least two nearby players. The leader must be at the correct depot and everyone must be close.", cancellationToken);
            return;
        }

        await SendGroupStateToMembersAsync(group, "Group route started. Work together to reach each checkpoint.", cancellationToken);
    }

    private async Task CompleteGroupObjectiveAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (session.State.WorldId != "main" || session.State.InteriorId != "outdoor")
        {
            await SendErrorAsync(session, "group_job_area_unavailable", "Group route checkpoints are only available outdoors.", cancellationToken);
            return;
        }

        if (!TryReadString(root, "objectiveId", 48, out var objectiveId))
        {
            await SendErrorAsync(session, "invalid_group_objective", "A group checkpoint ID is required.", cancellationToken);
            return;
        }

        GroupJob? group;
        JobDefinition? definition;
        JobObjective? objective;
        Guid[] members;
        lock (_groupsLock)
        {
            group = GetGroupForPlayerLocked(session.State.PlayerId);
            definition = group is not null && JobCatalog.TryGet(group.JobId, out var found) ? found : null;
            objective = definition is not null && group is not null &&
                group.NextObjectiveIndex >= 0 && group.NextObjectiveIndex < definition.Objectives.Length
                ? definition.Objectives[group.NextObjectiveIndex]
                : null;

            if (group is null || !group.Started || group.IsProcessing ||
                objective is null ||
                !string.Equals(objective.ObjectiveId, objectiveId, StringComparison.OrdinalIgnoreCase))
            {
                group = null;
                members = Array.Empty<Guid>();
            }
            else if (DateTimeOffset.UtcNow < group.LastProgressAtUtc.AddSeconds(definition!.MinimumSecondsPerLeg) ||
                     DistanceSquaredToPoint(session.State, objective.X, objective.Y, objective.Z) > objective.Radius * objective.Radius)
            {
                group = null;
                members = Array.Empty<Guid>();
            }
            else
            {
                group.IsProcessing = true;
                members = group.Members.ToArray();
            }
        }

        if (group is null || definition is null || objective is null)
        {
            await SendErrorAsync(session, "group_checkpoint_not_ready", "The team must be on the active route, wait for the travel time, and reach the next checkpoint.", cancellationToken);
            return;
        }

        var isFinalObjective = group.NextObjectiveIndex == definition.Objectives.Length - 1;
        var baseShare = objective.Reward / members.Length;
        var remainder = objective.Reward % members.Length;
        var payouts = new Dictionary<Guid, int>();
        for (var index = 0; index < members.Length; index++)
        {
            payouts[members[index]] = baseShare + (index < remainder ? 1 : 0);
        }

        IReadOnlyDictionary<Guid, CareerSnapshot> paidSnapshots;
        try
        {
            paidSnapshots = await _careers.AwardGroupRewardsAsync(payouts, isFinalObjective, cancellationToken);
        }
        catch
        {
            lock (_groupsLock)
            {
                if (_groupJobs.TryGetValue(group.GroupId, out var current))
                {
                    current.IsProcessing = false;
                }
            }
            throw;
        }

        bool completed;
        lock (_groupsLock)
        {
            if (!_groupJobs.TryGetValue(group.GroupId, out var current))
            {
                return;
            }

            current.NextObjectiveIndex++;
            current.LastProgressAtUtc = DateTimeOffset.UtcNow;
            current.IsProcessing = false;
            completed = current.NextObjectiveIndex >= definition.Objectives.Length;
            if (completed)
            {
                _groupJobs.Remove(current.GroupId);
                foreach (var memberId in current.Members)
                {
                    _playerGroupIds.Remove(memberId);
                }
            }
        }

        foreach (var memberId in members)
        {
            var memberSession = GetPlayers().FirstOrDefault(player => player.State.PlayerId == memberId);
            if (memberSession is null)
            {
                continue;
            }

            if (paidSnapshots.TryGetValue(memberId, out var career))
            {
                await SendCareerStateAsync(memberSession, career, payouts[memberId], completed, "Group checkpoint reward paid.", cancellationToken);
            }

            if (completed)
            {
                await SendAsync(memberSession, new
                {
                    type = "groupJobState",
                    groupId = group.GroupId,
                    jobId = group.JobId,
                    jobTitle = definition.Title,
                    started = false,
                    completed = true,
                    nextObjectiveIndex = definition.Objectives.Length,
                    objectiveCount = definition.Objectives.Length,
                    members = members.Select(id =>
                    {
                        var known = GetPlayers().FirstOrDefault(player => player.State.PlayerId == id);
                        return new
                        {
                            playerId = id,
                            displayName = known?.State.DisplayName ?? string.Empty
                        };
                    }).ToArray(),
                    notice = "The group finished the route. Everyone received their share."
                }, cancellationToken);
            }
        }

        if (!completed)
        {
            GroupJob? updated;
            lock (_groupsLock)
            {
                _groupJobs.TryGetValue(group.GroupId, out updated);
            }
            if (updated is not null)
            {
                await SendGroupStateToMembersAsync(updated, "Team checkpoint cleared. Continue to the next stop.", cancellationToken);
            }
        }
    }

    private async Task LeaveGroupJobAsync(
        PlayerSession session,
        CancellationToken cancellationToken)
    {
        GroupJob? group;
        var busy = false;
        lock (_groupsLock)
        {
            group = GetGroupForPlayerLocked(session.State.PlayerId);
            if (group is not null && group.IsProcessing)
            {
                busy = true;
                group = null;
            }
            else
            {
                group = RemoveGroupMemberLocked(session.State.PlayerId);
            }
        }

        if (busy)
        {
            await SendErrorAsync(session, "group_checkpoint_processing", "Wait until the current checkpoint reward is processed before leaving.", cancellationToken);
            return;
        }

        if (group is null)
        {
            await SendErrorAsync(session, "not_in_group", "You are not in a group job.", cancellationToken);
            return;
        }

        if (group.Members.Count == 0)
        {
            lock (_groupsLock)
            {
                _groupJobs.Remove(group.GroupId);
            }
            await SendAsync(session, new { type = "groupJobState", completed = false, started = false, notice = "You left the empty team." }, cancellationToken);
            return;
        }

        await SendGroupStateToMembersAsync(group, session.State.DisplayName + " left the team.", cancellationToken);
        await SendAsync(session, new { type = "groupJobState", completed = false, started = false, notice = "You left the group job." }, cancellationToken);
    }

    private async Task CancelGroupJobAsync(
        PlayerSession session,
        CancellationToken cancellationToken)
    {
        GroupJob? group;
        lock (_groupsLock)
        {
            group = GetGroupForPlayerLocked(session.State.PlayerId);
            if (group is null || group.LeaderPlayerId != session.State.PlayerId || group.IsProcessing)
            {
                group = null;
            }
            else
            {
                _groupJobs.Remove(group.GroupId);
                foreach (var member in group.Members)
                {
                    _playerGroupIds.Remove(member);
                }
            }
        }

        if (group is null)
        {
            await SendErrorAsync(session, "group_cancel_not_allowed", "Only the team leader can cancel an idle group route.", cancellationToken);
            return;
        }

        foreach (var member in group.Members)
        {
            var memberSession = GetPlayers().FirstOrDefault(player => player.State.PlayerId == member);
            if (memberSession is not null)
            {
                await SendAsync(memberSession, new { type = "groupJobState", completed = false, started = false, notice = "The group leader cancelled the route." }, cancellationToken);
            }
        }
    }

    private async Task HandleGroupPlayerDisconnectedAsync(Guid playerId)
    {
        GroupJob? changedGroup;
        lock (_groupsLock)
        {
            _pendingGroupInvites.Remove(playerId);
            _lastGroupActionAt.Remove(playerId);
            changedGroup = RemoveGroupMemberLocked(playerId);
        }

        if (changedGroup is not null && changedGroup.Members.Count > 0)
        {
            await SendGroupStateToMembersAsync(changedGroup, "A player disconnected. The remaining team can continue.", CancellationToken.None);
        }
        else if (changedGroup is not null)
        {
            lock (_groupsLock)
            {
                _groupJobs.Remove(changedGroup.GroupId);
            }
        }

        lock (_economyRateLimitLock)
        {
            _lastEconomyActionAt.Remove(playerId);
        }

        RemovePropertyReturnPoint(playerId);
    }

    private GroupJob? RemoveGroupMemberLocked(Guid playerId)
    {
        if (!_playerGroupIds.Remove(playerId, out var groupId) ||
            !_groupJobs.TryGetValue(groupId, out var group))
        {
            return null;
        }

        group.Members.Remove(playerId);
        if (group.LeaderPlayerId == playerId && group.Members.Count > 0)
        {
            group.LeaderPlayerId = group.Members[0];
        }

        if (group.Members.Count == 0)
        {
            _groupJobs.Remove(groupId);
        }

        return group;
    }

    private bool IsPlayerInGroup(Guid playerId)
    {
        lock (_groupsLock)
        {
            return _playerGroupIds.ContainsKey(playerId);
        }
    }

    private GroupJob? GetGroupForPlayerLocked(Guid playerId)
    {
        return _playerGroupIds.TryGetValue(playerId, out var groupId) &&
            _groupJobs.TryGetValue(groupId, out var group)
                ? group
                : null;
    }

    private async Task SendGroupStateToMembersAsync(
        GroupJob group,
        string? notice,
        CancellationToken cancellationToken)
    {
        PlayerSession[] recipients = group.Members
            .Select(id => GetPlayers().FirstOrDefault(player => player.State.PlayerId == id))
            .Where(player => player is not null)
            .Cast<PlayerSession>()
            .ToArray();

        var definitionExists = JobCatalog.TryGet(group.JobId, out var definition);
        var objective = definitionExists && group.NextObjectiveIndex < definition!.Objectives.Length
            ? definition!.Objectives[group.NextObjectiveIndex]
            : null;

        var payload = new
        {
            type = "groupJobState",
            groupId = group.GroupId,
            jobId = group.JobId,
            jobTitle = definitionExists ? definition!.Title : group.JobId,
            leaderPlayerId = group.LeaderPlayerId,
            members = recipients.Select(player => new
            {
                playerId = player.State.PlayerId,
                displayName = player.State.DisplayName
            }).ToArray(),
            started = group.Started,
            completed = false,
            nextObjectiveIndex = group.NextObjectiveIndex,
            objectiveCount = definitionExists ? definition!.Objectives.Length : 0,
            objectiveId = objective?.ObjectiveId,
            objectiveDescription = objective?.Description,
            objectiveX = objective?.X ?? 0f,
            objectiveY = objective?.Y ?? 0f,
            objectiveZ = objective?.Z ?? 0f,
            objectiveRadius = objective?.Radius ?? 0f,
            notice
        };

        foreach (var recipient in recipients)
        {
            await SendAsync(recipient, payload, cancellationToken);
        }
    }

    private static bool AreCloseInSameArea(PlayerState first, PlayerState second, float radius)
    {
        return first.WorldId == second.WorldId &&
            first.InteriorId == second.InteriorId &&
            DistanceSquared(first, second) <= radius * radius;
    }

    private static bool IsAtMainOutdoorDepot(PlayerState state, JobDefinition definition)
    {
        return state.WorldId == "main" &&
            state.InteriorId == "outdoor" &&
            DistanceSquaredToPoint(state, definition.DepotX, definition.DepotY, definition.DepotZ) <=
            definition.DepotRadius * definition.DepotRadius;
    }

    private sealed class GroupJob(
        Guid groupId,
        string jobId,
        Guid leaderPlayerId)
    {
        public Guid GroupId { get; } = groupId;
        public string JobId { get; } = jobId;
        public Guid LeaderPlayerId { get; set; } = leaderPlayerId;
        public List<Guid> Members { get; } = [leaderPlayerId];
        public bool Started { get; set; }
        public bool IsProcessing { get; set; }
        public int NextObjectiveIndex { get; set; }
        public DateTimeOffset LastProgressAtUtc { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed record PendingGroupInvite(
        Guid GroupId,
        Guid LeaderPlayerId,
        DateTimeOffset ExpiresAtUtc);
}
