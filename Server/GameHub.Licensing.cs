using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed partial class GameHub
{
    private async Task HandleLicenseAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "action", 20, out var action))
        {
            await SendErrorAsync(session, "invalid_license_action",
                "A driving-license action is required.", cancellationToken);
            return;
        }

        if (!string.Equals(action, "sync", StringComparison.OrdinalIgnoreCase))
        {
            var now = DateTimeOffset.UtcNow;
            if (now - session.LastLicenseActionAt < TimeSpan.FromMilliseconds(750))
            {
                await SendErrorAsync(session, "license_rate_limited",
                    "Wait before sending another driving-test action.", cancellationToken);
                return;
            }

            session.LastLicenseActionAt = now;
        }

        switch (action.ToLowerInvariant())
        {
            case "sync":
            {
                var current = await _licenses.GetSnapshotAsync(
                    session.State.PlayerId, cancellationToken);
                session.HasDriverLicense = current.HasDriverLicense;
                await SendLicenseStateAsync(session, current, null, cancellationToken);
                return;
            }

            case "start":
            {
                if (!IsAtDrivingSchool(session.State))
                {
                    await SendErrorAsync(session, "driving_school_required",
                        "Visit the driving school in the Isfahan test district before starting the course.",
                        cancellationToken);
                    return;
                }

                var started = await _licenses.StartTestAsync(
                    session.State.PlayerId, cancellationToken);
                if (!started.Succeeded)
                {
                    await SendErrorAsync(session,
                        started.ErrorCode ?? "driving_test_start_failed",
                        started.Error ?? "The driving test could not be started.",
                        cancellationToken);
                }

                await SendLicenseStateAsync(
                    session,
                    started.Snapshot,
                    started.Succeeded ? "Driving test started. Follow the marked course checkpoints." : started.Error,
                    cancellationToken);
                return;
            }

            case "complete":
            {
                if (session.State.WorldId != "main" ||
                    session.State.InteriorId != "outdoor")
                {
                    await SendErrorAsync(session, "driving_test_area_unavailable",
                        "Driving-test checkpoints are available only in the outdoor city.", cancellationToken);
                    return;
                }

                if (!TryReadString(root, "objectiveId", 48, out var objectiveId))
                {
                    await SendErrorAsync(session, "driving_test_objective_required",
                        "A driving-test checkpoint ID is required.", cancellationToken);
                    return;
                }

                var current = await _licenses.GetSnapshotAsync(
                    session.State.PlayerId, cancellationToken);
                if (!current.TestInProgress ||
                    string.IsNullOrEmpty(current.NextObjectiveId) ||
                    !DrivingTestCatalog.TryGetNext(current.NextObjectiveIndex, out var expected))
                {
                    await SendErrorAsync(session, "driving_test_not_active",
                        "Start the driving test at the school first.", cancellationToken);
                    return;
                }

                if (!string.Equals(expected.ObjectiveId, objectiveId, StringComparison.OrdinalIgnoreCase))
                {
                    await SendErrorAsync(session, "driving_test_wrong_checkpoint",
                        "Reach the current driving-test checkpoint in order.", cancellationToken);
                    return;
                }

                if (DistanceSquaredToDrivingTestPoint(
                        session.State,
                        expected.X,
                        expected.Y,
                        expected.Z) > expected.Radius * expected.Radius)
                {
                    await SendErrorAsync(session, "driving_test_checkpoint_not_reached",
                        "Move into the marked driving-test checkpoint area.", cancellationToken);
                    return;
                }

                var completed = await _licenses.CompleteCheckpointAsync(
                    session.State.PlayerId, objectiveId, cancellationToken);
                if (!completed.Succeeded)
                {
                    await SendErrorAsync(session,
                        completed.ErrorCode ?? "driving_test_checkpoint_rejected",
                        completed.Error ?? "The driving-test checkpoint was not accepted.",
                        cancellationToken);
                }

                session.HasDriverLicense = completed.Snapshot.HasDriverLicense;
                var notice = completed.LicenseGranted
                    ? "Driving test passed. Your game driving license is now active."
                    : completed.Succeeded
                        ? "Checkpoint accepted. Continue to the next test marker."
                        : completed.Error;

                await SendLicenseStateAsync(
                    session, completed.Snapshot, notice, cancellationToken);
                return;
            }

            default:
                await SendErrorAsync(session, "unknown_license_action",
                    "Supported driving-license actions are sync, start and complete.",
                    cancellationToken);
                return;
        }
    }

    private static bool IsAtDrivingSchool(PlayerState state)
    {
        if (state.WorldId != "main" || state.InteriorId != "outdoor")
        {
            return false;
        }

        return DistanceSquaredToDrivingTestPoint(
            state,
            DrivingTestCatalog.SchoolX,
            DrivingTestCatalog.SchoolY,
            DrivingTestCatalog.SchoolZ) <=
            DrivingTestCatalog.SchoolRadius * DrivingTestCatalog.SchoolRadius;
    }

    private static float DistanceSquaredToDrivingTestPoint(
        PlayerState state,
        float x,
        float y,
        float z)
    {
        var dx = state.X - x;
        var dy = state.Y - y;
        var dz = state.Z - z;
        return (dx * dx) + (dy * dy) + (dz * dz);
    }

    private static Task SendLicenseStateAsync(
        PlayerSession session,
        DriverLicenseSnapshot snapshot,
        string? notice,
        CancellationToken cancellationToken)
    {
        return SendAsync(session, new
        {
            type = "licenseState",
            driverLicense = snapshot,
            notice
        }, cancellationToken);
    }
}
