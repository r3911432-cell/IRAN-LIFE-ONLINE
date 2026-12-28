using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed partial class CareerStore
{
    public async Task<MissionSnapshot> GetMissionSnapshotAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);
            if (!existed)
            {
                _careers[accountId] = career;
                await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            }

            return BuildMissionSnapshot(career);
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<MissionActionResult> StartMissionAsync(
        Guid accountId,
        string? missionId,
        CancellationToken cancellationToken = default)
    {
        if (!MissionCatalog.TryGet(missionId, out var definition))
        {
            var current = await GetMissionSnapshotAsync(accountId, cancellationToken);
            return MissionFailure("unknown_mission", "That mission is not available.", current);
        }

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);
            var completed = career.CompletedMissionIds ?? Array.Empty<string>();

            if (completed.Contains(definition.MissionId, StringComparer.OrdinalIgnoreCase))
            {
                return MissionFailure(
                    "mission_already_completed",
                    "This mission has already been completed on this account.",
                    BuildMissionSnapshot(career));
            }

            if (career.ActiveMissionId is not null)
            {
                if (string.Equals(
                        career.ActiveMissionId,
                        definition.MissionId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return MissionSuccess(BuildMissionSnapshot(career));
                }

                return MissionFailure(
                    "mission_already_active",
                    "Finish or cancel your active mission before starting another.",
                    BuildMissionSnapshot(career));
            }

            var updated = career with
            {
                ActiveMissionId = definition.MissionId,
                NextMissionObjectiveIndex = 0,
                LastMissionProgressAtUtc = DateTimeOffset.UtcNow
            };

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            return MissionSuccess(BuildMissionSnapshot(updated));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<MissionActionResult> CompleteMissionObjectiveAsync(
        Guid accountId,
        string? objectiveId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);

            if (career.ActiveMissionId is null ||
                !MissionCatalog.TryGet(career.ActiveMissionId, out var definition))
            {
                return MissionFailure(
                    "no_active_mission",
                    "Accept a mission before completing its objectives.",
                    BuildMissionSnapshot(career));
            }

            if (career.NextMissionObjectiveIndex < 0 ||
                career.NextMissionObjectiveIndex >= definition.Objectives.Length)
            {
                return MissionFailure(
                    "mission_state_invalid",
                    "The mission progress is invalid. Cancel it and accept it again.",
                    BuildMissionSnapshot(career));
            }

            var expected = definition.Objectives[career.NextMissionObjectiveIndex];
            if (!string.Equals(
                    expected.ObjectiveId,
                    objectiveId,
                    StringComparison.OrdinalIgnoreCase))
            {
                return MissionFailure(
                    "wrong_mission_objective",
                    "Reach the current mission objective first.",
                    BuildMissionSnapshot(career));
            }

            var isFinalObjective =
                career.NextMissionObjectiveIndex == definition.Objectives.Length - 1;
            var completedIds = career.CompletedMissionIds ?? Array.Empty<string>();
            var updatedCompletedIds = isFinalObjective
                ? completedIds.Append(definition.MissionId)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray()
                : completedIds;

            var updated = career with
            {
                WalletBalance = (int)Math.Min(
                    MaximumBalance,
                    (long)career.WalletBalance + expected.Reward),
                ActiveMissionId = isFinalObjective ? null : career.ActiveMissionId,
                NextMissionObjectiveIndex = isFinalObjective
                    ? 0
                    : career.NextMissionObjectiveIndex + 1,
                LastMissionProgressAtUtc = isFinalObjective
                    ? null
                    : DateTimeOffset.UtcNow,
                CompletedMissionIds = updatedCompletedIds,
                LastCompletedMissionId = isFinalObjective
                    ? definition.MissionId
                    : career.LastCompletedMissionId
            };

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);

            return new MissionActionResult(
                true,
                null,
                null,
                BuildMissionSnapshot(updated),
                expected.Reward,
                isFinalObjective);
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<MissionActionResult> CancelMissionAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);

            if (career.ActiveMissionId is null)
            {
                return MissionFailure(
                    "no_active_mission",
                    "There is no active mission to cancel.",
                    BuildMissionSnapshot(career));
            }

            var updated = career with
            {
                ActiveMissionId = null,
                NextMissionObjectiveIndex = 0,
                LastMissionProgressAtUtc = null
            };

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            return MissionSuccess(BuildMissionSnapshot(updated));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    private static MissionSnapshot BuildMissionSnapshot(StoredCareer career)
    {
        MissionDefinition? definition = null;
        MissionObjectiveDefinition? objective = null;
        var completed = career.CompletedMissionIds ?? Array.Empty<string>();

        if (career.ActiveMissionId is not null &&
            MissionCatalog.TryGet(career.ActiveMissionId, out var found))
        {
            definition = found;
            if (career.NextMissionObjectiveIndex >= 0 &&
                career.NextMissionObjectiveIndex < definition.Objectives.Length)
            {
                objective = definition.Objectives[career.NextMissionObjectiveIndex];
            }
        }

        DateTimeOffset? availableAt = objective is null ||
            career.LastMissionProgressAtUtc is null
                ? null
                : career.LastMissionProgressAtUtc.Value.AddSeconds(
                    objective.MinimumSecondsBeforeCompletion);

        return new MissionSnapshot(
            career.WalletBalance,
            career.ActiveMissionId,
            definition?.Title,
            definition?.Description,
            career.NextMissionObjectiveIndex,
            definition?.Objectives.Length ?? 0,
            objective?.ObjectiveId,
            objective?.Description,
            objective?.X ?? 0f,
            objective?.Y ?? 0f,
            objective?.Z ?? 0f,
            objective?.Radius ?? 0f,
            availableAt,
            completed.ToArray(),
            career.LastCompletedMissionId);
    }

    private static MissionActionResult MissionSuccess(MissionSnapshot snapshot)
    {
        return new MissionActionResult(true, null, null, snapshot);
    }

    private static MissionActionResult MissionFailure(
        string code,
        string message,
        MissionSnapshot snapshot)
    {
        return new MissionActionResult(false, code, message, snapshot);
    }
}
