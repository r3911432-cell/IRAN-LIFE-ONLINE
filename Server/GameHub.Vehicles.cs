using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed partial class GameHub
{
    private const float MaximumVehicleWorldSpeedMetersPerSecond = 50f;
    private static readonly TimeSpan VehicleUpdateMinimumInterval = TimeSpan.FromMilliseconds(80);
    private readonly object _vehiclesLock = new();
    private readonly Dictionary<Guid, SpawnedVehicleState> _spawnedVehicles = new();
    private readonly Dictionary<Guid, DateTimeOffset> _lastVehicleUpdateAt = new();

    private async Task SpawnOwnedVehicleAsync(
        PlayerSession session,
        CancellationToken cancellationToken)
    {
        if (!session.HasDriverLicense)
        {
            await SendErrorAsync(session, "driver_license_required",
                "Pass the in-game driving test before collecting or driving a car.",
                cancellationToken);
            return;
        }

        if (session.State.WorldId != "main" ||
            session.State.InteriorId != "outdoor" ||
            !IsAtVehicleDealer(session.State))
        {
            await SendErrorAsync(session, "garage_required", "Return to the outdoor dealership garage to collect your active vehicle.", cancellationToken);
            return;
        }

        var economy = await _careers.GetEconomySnapshotAsync(session.State.PlayerId, cancellationToken);
        var vehicleId = economy.ActiveVehicleId;
        if (string.IsNullOrWhiteSpace(vehicleId) ||
            !economy.OwnedVehicleIds.Contains(vehicleId, StringComparer.OrdinalIgnoreCase) ||
            !EconomyCatalog.TryGetVehicle(vehicleId, out _))
        {
            await SendErrorAsync(session, "no_active_owned_vehicle", "Buy a vehicle and select it in your garage first.", cancellationToken);
            return;
        }

        SpawnedVehicleState state;
        lock (_vehiclesLock)
        {
            if (_spawnedVehicles.ContainsKey(session.State.PlayerId))
            {
                state = null!;
            }
            else
            {
                state = new SpawnedVehicleState(
                    session.State.PlayerId,
                    session.State.DisplayName,
                    session.State.PlayerId.ToString("D") + "_" + vehicleId,
                    vehicleId,
                    25f,
                    0f,
                    7f,
                    90f,
                    0f,
                    "main",
                    "outdoor",
                    DateTimeOffset.UtcNow);

                _spawnedVehicles[session.State.PlayerId] = state;
                _lastVehicleUpdateAt[session.State.PlayerId] = DateTimeOffset.UtcNow;
            }
        }

        if (state is null)
        {
            await SendErrorAsync(session, "vehicle_already_spawned", "Your owned vehicle is already in the world. Store it at the dealership before collecting another.", cancellationToken);
            return;
        }

        await BroadcastAsync(new
        {
            type = "vehicleSpawned",
            vehicle = ToVehicleSnapshot(state)
        }, Guid.Empty, cancellationToken);
    }

    private async Task SummonOwnedVehicleAsync(
        PlayerSession session,
        CancellationToken cancellationToken)
    {
        if (!session.HasDriverLicense)
        {
            await SendErrorAsync(session, "driver_license_required",
                "Pass the in-game driving test before requesting vehicle delivery.",
                cancellationToken);
            return;
        }

        if (session.State.WorldId != "main" ||
            session.State.InteriorId != "outdoor")
        {
            await SendErrorAsync(session, "scooterberoz_outdoor_required",
                "Scooter Beroz can only deliver your car to an outdoor city street.", cancellationToken);
            return;
        }

        var economy = await _careers.GetEconomySnapshotAsync(
            session.State.PlayerId, cancellationToken);
        var vehicleId = economy.ActiveVehicleId;
        if (string.IsNullOrWhiteSpace(vehicleId) ||
            !economy.OwnedVehicleIds.Contains(vehicleId, StringComparer.OrdinalIgnoreCase) ||
            !EconomyCatalog.TryGetVehicle(vehicleId, out _))
        {
            await SendErrorAsync(session, "scooterberoz_no_owned_vehicle",
                "Buy a vehicle and select it in your garage before requesting delivery.", cancellationToken);
            return;
        }

        // Recreate the owner's single active vehicle at a short offset from the
        // latest server-accepted outdoor player position. No client-supplied
        // destination coordinates are accepted by this action.
        SpawnedVehicleState? previous = null;
        SpawnedVehicleState delivered;
        var headingRadians = session.State.Heading * (MathF.PI / 180f);
        var spawnX = session.State.X + (MathF.Sin(headingRadians) * 10f);
        var spawnZ = session.State.Z + (MathF.Cos(headingRadians) * 10f);

        lock (_vehiclesLock)
        {
            if (_spawnedVehicles.TryGetValue(session.State.PlayerId, out var current))
            {
                previous = current;
                _spawnedVehicles.Remove(session.State.PlayerId);
                _lastVehicleUpdateAt.Remove(session.State.PlayerId);
            }

            delivered = new SpawnedVehicleState(
                session.State.PlayerId,
                session.State.DisplayName,
                session.State.PlayerId.ToString("D") + "_" + vehicleId,
                vehicleId,
                spawnX,
                session.State.Y,
                spawnZ,
                session.State.Heading,
                0f,
                session.State.WorldId,
                session.State.InteriorId,
                DateTimeOffset.UtcNow);

            _spawnedVehicles[session.State.PlayerId] = delivered;
            _lastVehicleUpdateAt[session.State.PlayerId] = DateTimeOffset.UtcNow;
        }

        if (previous is not null)
        {
            await BroadcastAsync(new
            {
                type = "vehicleDespawned",
                vehicleNetworkId = previous.VehicleNetworkId,
                ownerPlayerId = previous.OwnerPlayerId.ToString("D")
            }, Guid.Empty, cancellationToken);
        }

        await BroadcastAsync(new
        {
            type = "vehicleSpawned",
            vehicle = ToVehicleSnapshot(delivered)
        }, Guid.Empty, cancellationToken);

        await SendAsync(session, new
        {
            type = "scooterBerozStatus",
            status = "delivered",
            vehicleId,
            notice = "Scooter Beroz brought your selected car to a nearby outdoor location."
        }, cancellationToken);
    }

    private async Task StoreOwnedVehicleAsync(
        PlayerSession session,
        CancellationToken cancellationToken)
    {
        if (session.State.WorldId != "main" ||
            session.State.InteriorId != "outdoor" ||
            !IsAtVehicleDealer(session.State))
        {
            await SendErrorAsync(session, "garage_required", "Return to the dealership garage before storing your vehicle.", cancellationToken);
            return;
        }

        SpawnedVehicleState? removed = null;
        var vehicleNotAtGarage = false;
        lock (_vehiclesLock)
        {
            if (_spawnedVehicles.TryGetValue(session.State.PlayerId, out var current))
            {
                var dx = current.X - 5f;
                var dy = current.Y;
                var dz = current.Z - 7f;
                vehicleNotAtGarage = (dx * dx) + (dy * dy) + (dz * dz) > 18f * 18f;

                if (!vehicleNotAtGarage)
                {
                    _spawnedVehicles.Remove(session.State.PlayerId);
                    _lastVehicleUpdateAt.Remove(session.State.PlayerId);
                    removed = current;
                }
            }
        }

        if (vehicleNotAtGarage)
        {
            await SendErrorAsync(session, "vehicle_not_at_garage", "Drive your car back to the dealership before storing it.", cancellationToken);
            return;
        }

        if (removed is null)
        {
            await SendErrorAsync(session, "no_spawned_vehicle", "You do not have a vehicle in the world to store.", cancellationToken);
            return;
        }

        await BroadcastAsync(new
        {
            type = "vehicleDespawned",
            vehicleNetworkId = removed.VehicleNetworkId,
            ownerPlayerId = removed.OwnerPlayerId.ToString("D")
        }, Guid.Empty, cancellationToken);
        await SendAsync(session, new
        {
            type = "vehicleStored",
            vehicleId = removed.VehicleId,
            notice = "Vehicle stored safely in your garage."
        }, cancellationToken);
    }

    private async Task HandleVehicleMoveAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!session.HasDriverLicense)
        {
            await SendErrorAsync(session, "driver_license_required",
                "Pass the in-game driving test before moving a vehicle.",
                cancellationToken);
            return;
        }

        if (!TryReadString(root, "vehicleNetworkId", 80, out var vehicleNetworkId) ||
            !TryReadFiniteSingle(root, "x", out var x) ||
            !TryReadFiniteSingle(root, "y", out var y) ||
            !TryReadFiniteSingle(root, "z", out var z) ||
            !TryReadFiniteSingle(root, "heading", out var heading))
        {
            await SendErrorAsync(session, "invalid_vehicle_state", "Vehicle updates must contain a valid vehicle ID and finite transform values.", cancellationToken);
            return;
        }

        if (MathF.Abs(x) > 100_000f || MathF.Abs(y) > 100_000f ||
            MathF.Abs(z) > 100_000f)
        {
            await SendErrorAsync(session, "vehicle_state_out_of_bounds", "The vehicle update is outside prototype limits.", cancellationToken);
            return;
        }

        SpawnedVehicleState? updated = null;
        var now = DateTimeOffset.UtcNow;
        string? failureCode = null;
        string? failureText = null;
        var speedViolation = false;

        lock (_vehiclesLock)
        {
            if (!_spawnedVehicles.TryGetValue(session.State.PlayerId, out var current) ||
                !string.Equals(current.VehicleNetworkId, vehicleNetworkId, StringComparison.Ordinal))
            {
                failureCode = "vehicle_not_owned_or_spawned";
                failureText = "This account does not control that spawned vehicle.";
            }
            else if (session.State.WorldId != current.WorldId ||
                     session.State.InteriorId != current.InteriorId ||
                     session.State.WorldId != "main" ||
                     session.State.InteriorId != "outdoor")
            {
                failureCode = "vehicle_area_invalid";
                failureText = "The vehicle and driver must remain in the same outdoor area.";
            }
            else if (_lastVehicleUpdateAt.TryGetValue(session.State.PlayerId, out var previousUpdate) &&
                     now - previousUpdate < VehicleUpdateMinimumInterval)
            {
                failureCode = "vehicle_update_rate_limited";
                failureText = "Vehicle updates are limited to a safe prototype rate.";
            }
            else
            {
                var elapsed = _lastVehicleUpdateAt.TryGetValue(session.State.PlayerId, out var lastUpdate)
                    ? Math.Clamp((now - lastUpdate).TotalSeconds, 0.08d, 1.0d)
                    : 0.1d;
                if (!VehicleMovementRules.TryMeasureSpeedKph(
                        current.X, current.Y, current.Z,
                        x, y, z, elapsed,
                        MaximumVehicleWorldSpeedMetersPerSecond,
                        out var measuredSpeedKph))
                {
                    failureCode = "vehicle_movement_too_fast";
                    failureText = "The vehicle moved farther than the prototype speed limit allows.";
                }
                else
                {
                    var normalizedHeading = ((heading % 360f) + 360f) % 360f;
                    var cityDistanceSquared = (x * x) + (z * z);
                    speedViolation =
                        measuredSpeedKph > CityLawCatalog.UrbanSpeedLimitKph &&
                        cityDistanceSquared <=
                        CityLawCatalog.UrbanSpeedZoneRadius * CityLawCatalog.UrbanSpeedZoneRadius;

                    updated = current with
                    {
                        X = x,
                        Y = y,
                        Z = z,
                        Heading = normalizedHeading,
                        // Never trust the client-reported speed for replicated state.
                        // Derive it from accepted server-side displacement instead.
                        SpeedKph = measuredSpeedKph,
                        LastUpdatedAtUtc = now
                    };

                    _spawnedVehicles[session.State.PlayerId] = updated;
                    _lastVehicleUpdateAt[session.State.PlayerId] = now;
                }
            }
        }

        if (failureCode is not null)
        {
            await SendErrorAsync(session, failureCode, failureText ?? "Vehicle update rejected.", cancellationToken);
            return;
        }

        if (updated is not null)
        {
            await BroadcastAsync(new
            {
                type = "vehicleMoved",
                vehicle = ToVehicleSnapshot(updated)
            }, session.State.PlayerId, cancellationToken);
        }

        if (speedViolation)
        {
            var legalResult = await _cityLaw.RecordTrafficViolationAsync(
                session.State.PlayerId, cancellationToken);
            if (legalResult.CitationIssued)
            {
                await SendCityLawStateAsync(
                    session,
                    legalResult.Snapshot,
                    legalResult.Error ?? "Traffic citation recorded.",
                    cancellationToken);
            }
        }
    }

    private async Task RemovePlayerVehicleAsync(Guid playerId)
    {
        SpawnedVehicleState? removed = null;
        lock (_vehiclesLock)
        {
            if (_spawnedVehicles.Remove(playerId, out var current))
            {
                removed = current;
            }

            _lastVehicleUpdateAt.Remove(playerId);
        }

        if (removed is null)
        {
            return;
        }

        await BroadcastAsync(new
        {
            type = "vehicleDespawned",
            vehicleNetworkId = removed.VehicleNetworkId,
            ownerPlayerId = removed.OwnerPlayerId.ToString("D")
        }, playerId, CancellationToken.None);
    }

    private static object ToVehicleSnapshot(SpawnedVehicleState state)
    {
        return new
        {
            vehicleNetworkId = state.VehicleNetworkId,
            ownerPlayerId = state.OwnerPlayerId.ToString("D"),
            ownerDisplayName = state.OwnerDisplayName,
            vehicleId = state.VehicleId,
            x = state.X,
            y = state.Y,
            z = state.Z,
            heading = state.Heading,
            speedKph = state.SpeedKph,
            worldId = state.WorldId,
            interiorId = state.InteriorId
        };
    }

    private object[] GetSpawnedVehicleSnapshot()
    {
        lock (_vehiclesLock)
        {
            return _spawnedVehicles.Values
                .Select(state => ToVehicleSnapshot(state))
                .ToArray();
        }
    }

    private sealed record SpawnedVehicleState(
        Guid OwnerPlayerId,
        string OwnerDisplayName,
        string VehicleNetworkId,
        string VehicleId,
        float X,
        float Y,
        float Z,
        float Heading,
        float SpeedKph,
        string WorldId,
        string InteriorId,
        DateTimeOffset LastUpdatedAtUtc);
}


/// <summary>
/// Measures accepted vehicle movement using server-observed positions and elapsed time.
/// Client-reported speed is deliberately not an input.
/// </summary>
public static class VehicleMovementRules
{
    public static bool TryMeasureSpeedKph(
        float previousX,
        float previousY,
        float previousZ,
        float nextX,
        float nextY,
        float nextZ,
        double elapsedSeconds,
        float maximumSpeedMetersPerSecond,
        out float speedKph)
    {
        speedKph = 0f;
        if (!float.IsFinite(previousX) || !float.IsFinite(previousY) ||
            !float.IsFinite(previousZ) || !float.IsFinite(nextX) ||
            !float.IsFinite(nextY) || !float.IsFinite(nextZ) ||
            !double.IsFinite(elapsedSeconds) || elapsedSeconds <= 0d ||
            !float.IsFinite(maximumSpeedMetersPerSecond) ||
            maximumSpeedMetersPerSecond <= 0f)
        {
            return false;
        }

        var dx = nextX - previousX;
        var dy = nextY - previousY;
        var dz = nextZ - previousZ;
        var distance = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
        var allowedDistance = maximumSpeedMetersPerSecond * elapsedSeconds + 0.75d;
        if (!double.IsFinite(distance) || distance > allowedDistance)
        {
            return false;
        }

        // The small allowance absorbs network jitter; do not count it as real speed.
        speedKph = (float)(Math.Max(0d, distance - 0.75d) / elapsedSeconds * 3.6d);
        return float.IsFinite(speedKph);
    }
}
