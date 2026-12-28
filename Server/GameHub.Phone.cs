using System.Text.Json;

namespace IranLifeOnline.Server;

public sealed partial class GameHub
{
    private const float SimShopX = -30f;
    private const float SimShopZ = -690f;
    private const float SimShopRadius = 18f;
    private static readonly TimeSpan PhoneActionCooldown = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan IncomingCallLifetime = TimeSpan.FromSeconds(30);
    private readonly object _phoneCallsLock = new();
    private readonly Dictionary<Guid, PhoneCallState> _phoneCallsByPlayer = new();

    private async Task HandlePhoneAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "action", 20, out var action))
        {
            await SendErrorAsync(session, "invalid_phone_action", "Choose a phone action.", cancellationToken);
            return;
        }

        if (!string.Equals(action, "sync", StringComparison.OrdinalIgnoreCase))
        {
            var now = DateTimeOffset.UtcNow;
            if (now - session.LastPhoneActionAt < PhoneActionCooldown)
            {
                await SendErrorAsync(session, "phone_rate_limited", "Wait a moment before using the phone again.", cancellationToken);
                return;
            }

            session.LastPhoneActionAt = now;
        }

        await ExpirePendingPhoneCallsAsync(cancellationToken);

        switch (action.ToLowerInvariant())
        {
            case "sync":
            {
                var number = await _phones.GetPhoneNumberAsync(session.State.PlayerId, cancellationToken);
                await SendAsync(session, new
                {
                    type = "phoneState",
                    hasSim = !string.IsNullOrEmpty(number),
                    phoneNumber = number
                }, cancellationToken);
                break;
            }

            case "buysim":
            {
                if (!IsAtSimShop(session.State))
                {
                    await SendErrorAsync(session, "sim_shop_required",
                        "Visit the fictional mobile-network shop on Chaharbagh Avenue to activate your in-game SIM.",
                        cancellationToken);
                    return;
                }

                var number = await _phones.GetOrAssignPhoneNumberAsync(
                    session.State.PlayerId, cancellationToken);
                await SendAsync(session, new
                {
                    type = "phoneState",
                    hasSim = true,
                    phoneNumber = number,
                    notice = "Your fictional Isfahan SIM is active."
                }, cancellationToken);
                break;
            }

            case "call":
                await StartPhoneCallAsync(session, root, cancellationToken);
                break;

            case "accept":
                await AcceptPhoneCallAsync(session, root, cancellationToken);
                break;

            case "decline":
                await EndPhoneCallFromActionAsync(session, root, "declined", cancellationToken);
                break;

            case "hangup":
                await EndPhoneCallFromActionAsync(session, root, "ended", cancellationToken);
                break;

            default:
                await SendErrorAsync(session, "unknown_phone_action",
                    "Supported phone actions are sync, buySim, call, accept, decline and hangup.",
                    cancellationToken);
                break;
        }
    }

    private async Task StartPhoneCallAsync(
        PlayerSession caller,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "phoneNumber", 20, out var destinationNumber) ||
            !PhoneStore.IsValidNumber(destinationNumber))
        {
            await SendErrorAsync(caller, "invalid_phone_number",
                "Enter a valid in-game number in the ISF-xxx-xxxx format.", cancellationToken);
            return;
        }

        var callerNumber = await _phones.GetPhoneNumberAsync(
            caller.State.PlayerId, cancellationToken);
        if (callerNumber is null)
        {
            await SendErrorAsync(caller, "sim_required",
                "Activate your in-game SIM at the Chaharbagh mobile-network shop first.", cancellationToken);
            return;
        }

        var recipientId = await _phones.FindAccountIdAsync(destinationNumber, cancellationToken);
        if (recipientId is null || recipientId == caller.State.PlayerId)
        {
            await SendErrorAsync(caller, "phone_number_unavailable",
                "That in-game number is not assigned to another account.", cancellationToken);
            return;
        }

        PlayerSession? recipient;
        lock (_playersLock)
        {
            _players.TryGetValue(recipientId.Value, out recipient);
        }

        if (recipient is null)
        {
            await SendErrorAsync(caller, "phone_recipient_offline",
                "That player is not connected to the game right now.", cancellationToken);
            return;
        }

        var call = new PhoneCallState(
            Guid.NewGuid().ToString("N"),
            caller.State.PlayerId,
            recipient.State.PlayerId,
            caller.State.DisplayName,
            recipient.State.DisplayName,
            callerNumber,
            destinationNumber,
            DateTimeOffset.UtcNow,
            false);

        var busy = false;
        lock (_phoneCallsLock)
        {
            if (_phoneCallsByPlayer.ContainsKey(call.CallerId) ||
                _phoneCallsByPlayer.ContainsKey(call.RecipientId))
            {
                busy = true;
            }
            else
            {
                _phoneCallsByPlayer.Add(call.CallerId, call);
                _phoneCallsByPlayer.Add(call.RecipientId, call);
            }
        }

        if (busy)
        {
            await SendErrorAsync(caller, "phone_line_busy",
                "One of the players is already in another call.", cancellationToken);
            return;
        }

        await SendAsync(caller, new
        {
            type = "phoneCallRinging",
            callId = call.CallId,
            phoneNumber = call.RecipientNumber,
            displayName = call.RecipientDisplayName,
            expiresAtUtc = call.CreatedAtUtc.Add(IncomingCallLifetime)
        }, cancellationToken);

        await SendAsync(recipient, new
        {
            type = "phoneIncomingCall",
            callId = call.CallId,
            phoneNumber = call.CallerNumber,
            callerDisplayName = call.CallerDisplayName,
            expiresAtUtc = call.CreatedAtUtc.Add(IncomingCallLifetime)
        }, cancellationToken);
    }

    private async Task AcceptPhoneCallAsync(
        PlayerSession recipient,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "callId", 40, out var callId))
        {
            await SendErrorAsync(recipient, "invalid_call_id", "The incoming call ID is missing.", cancellationToken);
            return;
        }

        PhoneCallState? updated = null;
        var unavailable = false;
        var expired = false;
        lock (_phoneCallsLock)
        {
            if (!_phoneCallsByPlayer.TryGetValue(recipient.State.PlayerId, out var call) ||
                !string.Equals(call.CallId, callId, StringComparison.Ordinal) ||
                call.RecipientId != recipient.State.PlayerId ||
                call.Accepted)
            {
                unavailable = true;
            }
            else if (DateTimeOffset.UtcNow - call.CreatedAtUtc > IncomingCallLifetime)
            {
                expired = true;
            }
            else
            {
                updated = call with { Accepted = true };
                _phoneCallsByPlayer[updated.CallerId] = updated;
                _phoneCallsByPlayer[updated.RecipientId] = updated;
            }
        }

        if (expired)
        {
            await EndPhoneCallForPlayerAsync(recipient.State.PlayerId, "missed", cancellationToken);
            await SendErrorAsync(recipient, "call_unavailable",
                "That call has expired.", cancellationToken);
            return;
        }

        if (unavailable || updated is null)
        {
            await SendErrorAsync(recipient, "call_unavailable",
                "That incoming call is no longer available.", cancellationToken);
            return;
        }

        var caller = FindOnlineSession(updated.CallerId);
        if (caller is null)
        {
            await EndPhoneCallForPlayerAsync(recipient.State.PlayerId, "disconnected", cancellationToken);
            return;
        }

        var message = new
        {
            type = "phoneCallConnected",
            callId = updated.CallId,
            otherPlayerDisplayName = updated.CallerDisplayName
        };
        await SendAsync(recipient, message, cancellationToken);
        await SendAsync(caller, new
        {
            type = "phoneCallConnected",
            callId = updated.CallId,
            otherPlayerDisplayName = updated.RecipientDisplayName
        }, cancellationToken);
    }

    private async Task EndPhoneCallFromActionAsync(
        PlayerSession session,
        JsonElement root,
        string reason,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "callId", 40, out var callId))
        {
            await SendErrorAsync(session, "invalid_call_id", "The call ID is missing.", cancellationToken);
            return;
        }

        PhoneCallState? call;
        lock (_phoneCallsLock)
        {
            _phoneCallsByPlayer.TryGetValue(session.State.PlayerId, out call);
            if (call is null || !string.Equals(call.CallId, callId, StringComparison.Ordinal))
            {
                call = null;
            }
        }

        if (call is null)
        {
            await SendErrorAsync(session, "call_not_found", "There is no matching active call.", cancellationToken);
            return;
        }

        await EndPhoneCallForPlayerAsync(session.State.PlayerId, reason, cancellationToken);
        await SendAsync(session, new
        {
            type = "phoneCallEnded",
            callId = call.CallId,
            reason
        }, cancellationToken);
    }

    public Task SweepExpiredPhoneCallsAsync(CancellationToken cancellationToken)
    {
        return ExpirePendingPhoneCallsAsync(cancellationToken);
    }

    private async Task ExpirePendingPhoneCallsAsync(CancellationToken cancellationToken)
    {
        Guid[] expiredCallOwners;
        var now = DateTimeOffset.UtcNow;
        lock (_phoneCallsLock)
        {
            expiredCallOwners = _phoneCallsByPlayer.Values
                .Where(call => !call.Accepted &&
                    now - call.CreatedAtUtc > IncomingCallLifetime)
                .Select(call => call.CallerId)
                .Distinct()
                .ToArray();
        }

        foreach (var ownerId in expiredCallOwners)
        {
            await EndPhoneCallForPlayerAsync(ownerId, "missed", cancellationToken);
        }
    }

    private async Task EndPhoneCallForPlayerAsync(
        Guid playerId,
        string reason,
        CancellationToken cancellationToken)
    {
        PhoneCallState? call;
        lock (_phoneCallsLock)
        {
            if (!_phoneCallsByPlayer.TryGetValue(playerId, out call))
            {
                return;
            }

            _phoneCallsByPlayer.Remove(call.CallerId);
            _phoneCallsByPlayer.Remove(call.RecipientId);
        }

        foreach (var participantId in new[] { call.CallerId, call.RecipientId })
        {
            var participant = FindOnlineSession(participantId);
            if (participant is not null)
            {
                await SendAsync(participant, new
                {
                    type = "phoneCallEnded",
                    callId = call.CallId,
                    reason
                }, cancellationToken);
            }
        }
    }

    private PlayerSession? FindOnlineSession(Guid playerId)
    {
        lock (_playersLock)
        {
            return _players.TryGetValue(playerId, out var session) ? session : null;
        }
    }

    private static bool IsAtSimShop(PlayerState state)
    {
        if (state.WorldId != "main" || state.InteriorId != "outdoor")
        {
            return false;
        }

        var dx = state.X - SimShopX;
        var dy = state.Y;
        var dz = state.Z - SimShopZ;
        return (dx * dx) + (dy * dy) + (dz * dz) <= SimShopRadius * SimShopRadius;
    }

    private sealed record PhoneCallState(
        string CallId,
        Guid CallerId,
        Guid RecipientId,
        string CallerDisplayName,
        string RecipientDisplayName,
        string CallerNumber,
        string RecipientNumber,
        DateTimeOffset CreatedAtUtc,
        bool Accepted);
}
