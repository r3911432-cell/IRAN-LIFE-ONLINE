using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public static class CityLawCatalog
{
    // Coordinates are prototype gameplay points, not real-world locations.
    public const float PoliceStationX = -110f;
    public const float PoliceStationY = 0f;
    public const float PoliceStationZ = 110f;
    public const float PoliceStationRadius = 20f;

    public const float DetentionX = 120f;
    public const float DetentionY = 0f;
    public const float DetentionZ = 120f;

    public const float UrbanSpeedLimitKph = 55f;
    public const float UrbanSpeedZoneRadius = 120f;

    public const float ReleaseX = 0f;
    public const float ReleaseY = 0f;
    public const float ReleaseZ = 0f;
}

public sealed partial class GameHub
{
    private static readonly TimeSpan CityLawActionCooldown = TimeSpan.FromMilliseconds(650);

    private async Task HandleCityLawAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "action", 20, out var action))
        {
            await SendErrorAsync(session, "invalid_law_action",
                "A city-law action is required.", cancellationToken);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if (now - session.LastLawActionAt < CityLawActionCooldown)
        {
            await SendErrorAsync(session, "law_rate_limited",
                "Wait a moment before using another legal service.", cancellationToken);
            return;
        }

        session.LastLawActionAt = now;

        switch (action.ToLowerInvariant())
        {
            case "sync":
            {
                var snapshot = await _cityLaw.GetSnapshotAsync(
                    session.State.PlayerId, cancellationToken);
                session.DetainedUntilUtc = snapshot.DetentionUntilUtc;
                await SendCityLawStateAsync(session, snapshot, null, cancellationToken);
                return;
            }

            case "surrender":
            {
                if (session.State.WorldId != "main" ||
                    session.State.InteriorId != "outdoor" ||
                    DistanceSquaredToPoint(
                        session.State,
                        CityLawCatalog.PoliceStationX,
                        CityLawCatalog.PoliceStationY,
                        CityLawCatalog.PoliceStationZ) >
                    CityLawCatalog.PoliceStationRadius * CityLawCatalog.PoliceStationRadius)
                {
                    await SendErrorAsync(session, "police_station_required",
                        "Visit the city police service centre marker to process an open case.",
                        cancellationToken);
                    return;
                }

                var result = await _cityLaw.StartDetentionAsync(
                    session.State.PlayerId, cancellationToken);
                session.DetainedUntilUtc = result.Snapshot.DetentionUntilUtc;

                if (!result.Succeeded)
                {
                    await SendErrorAsync(
                        session,
                        result.ErrorCode ?? "case_processing_failed",
                        result.Error ?? "The city-law case could not be processed.",
                        cancellationToken);
                    await SendCityLawStateAsync(session, result.Snapshot, result.Error, cancellationToken);
                    return;
                }

                session.State = session.State with
                {
                    X = CityLawCatalog.DetentionX,
                    Y = CityLawCatalog.DetentionY,
                    Z = CityLawCatalog.DetentionZ,
                    Heading = 180f,
                    ActiveEmote = null
                };
                session.LastPositionAcceptedAt = DateTimeOffset.UtcNow;

                await SendAsync(session, new
                {
                    type = "positionCorrected",
                    x = session.State.X,
                    y = session.State.Y,
                    z = session.State.Z,
                    heading = session.State.Heading,
                    worldId = session.State.WorldId,
                    interiorId = session.State.InteriorId
                }, cancellationToken);
                await BroadcastAsync(
                    new { type = "playerMoved", player = session.State },
                    session.State.PlayerId,
                    cancellationToken);
                await SendCityLawStateAsync(session, result.Snapshot, result.Error, cancellationToken);
                return;
            }

            case "lawyer":
            {
                var result = await _cityLaw.AppealWithLawyerAsync(
                    session.State.PlayerId, cancellationToken);
                session.DetainedUntilUtc = result.Snapshot.DetentionUntilUtc;

                if (!result.Succeeded)
                {
                    await SendErrorAsync(
                        session,
                        result.ErrorCode ?? "lawyer_appeal_failed",
                        result.Error ?? "The lawyer appeal could not be processed.",
                        cancellationToken);
                    await SendCityLawStateAsync(session, result.Snapshot, result.Error, cancellationToken);
                    return;
                }

                if (!result.Snapshot.IsDetained &&
                    session.State.X == CityLawCatalog.DetentionX &&
                    session.State.Z == CityLawCatalog.DetentionZ)
                {
                    session.State = session.State with
                    {
                        X = CityLawCatalog.ReleaseX,
                        Y = CityLawCatalog.ReleaseY,
                        Z = CityLawCatalog.ReleaseZ,
                        Heading = 0f,
                        WorldId = WorldSafetyCatalog.MainWorldId,
                        InteriorId = WorldSafetyCatalog.OutdoorAreaId,
                        ActiveEmote = null
                    };
                    session.LastPositionAcceptedAt = DateTimeOffset.UtcNow;

                    await SendAsync(session, new
                    {
                        type = "positionCorrected",
                        x = session.State.X,
                        y = session.State.Y,
                        z = session.State.Z,
                        heading = session.State.Heading,
                        worldId = session.State.WorldId,
                        interiorId = session.State.InteriorId
                    }, cancellationToken);
                    await BroadcastAsync(
                        new { type = "playerMoved", player = session.State },
                        session.State.PlayerId,
                        cancellationToken);
                }

                await SendCityLawStateAsync(session, result.Snapshot, result.Error, cancellationToken);
                return;
            }

            default:
                await SendErrorAsync(session, "unknown_law_action",
                    "Supported city-law actions are sync, surrender and lawyer.",
                    cancellationToken);
                return;
        }
    }

    private static Task SendCityLawStateAsync(
        PlayerSession session,
        CityLawSnapshot snapshot,
        string? notice,
        CancellationToken cancellationToken)
    {
        return SendAsync(session, new
        {
            type = "lawState",
            law = snapshot,
            notice
        }, cancellationToken);
    }
}
