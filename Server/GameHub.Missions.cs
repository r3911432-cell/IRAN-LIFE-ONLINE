using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed partial class GameHub
{
    private static readonly TimeSpan MissionActionCooldown = TimeSpan.FromMilliseconds(650);

    private async Task HandleMissionAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "action", 24, out var action))
        {
            await SendErrorAsync(session, "invalid_mission_action",
                "A mission action is required.", cancellationToken);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if (now - session.LastMissionActionAt < MissionActionCooldown)
        {
            await SendErrorAsync(session, "mission_rate_limited",
                "Please wait before sending another mission action.", cancellationToken);
            return;
        }

        session.LastMissionActionAt = now;
        var normalizedAction = action.ToLowerInvariant();

        if (normalizedAction == "sync")
        {
            var snapshot = await _careers.GetMissionSnapshotAsync(
                session.State.PlayerId,
                cancellationToken);
            await SendMissionStateAsync(
                session,
                snapshot,
                rewardPaid: 0,
                missionCompleted: false,
                notice: "Mission progress loaded.",
                cancellationToken);
            return;
        }

        MissionActionResult result;
        string? notice;

        switch (normalizedAction)
        {
            case "start":
            {
                if (session.State.WorldId != "main" ||
                    session.State.InteriorId != "outdoor" ||
                    DistanceSquaredToPoint(session.State, 0f, 0f, 0f) >
                    MissionCatalog.All[0].BoardRadius * MissionCatalog.All[0].BoardRadius)
                {
                    await SendErrorAsync(session, "mission_board_required",
                        "Visit the mission board in the central square before accepting this mission.",
                        cancellationToken);
                    return;
                }

                if (!TryReadString(root, "missionId", 40, out var missionId) ||
                    !MissionCatalog.TryGet(missionId, out _))
                {
                    await SendErrorAsync(session, "unknown_mission",
                        "Choose an available mission from the mission board.", cancellationToken);
                    return;
                }

                if (IsPlayerInGroup(session.State.PlayerId))
                {
                    await SendErrorAsync(session, "group_job_active",
                        "Leave your work group before starting an individual story mission.",
                        cancellationToken);
                    return;
                }

                var career = await _careers.GetSnapshotAsync(
                    session.State.PlayerId,
                    cancellationToken);
                if (career.ActiveJobId is not null)
                {
                    await SendErrorAsync(session, "individual_job_active",
                        "Finish or cancel your active job before accepting a story mission.",
                        cancellationToken);
                    return;
                }

                result = await _careers.StartMissionAsync(
                    session.State.PlayerId,
                    missionId,
                    cancellationToken);
                notice = result.Succeeded
                    ? "Mission accepted. Follow the first objective."
                    : result.Error ?? "The mission could not be accepted.";
                break;
            }

            case "complete":
            {
                if (session.State.WorldId != "main" ||
                    session.State.InteriorId != "outdoor")
                {
                    await SendErrorAsync(session, "mission_area_unavailable",
                        "Story mission objectives are available in the main outdoor district.",
                        cancellationToken);
                    return;
                }

                if (!TryReadString(root, "objectiveId", 48, out var objectiveId))
                {
                    await SendErrorAsync(session, "invalid_mission_objective",
                        "A mission objective ID is required.", cancellationToken);
                    return;
                }

                var current = await _careers.GetMissionSnapshotAsync(
                    session.State.PlayerId,
                    cancellationToken);
                if (current.ActiveMissionId is null ||
                    !MissionCatalog.TryGet(current.ActiveMissionId, out var definition) ||
                    current.NextObjectiveId is null ||
                    !string.Equals(
                        current.NextObjectiveId,
                        objectiveId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    await SendErrorAsync(session, "wrong_mission_objective",
                        "Reach the current mission objective first.", cancellationToken);
                    return;
                }

                var expected = definition.Objectives[current.NextObjectiveIndex];
                if (DistanceSquaredToPoint(
                        session.State,
                        expected.X,
                        expected.Y,
                        expected.Z) > expected.Radius * expected.Radius)
                {
                    await SendErrorAsync(session, "mission_checkpoint_not_reached",
                        "Move inside the active mission checkpoint before completing it.",
                        cancellationToken);
                    return;
                }

                if (current.NextObjectiveAvailableAtUtc is not null &&
                    DateTimeOffset.UtcNow < current.NextObjectiveAvailableAtUtc.Value)
                {
                    await SendErrorAsync(session, "mission_objective_too_early",
                        "You reached the objective too quickly. Continue playing and try again shortly.",
                        cancellationToken);
                    return;
                }

                result = await _careers.CompleteMissionObjectiveAsync(
                    session.State.PlayerId,
                    objectiveId,
                    cancellationToken);
                notice = result.Succeeded
                    ? result.MissionCompleted
                        ? "Story mission completed!"
                        : "Objective completed. Continue to the next checkpoint."
                    : result.Error ?? "The mission objective was rejected.";
                break;
            }

            case "cancel":
                result = await _careers.CancelMissionAsync(
                    session.State.PlayerId,
                    cancellationToken);
                notice = result.Succeeded
                    ? "Mission cancelled. Previously paid rewards remain in your wallet."
                    : result.Error ?? "There is no active mission to cancel.";
                break;

            default:
                await SendErrorAsync(session, "invalid_mission_action",
                    "Supported mission actions are sync, start, complete and cancel.",
                    cancellationToken);
                return;
        }

        await SendMissionStateAsync(
            session,
            result.Mission,
            result.RewardPaid,
            result.MissionCompleted,
            notice,
            cancellationToken);

        if (!result.Succeeded)
        {
            await SendErrorAsync(
                session,
                result.ErrorCode ?? "mission_action_rejected",
                result.Error ?? "The mission action was rejected.",
                cancellationToken);
        }
    }

    private static Task SendMissionStateAsync(
        PlayerSession session,
        MissionSnapshot mission,
        int rewardPaid,
        bool missionCompleted,
        string? notice,
        CancellationToken cancellationToken)
    {
        return SendAsync(session, new
        {
            type = "missionState",
            mission,
            rewardPaid,
            missionCompleted,
            notice
        }, cancellationToken);
    }
}
