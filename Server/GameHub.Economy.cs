using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed partial class GameHub
{
    private readonly object _economyRateLimitLock = new();
    private readonly System.Collections.Generic.Dictionary<Guid, DateTimeOffset> _lastEconomyActionAt = new();

    private async Task HandleEconomyAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "action", 24, out var action))
        {
            await SendErrorAsync(session, "invalid_economy_action", "An economy action is required.", cancellationToken);
            return;
        }

        var rateLimited = false;
        lock (_economyRateLimitLock)
        {
            var now = DateTimeOffset.UtcNow;
            if (_lastEconomyActionAt.TryGetValue(session.State.PlayerId, out var previous) &&
                now - previous < TimeSpan.FromMilliseconds(650))
            {
                rateLimited = true;
            }
            else
            {
                _lastEconomyActionAt[session.State.PlayerId] = now;
            }
        }

        if (rateLimited)
        {
            await SendErrorAsync(session, "economy_rate_limited", "Please wait before using another city service.", cancellationToken);
            return;
        }

        switch (action.ToLowerInvariant())
        {
            case "buyvehicle":
            {
                if (!TryReadString(root, "vehicleId", 40, out var vehicleId) ||
                    !EconomyCatalog.TryGetVehicle(vehicleId, out _))
                {
                    await SendErrorAsync(session, "unknown_vehicle", "Choose a vehicle from the dealership catalogue.", cancellationToken);
                    return;
                }

                if (!IsAtVehicleDealer(session.State))
                {
                    await SendErrorAsync(session, "vehicle_dealer_required", "Visit the vehicle dealership before purchasing a car.", cancellationToken);
                    return;
                }

                var result = await _careers.PurchaseVehicleAsync(session.State.PlayerId, vehicleId, cancellationToken);
                await SendEconomyResultAsync(session, result, result.Succeeded ? "Vehicle purchased and added to your garage." : result.Error, cancellationToken);
                if (!result.Succeeded)
                {
                    await SendErrorAsync(session, result.ErrorCode ?? "vehicle_purchase_failed", result.Error ?? "The vehicle purchase failed.", cancellationToken);
                }
                break;
            }

            case "selectvehicle":
            {
                if (!TryReadString(root, "vehicleId", 40, out var vehicleId))
                {
                    await SendErrorAsync(session, "invalid_vehicle", "A vehicle ID is required.", cancellationToken);
                    return;
                }

                var result = await _careers.SelectVehicleAsync(session.State.PlayerId, vehicleId, cancellationToken);
                await SendEconomyResultAsync(session, result, result.Succeeded ? "Active garage vehicle updated." : result.Error, cancellationToken);
                if (!result.Succeeded)
                {
                    await SendErrorAsync(session, result.ErrorCode ?? "vehicle_selection_failed", result.Error ?? "The vehicle could not be selected.", cancellationToken);
                }
                break;
            }

            case "buyproperty":
            {
                if (!TryReadString(root, "propertyId", 40, out var propertyId) ||
                    !EconomyCatalog.TryGetProperty(propertyId, out _))
                {
                    await SendErrorAsync(session, "unknown_property", "Choose a home from the estate catalogue.", cancellationToken);
                    return;
                }

                if (!IsAtEstateOffice(session.State))
                {
                    await SendErrorAsync(session, "estate_office_required", "Visit the estate office before purchasing a home.", cancellationToken);
                    return;
                }

                var result = await _careers.PurchasePropertyAsync(session.State.PlayerId, propertyId, cancellationToken);
                await SendEconomyResultAsync(session, result, result.Succeeded ? "Home purchased and added to your properties." : result.Error, cancellationToken);
                if (!result.Succeeded)
                {
                    await SendErrorAsync(session, result.ErrorCode ?? "property_purchase_failed", result.Error ?? "The home purchase failed.", cancellationToken);
                }
                break;
            }

            case "selectproperty":
            {
                if (!TryReadString(root, "propertyId", 40, out var propertyId))
                {
                    await SendErrorAsync(session, "invalid_property", "A property ID is required.", cancellationToken);
                    return;
                }

                var result = await _careers.SelectPropertyAsync(session.State.PlayerId, propertyId, cancellationToken);
                await SendEconomyResultAsync(session, result, result.Succeeded ? "Your active home has been updated." : result.Error, cancellationToken);
                if (!result.Succeeded)
                {
                    await SendErrorAsync(session, result.ErrorCode ?? "property_selection_failed", result.Error ?? "The home could not be selected.", cancellationToken);
                }
                break;
            }

            case "spawnvehicle":
            {
                var economy = await _careers.GetEconomySnapshotAsync(session.State.PlayerId, cancellationToken);
                if (string.IsNullOrEmpty(economy.ActiveVehicleId) ||
                    !economy.OwnedVehicleIds.Contains(economy.ActiveVehicleId, StringComparer.OrdinalIgnoreCase))
                {
                    await SendErrorAsync(session, "no_active_owned_vehicle", "Buy a vehicle and select it in your garage first.", cancellationToken);
                    return;
                }

                if (!IsAtVehicleDealer(session.State))
                {
                    await SendErrorAsync(session, "garage_required", "Return to the dealership garage to collect your active vehicle.", cancellationToken);
                    return;
                }

                await SendAsync(session, new
                {
                    type = "vehicleSpawnAuthorized",
                    vehicleId = economy.ActiveVehicleId,
                    spawnX = 25f,
                    spawnY = 0f,
                    spawnZ = 7f,
                    heading = 90f
                }, cancellationToken);
                break;
            }

            case "transfer":
            {
                if (!TryReadString(root, "recipientDisplayName", 48, out var recipientName) ||
                    !root.TryGetProperty("amount", out var amountValue) ||
                    !amountValue.TryGetInt32(out var amount))
                {
                    await SendErrorAsync(session, "invalid_transfer", "Enter the exact nearby player's display name and a whole-credit amount.", cancellationToken);
                    return;
                }

                var nameMatches = GetPlayers()
                    .Where(player => string.Equals(player.State.DisplayName, recipientName, StringComparison.OrdinalIgnoreCase))
                    .ToArray();
                if (nameMatches.Length != 1)
                {
                    await SendErrorAsync(session,
                        nameMatches.Length == 0 ? "transfer_recipient_offline" : "transfer_name_ambiguous",
                        nameMatches.Length == 0 ? "That player is not online." : "More than one online player has that display name. Ask them to choose a unique display name.",
                        cancellationToken);
                    return;
                }

                var recipientSession = nameMatches[0];
                var recipientId = recipientSession.State.PlayerId;

                if (session.State.WorldId != recipientSession.State.WorldId ||
                    session.State.InteriorId != recipientSession.State.InteriorId ||
                    DistanceSquared(session.State, recipientSession.State) > 12f * 12f)
                {
                    await SendErrorAsync(session, "transfer_recipient_too_far", "Stand close to the player before transferring credits.", cancellationToken);
                    return;
                }

                var transfer = await _careers.TransferCreditsAsync(
                    session.State.PlayerId,
                    recipientId,
                    amount,
                    cancellationToken);

                if (!transfer.Succeeded)
                {
                    await SendErrorAsync(session, transfer.ErrorCode ?? "transfer_failed", transfer.Error ?? "The transfer failed.", cancellationToken);
                    await SendCareerStateAsync(session, transfer.SenderCareer, 0, false, transfer.Error, cancellationToken);
                    await SendEconomyStateAsync(session, transfer.SenderEconomy, transfer.Error, cancellationToken);
                    return;
                }

                await SendCareerStateAsync(session, transfer.SenderCareer, 0, false, "Credit transfer sent.", cancellationToken);
                await SendEconomyStateAsync(session, transfer.SenderEconomy, "Transfer sent successfully.", cancellationToken);
                await SendAsync(recipientSession, new
                {
                    type = "creditTransferReceived",
                    fromPlayerId = session.State.PlayerId,
                    fromDisplayName = session.State.DisplayName,
                    amount = transfer.Amount
                }, cancellationToken);
                if (transfer.RecipientCareer is not null)
                {
                    await SendCareerStateAsync(recipientSession, transfer.RecipientCareer, 0, false, "You received a credit transfer.", cancellationToken);
                }
                if (transfer.RecipientEconomy is not null)
                {
                    await SendEconomyStateAsync(recipientSession, transfer.RecipientEconomy, "Credits received from " + session.State.DisplayName + ".", cancellationToken);
                }
                break;
            }

            default:
                await SendErrorAsync(session, "invalid_economy_action", "Supported economy actions are buyVehicle, selectVehicle, buyProperty, selectProperty and transfer.", cancellationToken);
                break;
        }
    }

    private async Task SendEconomyResultAsync(
        PlayerSession session,
        EconomyActionResult result,
        string? notice,
        CancellationToken cancellationToken)
    {
        await SendCareerStateAsync(session, result.Career, 0, false, notice, cancellationToken);
        await SendEconomyStateAsync(session, result.Economy, notice, cancellationToken);
    }

    private static Task SendEconomyStateAsync(
        PlayerSession session,
        EconomySnapshot economy,
        string? notice,
        CancellationToken cancellationToken)
    {
        return SendAsync(session, new
        {
            type = "economyState",
            economy,
            notice
        }, cancellationToken);
    }

    private static bool IsAtVehicleDealer(PlayerState state) =>
        state.WorldId == "main" &&
        state.InteriorId == "outdoor" &&
        DistanceSquaredToPoint(state, 5f, 0f, 7f) <= 18f * 18f;

    private static bool IsAtEstateOffice(PlayerState state) =>
        state.WorldId == "main" &&
        state.InteriorId == "outdoor" &&
        DistanceSquaredToPoint(state, -5f, 0f, -7f) <= 18f * 18f;
}
