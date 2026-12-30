using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace IranLifeOnline.Server;

public sealed partial class GameHub
{
    private const int MaxMessageBytes = 8 * 1024;
    private const int MaxPositionUpdatesPerSecond = 20;
    private const double MaximumWalkingSpeedMetersPerSecond = 7.0d;
    private const double MaximumVerticalSpeedMetersPerSecond = 24.0d;
    private const float VehicleSeatPositionAllowance = 6.5f;
    private const float VehicleExitPositionAllowance = 3.25f;
    private const float EmoteRadius = 80f;
    private const float ChatRadius = 60f;
    private const int MaxChatCharacters = 180;
    private static readonly TimeSpan ChatCooldown = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan ClientSendTimeout = TimeSpan.FromSeconds(2);

    private static readonly HashSet<string> AllowedEmotes = new(StringComparer.OrdinalIgnoreCase)
    {
        "sit",
        "stand",
        "wave",
        "greet",
        "clap",
        "cheer",
        "dance",
        "point"
    };

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly object _playersLock = new();
    private readonly Dictionary<Guid, PlayerSession> _players = new();
    private readonly AccountStore _accounts;
    private readonly SkinStore _skins;
    private readonly CareerStore _careers;
    private readonly DriverLicenseStore _licenses;
    private readonly PhoneStore _phones;
    private readonly LiveKitVoiceService _voice;
    private readonly CityLawStore _cityLaw;
    private readonly ILogger<GameHub> _logger;

    public GameHub(
        int maxPlayers,
        AccountStore accounts,
        SkinStore skins,
        CareerStore careers,
        DriverLicenseStore licenses,
        PhoneStore phones,
        LiveKitVoiceService voice,
        CityLawStore cityLaw,
        ILogger<GameHub> logger)
    {
        MaxPlayers = Math.Clamp(maxPlayers, 1, 50);
        _accounts = accounts;
        _skins = skins;
        _careers = careers;
        _licenses = licenses;
        _phones = phones;
        _voice = voice;
        _cityLaw = cityLaw;
        _logger = logger;
    }

    public int MaxPlayers { get; }

    public int ConnectedPlayers
    {
        get
        {
            lock (_playersLock)
            {
                return _players.Count;
            }
        }
    }

    public PlayerState[] GetPlayerStates()
    {
        return GetPlayers()
            .Where(player => _accounts.IsSessionFingerprintActive(
                player.SessionFingerprint,
                player.State.PlayerId))
            .Select(player => player.State)
            .ToArray();
    }

    public bool TryGetPlayerState(Guid playerId, out PlayerState state)
    {
        lock (_playersLock)
        {
            if (_players.TryGetValue(playerId, out var session) &&
                _accounts.IsSessionFingerprintActive(
                    session.SessionFingerprint,
                    session.State.PlayerId))
            {
                state = session.State;
                return true;
            }
        }

        state = null!;
        return false;
    }

    public async Task HandleConnectionAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        PlayerSession? session = null;

        using var joinTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        joinTimeout.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                var receiveToken = session is null ? joinTimeout.Token : cancellationToken;
                var message = await ReceiveTextAsync(socket, receiveToken);
                if (message is null)
                {
                    break;
                }

                JsonDocument document;
                try
                {
                    document = JsonDocument.Parse(message);
                }
                catch (JsonException)
                {
                    await SendErrorAsync(session, socket, "invalid_json", "The message must be valid JSON.", cancellationToken);
                    break;
                }

                using (document)
                {
                    var root = document.RootElement;
                    if (root.ValueKind != JsonValueKind.Object ||
                        !TryReadString(root, "type", 32, out var type))
                    {
                        await SendErrorAsync(session, socket, "invalid_message", "A message type is required.", cancellationToken);
                        continue;
                    }

                    if (session is null)
                    {
                        if (!string.Equals(type, "join", StringComparison.OrdinalIgnoreCase))
                        {
                            await SendDirectAsync(socket, new
                            {
                                type = "error",
                                code = "join_required",
                                message = "Send a join message first."
                            }, cancellationToken);
                            continue;
                        }

                        session = await TryJoinAsync(root, socket, cancellationToken);
                        if (session is null)
                        {
                            break;
                        }

                        continue;
                    }

                    if (!_accounts.IsSessionFingerprintActive(
                            session.SessionFingerprint,
                            session.State.PlayerId))
                    {
                        await SendErrorAsync(session, "session_revoked",
                            "This login session is no longer active. Please log in again.",
                            cancellationToken);
                        break;
                    }

                    var normalizedMessageType = type.ToLowerInvariant();
                    if (session.DetainedUntilUtc is not null)
                    {
                        var legalStatus = await _cityLaw.GetSnapshotAsync(
                            session.State.PlayerId,
                            cancellationToken);
                        session.DetainedUntilUtc = legalStatus.DetentionUntilUtc;

                        if (!legalStatus.IsDetained)
                        {
                            if (session.State.X == CityLawCatalog.DetentionX &&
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

                            await SendCityLawStateAsync(
                                session, legalStatus,
                                "Your in-game holding period is complete.",
                                cancellationToken);

                            if (normalizedMessageType is not ("ping" or "law" or "chat"))
                            {
                                await SendErrorAsync(session, "detention_completed",
                                    "Your sentence is complete. Your location has been reset; try that action again.",
                                    cancellationToken);
                                continue;
                            }
                        }
                        else if (normalizedMessageType is not ("ping" or "law" or "chat"))
                        {
                            await SendErrorAsync(session, "player_detained",
                                "Gameplay actions are paused while you serve your in-game city-law sentence.",
                                cancellationToken);
                            continue;
                        }
                    }

                    switch (normalizedMessageType)
                    {
                        case "ping":
                            await SendAsync(session, new
                            {
                                type = "pong",
                                timestampUtc = DateTimeOffset.UtcNow
                            }, cancellationToken);
                            break;

                        case "move":
                            await HandleMoveAsync(session, root, cancellationToken);
                            break;

                        case "vehiclemove":
                            await HandleVehicleMoveAsync(session, root, cancellationToken);
                            break;

                        case "emote":
                            await HandleEmoteAsync(session, root, cancellationToken);
                            break;

                        case "skin":
                            await HandleSkinAsync(session, root, cancellationToken);
                            break;

                        case "chat":
                            await HandleChatAsync(session, root, cancellationToken);
                            break;

                        case "job":
                            await HandleJobAsync(session, root, cancellationToken);
                            break;

                        case "mission":
                            await HandleMissionAsync(session, root, cancellationToken);
                            break;

                        case "economy":
                            await HandleEconomyAsync(session, root, cancellationToken);
                            break;

                        case "inventory":
                            await HandleInventoryAsync(session, root, cancellationToken);
                            break;

                        case "arcadeshop":
                            await HandleArcadeShopAsync(session, root, cancellationToken);
                            break;

                        case "groupjob":
                            await HandleGroupJobAsync(session, root, cancellationToken);
                            break;

                        case "license":
                            await HandleLicenseAsync(session, root, cancellationToken);
                            break;

                        case "law":
                            await HandleCityLawAsync(session, root, cancellationToken);
                            break;

                        case "phone":
                            await HandlePhoneAsync(session, root, cancellationToken);
                            break;

                        case "voice":
                            await SendErrorAsync(session, "voice_token_required",
                                "Use the authenticated POST /api/voice/session endpoint to request a short-lived voice token.",
                                cancellationToken);
                            break;

                        case "join":
                            await SendErrorAsync(session, "already_joined", "This connection has already joined.", cancellationToken);
                            break;

                        default:
                            await SendErrorAsync(session, "unknown_message", "This message type is not supported.", cancellationToken);
                            break;
                    }
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && session is null)
        {
            _logger.LogDebug("WebSocket connection timed out before authentication.");
            await CloseQuietlyAsync(
                socket,
                WebSocketCloseStatus.PolicyViolation,
                "Authentication handshake timed out.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal request shutdown or client disconnect.
        }
        catch (WebSocketException exception)
        {
            _logger.LogDebug(exception, "WebSocket connection ended.");
        }
        catch (InvalidDataException exception)
        {
            _logger.LogInformation("Rejected WebSocket message: {Reason}", exception.Message);
            await SendErrorAsync(session, socket, "message_rejected", exception.Message, CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unexpected game connection error.");
            await SendErrorAsync(session, socket, "server_error", "The server could not process the connection.", CancellationToken.None);
        }
        finally
        {
            if (session is not null && RemovePlayer(session.State.PlayerId))
            {
                RemovePropertyReturnPoint(session.State.PlayerId);
                await RemovePlayerVehicleAsync(session.State.PlayerId);
                await EndPhoneCallForPlayerAsync(session.State.PlayerId, "disconnected", CancellationToken.None);
                await HandleGroupPlayerDisconnectedAsync(session.State.PlayerId);
                await _voice.RemoveParticipantAsync(
                    session.State.PlayerId,
                    CancellationToken.None);

                await BroadcastAsync(new
                {
                    type = "playerLeft",
                    playerId = session.State.PlayerId
                }, session.State.PlayerId, CancellationToken.None);
            }

            await CloseQuietlyAsync(socket);
        }
    }

    private async Task<PlayerSession?> TryJoinAsync(
        JsonElement root,
        WebSocket socket,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "sessionToken", 128, out var suppliedToken))
        {
            await SendDirectAsync(socket, new
            {
                type = "error",
                code = "session_required",
                message = "Login first and send the sessionToken returned by the authentication API."
            }, cancellationToken);

            await CloseQuietlyAsync(socket, WebSocketCloseStatus.PolicyViolation, "Login required.");
            return null;
        }

        var profile = _accounts.GetProfileForSession(suppliedToken);
        if (profile is null)
        {
            await SendDirectAsync(socket, new
            {
                type = "error",
                code = "invalid_session",
                message = "The session is missing, expired, or invalid. Please log in again."
            }, cancellationToken);

            await CloseQuietlyAsync(socket, WebSocketCloseStatus.PolicyViolation, "Invalid session.");
            return null;
        }

        var sessionFingerprint = _accounts.GetActiveSessionFingerprint(
            suppliedToken,
            profile.AccountId);

        if (sessionFingerprint is null)
        {
            await SendDirectAsync(socket, new
            {
                type = "error",
                code = "invalid_session",
                message = "The session is missing, expired, or invalid. Please log in again."
            }, cancellationToken);
            await CloseQuietlyAsync(socket, WebSocketCloseStatus.PolicyViolation, "Invalid session.");
            return null;
        }

        var state = new PlayerState(
            profile.AccountId,
            profile.DisplayName,
            WorldSafetyCatalog.SpawnX,
            WorldSafetyCatalog.SpawnY,
            WorldSafetyCatalog.SpawnZ,
            WorldSafetyCatalog.SpawnHeading,
            WorldSafetyCatalog.MainWorldId,
            WorldSafetyCatalog.OutdoorAreaId,
            null,
            _skins.GetSkin(profile.AccountId));

        var legalSnapshot = await _cityLaw.GetSnapshotAsync(
            profile.AccountId, cancellationToken);
        if (legalSnapshot.IsDetained)
        {
            state = state with
            {
                X = CityLawCatalog.DetentionX,
                Y = CityLawCatalog.DetentionY,
                Z = CityLawCatalog.DetentionZ,
                Heading = 180f
            };
        }

        var session = new PlayerSession(socket, state, sessionFingerprint)
        {
            DetainedUntilUtc = legalSnapshot.DetentionUntilUtc
        };
        var addResult = TryAddPlayer(session);

        if (addResult != PlayerAddResult.Added)
        {
            var isFull = addResult == PlayerAddResult.ServerFull;
            await SendDirectAsync(socket, new
            {
                type = "error",
                code = isFull ? "server_full" : "already_online",
                message = isFull
                    ? "This test server has reached its configured player limit."
                    : "This account is already connected."
            }, cancellationToken);

            await CloseQuietlyAsync(socket, WebSocketCloseStatus.PolicyViolation,
                isFull ? "Server full." : "Account already online.");
            return null;
        }

        try
        {
            await SendAsync(session, new
            {
                type = "welcome",
                player = session.State,
                maxPlayers = MaxPlayers,
                protocolVersion = 1,
                safeZoneId = WorldSafetyCatalog.SpawnZoneId,
                safeZoneRadius = WorldSafetyCatalog.SafeZoneRadius
            }, cancellationToken);

            if (legalSnapshot.IsDetained)
            {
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
            }

            var career = await _careers.GetSnapshotAsync(
                session.State.PlayerId,
                cancellationToken);
            await SendCareerStateAsync(
                session,
                career,
                rewardPaid: 0,
                jobCompleted: false,
                notice: "Wallet and job progress loaded.",
                cancellationToken);
            var economy = await _careers.GetEconomySnapshotAsync(
                session.State.PlayerId,
                cancellationToken);
            await SendAsync(session, new { type = "economyState", economy, notice = "Garage and property records loaded." }, cancellationToken);
            var inventory = await _careers.GetInventorySnapshotAsync(
                session.State.PlayerId,
                null,
                cancellationToken);
            await SendAsync(session, new
            {
                type = "inventoryState",
                inventory,
                notice = "Your bag inventory is ready."
            }, cancellationToken);
            var mission = await _careers.GetMissionSnapshotAsync(
                session.State.PlayerId,
                cancellationToken);
            await SendMissionStateAsync(
                session,
                mission,
                rewardPaid: 0,
                missionCompleted: false,
                notice: "Story mission progress loaded.",
                cancellationToken);

            var driverLicense = await _licenses.GetSnapshotAsync(
                session.State.PlayerId,
                cancellationToken);
            session.HasDriverLicense = driverLicense.HasDriverLicense;
            await SendAsync(session, new
            {
                type = "licenseState",
                driverLicense,
                notice = driverLicense.HasDriverLicense
                    ? "Game driving license loaded."
                    : "Visit the driving school to take the game driving test."
            }, cancellationToken);
            await SendCityLawStateAsync(
                session,
                legalSnapshot,
                legalSnapshot.IsDetained
                    ? "Your existing in-game sentence is still active."
                    : "City-law record loaded.",
                cancellationToken);


            var snapshot = GetPlayers()
                .Where(player => player.State.PlayerId != session.State.PlayerId)
                .Select(player => player.State)
                .ToArray();

            await SendAsync(session, new
            {
                type = "worldSnapshot",
                players = snapshot
            }, cancellationToken);

            await SendAsync(session, new
            {
                type = "vehicleSnapshot",
                vehicles = GetSpawnedVehicleSnapshot()
            }, cancellationToken);

            await BroadcastAsync(new
            {
                type = "playerJoined",
                player = session.State
            }, session.State.PlayerId, cancellationToken);

            _logger.LogInformation("Account {AccountId} joined the game.",
                session.State.PlayerId);

            return session;
        }
        catch
        {
            // The caller has not received this session yet, so it cannot clean it up.
            // Remove the reserved player entry here to avoid a ghost online player.
            RemovePlayer(session.State.PlayerId);
            await CloseQuietlyAsync(
                socket,
                WebSocketCloseStatus.InternalServerError,
                "The join handshake could not be completed.");
            throw;
        }
    }

    private async Task HandleMoveAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadFiniteSingle(root, "x", out var x) ||
            !TryReadFiniteSingle(root, "y", out var y) ||
            !TryReadFiniteSingle(root, "z", out var z) ||
            !TryReadFiniteSingle(root, "heading", out var heading))
        {
            await SendErrorAsync(session, "invalid_position",
                "Position must contain finite x, y, z, and heading numbers.",
                cancellationToken);
            return;
        }

        if (MathF.Abs(x) > 100_000f || MathF.Abs(y) > 100_000f || MathF.Abs(z) > 100_000f)
        {
            await SendErrorAsync(session, "position_out_of_bounds",
                "The requested position is outside the prototype world bounds.",
                cancellationToken);
            return;
        }

        if (!TryReadSafeId(root, "worldId", "main", out var worldId) ||
            !TryReadSafeId(root, "interiorId", "outdoor", out var interiorId))
        {
            await SendErrorAsync(session, "invalid_area",
                "World and interior identifiers may only contain letters, numbers, '_' or '-'.",
                cancellationToken);
            return;
        }

        // Area transitions are server-controlled. A player may remain in their current
        // outdoor/home area, but cannot switch interiors by editing a move packet.
        var sameAuthorizedArea =
            string.Equals(worldId, session.State.WorldId, StringComparison.Ordinal) &&
            string.Equals(interiorId, session.State.InteriorId, StringComparison.Ordinal) &&
            (string.Equals(interiorId, "outdoor", StringComparison.Ordinal) ||
             IsAuthorizedPropertyInterior(session.State.PlayerId, interiorId));

        if (!string.Equals(worldId, "main", StringComparison.Ordinal) || !sameAuthorizedArea)
        {
            await SendErrorAsync(session, "area_not_available",
                "The requested area is not the server-authorized area for this player.",
                cancellationToken);
            return;
        }

        if (!AllowPositionUpdate(session))
        {
            await SendErrorAsync(session, "rate_limited",
                "Position updates are limited to 20 messages per second in this prototype.",
                cancellationToken);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var linkedVehicleId = TryReadString(root, "vehicleNetworkId", 80, out var suppliedVehicleId)
            ? suppliedVehicleId
            : null;

        if (linkedVehicleId is not null)
        {
            if (!session.HasDriverLicense)
            {
                await SendErrorAsync(session, "driver_license_required",
                    "Pass the in-game driving test before driving a vehicle.",
                    cancellationToken);
                return;
            }

            SpawnedVehicleState? ownedVehicle;
            lock (_vehiclesLock)
            {
                _spawnedVehicles.TryGetValue(session.State.PlayerId, out ownedVehicle);
            }

            var validVehicleAttachment =
                ownedVehicle is not null &&
                string.Equals(ownedVehicle.VehicleNetworkId, linkedVehicleId, StringComparison.Ordinal) &&
                string.Equals(ownedVehicle.WorldId, worldId, StringComparison.Ordinal) &&
                string.Equals(ownedVehicle.InteriorId, interiorId, StringComparison.Ordinal) &&
                DistanceSquaredToCoordinates(
                    x, y, z,
                    ownedVehicle.X, ownedVehicle.Y, ownedVehicle.Z) <=
                    VehicleSeatPositionAllowance * VehicleSeatPositionAllowance;

            if (!validVehicleAttachment)
            {
                session.LastPositionAcceptedAt = now;
                await SendPositionCorrectionAsync(
                    session,
                    "The character is not attached to the server-tracked owned vehicle.",
                    cancellationToken);
                return;
            }
        }
        else
        {
            var elapsedSeconds = Math.Clamp(
                (now - session.LastPositionAcceptedAt).TotalSeconds,
                0.05d,
                1.0d);
            var deltaX = (double)x - session.State.X;
            var deltaZ = (double)z - session.State.Z;
            var horizontalDistance = Math.Sqrt((deltaX * deltaX) + (deltaZ * deltaZ));
            var verticalDistance = Math.Abs((double)y - session.State.Y);
            var maximumHorizontalDistance =
                (MaximumWalkingSpeedMetersPerSecond * elapsedSeconds) + 0.2d;
            var maximumVerticalDistance =
                (MaximumVerticalSpeedMetersPerSecond * elapsedSeconds) + 0.45d;

            var isNormalMovement =
                horizontalDistance <= maximumHorizontalDistance &&
                verticalDistance <= maximumVerticalDistance;

            // When a player exits their own car, the character root is moved to the
            // configured door-side exit point. Allow that short dismount step.
            var isVehicleDismount = !isNormalMovement &&
                IsPositionNearOwnedVehicle(
                    session.State.PlayerId,
                    x, y, z,
                    VehicleExitPositionAllowance);

            if (!isNormalMovement && !isVehicleDismount)
            {
                session.LastPositionAcceptedAt = now;
                await SendPositionCorrectionAsync(
                    session,
                    "Movement exceeded the server's prototype speed limits.",
                    cancellationToken);
                return;
            }
        }

        session.LastPositionAcceptedAt = now;
        var normalizedHeading = ((heading % 360f) + 360f) % 360f;
        session.State = session.State with
        {
            X = x,
            Y = y,
            Z = z,
            Heading = normalizedHeading,
            WorldId = worldId,
            InteriorId = interiorId,
            ActiveEmote = null
        };

        await BroadcastAsync(new
        {
            type = "playerMoved",
            player = session.State
        }, session.State.PlayerId, cancellationToken);
    }

    private async Task HandleSkinAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "skinId", 24, out var requestedSkin) ||
            !SkinStore.IsAllowedSkin(requestedSkin))
        {
            await SendErrorAsync(session, "invalid_skin",
                "Choose one of the six skins offered by the game client.",
                cancellationToken);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if (now - session.LastSkinChangeAt < TimeSpan.FromSeconds(1))
        {
            await SendErrorAsync(session, "rate_limited",
                "Please wait before changing your appearance again.",
                cancellationToken);
            return;
        }

        var skinId = requestedSkin.ToLowerInvariant();
        var saved = await _skins.SetSkinAsync(
            session.State.PlayerId,
            skinId,
            cancellationToken);

        if (!saved)
        {
            await SendErrorAsync(session, "skin_save_failed",
                "The selected appearance could not be saved.",
                cancellationToken);
            return;
        }

        session.LastSkinChangeAt = now;
        session.State = session.State with { SkinId = skinId };

        await SendAsync(session, new
        {
            type = "skinUpdated",
            skinId
        }, cancellationToken);

        await BroadcastAsync(new
        {
            type = "playerSkinChanged",
            player = session.State
        }, session.State.PlayerId, cancellationToken);
    }

    private async Task HandleJobAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "action", 24, out var action))
        {
            await SendErrorAsync(
                session,
                "invalid_job_action",
                "A job action is required.",
                cancellationToken);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if (now - session.LastJobActionAt < TimeSpan.FromMilliseconds(800))
        {
            await SendErrorAsync(
                session,
                "job_rate_limited",
                "Please wait before sending another job action.",
                cancellationToken);
            return;
        }

        session.LastJobActionAt = now;

        CareerActionResult result;
        var rewardPaid = 0;
        var jobCompleted = false;
        string? notice;

        switch (action.ToLowerInvariant())
        {
            case "start":
            {
                if (IsPlayerInGroup(session.State.PlayerId))
                {
                    await SendErrorAsync(
                        session,
                        "group_job_active",
                        "Leave your group before starting an individual job.",
                        cancellationToken);
                    return;
                }

                var activeMission = await _careers.GetMissionSnapshotAsync(
                    session.State.PlayerId,
                    cancellationToken);
                if (activeMission.ActiveMissionId is not null)
                {
                    await SendErrorAsync(
                        session,
                        "mission_active",
                        "Finish or cancel your active story mission before starting a work job.",
                        cancellationToken);
                    return;
                }

                if (!TryReadString(root, "jobId", 32, out var jobId) ||
                    !JobCatalog.TryGet(jobId, out var definition))
                {
                    await SendErrorAsync(
                        session,
                        "unknown_job",
                        "Choose an available job from the work board.",
                        cancellationToken);
                    return;
                }

                if (session.State.WorldId != "main" ||
                    session.State.InteriorId != "outdoor")
                {
                    await SendErrorAsync(
                        session,
                        "job_area_unavailable",
                        "Jobs are available only in the main outdoor district.",
                        cancellationToken);
                    return;
                }

                if (DistanceSquaredToPoint(
                        session.State,
                        definition.DepotX,
                        definition.DepotY,
                        definition.DepotZ) >
                    definition.DepotRadius * definition.DepotRadius)
                {
                    await SendErrorAsync(
                        session,
                        "job_depot_not_reached",
                        "Move close to this job's depot before accepting it.",
                        cancellationToken);
                    return;
                }

                result = await _careers.StartJobAsync(
                    session.State.PlayerId,
                    definition.JobId,
                    cancellationToken);
                notice = "Job accepted. Follow the first checkpoint.";
                break;
            }

            case "complete":
            {
                if (session.State.WorldId != "main" || session.State.InteriorId != "outdoor")
                {
                    await SendErrorAsync(
                        session,
                        "job_area_unavailable",
                        "Individual route checkpoints are only available outdoors.",
                        cancellationToken);
                    return;
                }

                if (!TryReadString(root, "objectiveId", 48, out var objectiveId))
                {
                    await SendErrorAsync(
                        session,
                        "invalid_job_objective",
                        "A job checkpoint ID is required.",
                        cancellationToken);
                    return;
                }

                var current = await _careers.GetSnapshotAsync(
                    session.State.PlayerId,
                    cancellationToken);

                if (current.ActiveJobId is null ||
                    !JobCatalog.TryGet(current.ActiveJobId, out var activeJob) ||
                    current.NextObjectiveIndex < 0 ||
                    current.NextObjectiveIndex >= activeJob.Objectives.Length)
                {
                    await SendErrorAsync(
                        session,
                        "no_active_job",
                        "Start a job before completing a delivery point.",
                        cancellationToken);
                    return;
                }

                var expected = activeJob.Objectives[current.NextObjectiveIndex];
                if (!string.Equals(
                        expected.ObjectiveId,
                        objectiveId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    await SendErrorAsync(
                        session,
                        "wrong_job_objective",
                        "Reach the current job checkpoint first.",
                        cancellationToken);
                    return;
                }

                var checkpointCheckTime = DateTimeOffset.UtcNow;
                if (current.NextObjectiveAvailableAtUtc is DateTimeOffset availableAt &&
                    checkpointCheckTime < availableAt)
                {
                    await SendErrorAsync(
                        session,
                        "job_travel_time",
                        "Keep following the route. This checkpoint is not available yet.",
                        cancellationToken);
                    return;
                }

                if (DistanceSquaredToPoint(
                        session.State,
                        expected.X,
                        expected.Y,
                        expected.Z) > expected.Radius * expected.Radius)
                {
                    await SendErrorAsync(
                        session,
                        "job_checkpoint_not_reached",
                        "Move into the marked delivery area to complete this objective.",
                        cancellationToken);
                    return;
                }

                result = await _careers.CompleteObjectiveAsync(
                    session.State.PlayerId,
                    objectiveId,
                    cancellationToken);
                rewardPaid = result.RewardPaid;
                jobCompleted = result.JobCompleted;
                notice = jobCompleted
                    ? "Route completed. Your reward has been added to the wallet."
                    : "Delivery confirmed. Continue to the next checkpoint.";
                break;
            }

            case "cancel":
                result = await _careers.CancelJobAsync(
                    session.State.PlayerId,
                    cancellationToken);
                notice = "The active job was cancelled. No reward was paid.";
                break;

            default:
                await SendErrorAsync(
                    session,
                    "invalid_job_action",
                    "Supported job actions are start, complete and cancel.",
                    cancellationToken);
                return;
        }

        if (!result.Succeeded)
        {
            await SendErrorAsync(
                session,
                result.ErrorCode ?? "job_action_failed",
                result.Error ?? "The job action could not be completed.",
                cancellationToken);
            await SendCareerStateAsync(
                session,
                result.Career,
                rewardPaid: 0,
                jobCompleted: false,
                notice: result.Error,
                cancellationToken);
            return;
        }

        await SendCareerStateAsync(
            session,
            result.Career,
            rewardPaid,
            jobCompleted,
            notice,
            cancellationToken);
    }

    private static Task SendCareerStateAsync(
        PlayerSession session,
        CareerSnapshot career,
        int rewardPaid,
        bool jobCompleted,
        string? notice,
        CancellationToken cancellationToken)
    {
        return SendAsync(session, new
        {
            type = "careerState",
            career,
            rewardPaid,
            jobCompleted,
            notice
        }, cancellationToken);
    }

    private async Task HandleChatAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "text", MaxChatCharacters, out var rawText))
        {
            await SendErrorAsync(session, "invalid_chat",
                "Chat messages must contain 1–180 characters.",
                cancellationToken);
            return;
        }

        // Keep ordinary Unicode text (including Persian ZWNJ), but remove control
        // and bidirectional override characters before it reaches other clients.
        var cleanedCharacters = rawText
            .Select(character =>
                char.IsControl(character) || IsChatDirectionControl(character)
                    ? ' '
                    : character)
            .ToArray();

        var cleanText = string.Join(
            " ",
            new string(cleanedCharacters).Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries));

        if (cleanText.Length is < 1 or > MaxChatCharacters)
        {
            await SendErrorAsync(session, "invalid_chat",
                "Chat messages must contain 1–180 visible characters.",
                cancellationToken);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if (now - session.LastChatAt < ChatCooldown)
        {
            await SendErrorAsync(session, "chat_rate_limited",
                "Please wait a moment before sending another chat message.",
                cancellationToken);
            return;
        }

        session.LastChatAt = now;

        var payload = new
        {
            type = "chatMessage",
            playerId = session.State.PlayerId,
            displayName = session.State.DisplayName,
            chatText = cleanText,
            sentAtUtc = now
        };

        // Echo to the sender, then relay only to players nearby in the same area.
        await SendAsync(session, payload, cancellationToken);
        await BroadcastNearbyAsync(
            payload,
            session.State,
            ChatRadius,
            session.State.PlayerId,
            cancellationToken);
    }

    private static bool IsChatDirectionControl(char character)
    {
        var codePoint = (int)character;
        return (codePoint >= 0x202A && codePoint <= 0x202E) ||
               (codePoint >= 0x2066 && codePoint <= 0x2069);
    }

    private async Task HandleEmoteAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "emoteId", 24, out var emoteId) ||
            !AllowedEmotes.Contains(emoteId))
        {
            await SendErrorAsync(session, "invalid_emote",
                "Allowed prototype emotes: sit, stand, wave, greet, clap, cheer, dance, point.",
                cancellationToken);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if (now - session.LastEmoteAt < TimeSpan.FromMilliseconds(900))
        {
            await SendErrorAsync(session, "rate_limited",
                "Please wait before starting another emote.",
                cancellationToken);
            return;
        }

        session.LastEmoteAt = now;
        var normalizedEmote = emoteId.ToLowerInvariant();

        // Sitting is a persistent pose. Other emotes are one-shot animation
        // events and must not replay whenever a later movement update is received.
        session.State = session.State with
        {
            ActiveEmote = normalizedEmote == "sit" ? "sit" : null
        };

        await BroadcastNearbyAsync(new
        {
            type = "playerEmote",
            playerId = session.State.PlayerId,
            emoteId = normalizedEmote,
            startedAtUtc = now
        }, session.State, EmoteRadius, session.State.PlayerId, cancellationToken);
    }

    private bool AllowPositionUpdate(PlayerSession session)
    {
        var now = DateTimeOffset.UtcNow;

        if (now - session.PositionWindowStartedAt >= TimeSpan.FromSeconds(1))
        {
            session.PositionWindowStartedAt = now;
            session.PositionUpdatesInWindow = 0;
        }

        session.PositionUpdatesInWindow++;
        return session.PositionUpdatesInWindow <= MaxPositionUpdatesPerSecond;
    }

    private PlayerAddResult TryAddPlayer(PlayerSession session)
    {
        lock (_playersLock)
        {
            if (_players.ContainsKey(session.State.PlayerId))
            {
                return PlayerAddResult.AlreadyOnline;
            }

            if (_players.Count >= MaxPlayers)
            {
                return PlayerAddResult.ServerFull;
            }

            _players.Add(session.State.PlayerId, session);
            return PlayerAddResult.Added;
        }
    }

    private bool RemovePlayer(Guid playerId)
    {
        lock (_playersLock)
        {
            return _players.Remove(playerId);
        }
    }

    private PlayerSession[] GetPlayers()
    {
        lock (_playersLock)
        {
            return _players.Values.ToArray();
        }
    }

    private async Task BroadcastAsync(
        object payload,
        Guid exceptPlayerId,
        CancellationToken cancellationToken)
    {
        var recipients = GetPlayers()
            .Where(player => player.State.PlayerId != exceptPlayerId)
            .ToArray();

        await BroadcastToAsync(recipients, payload, cancellationToken);
    }

    private async Task BroadcastNearbyAsync(
        object payload,
        PlayerState source,
        float radius,
        Guid exceptPlayerId,
        CancellationToken cancellationToken)
    {
        var radiusSquared = radius * radius;
        var recipients = GetPlayers()
            .Where(player => player.State.PlayerId != exceptPlayerId)
            .Where(player =>
                player.State.WorldId == source.WorldId &&
                player.State.InteriorId == source.InteriorId &&
                DistanceSquared(player.State, source) <= radiusSquared)
            .ToArray();

        await BroadcastToAsync(recipients, payload, cancellationToken);
    }

    private async Task BroadcastToAsync(
        PlayerSession[] recipients,
        object payload,
        CancellationToken cancellationToken)
    {
        var results = await Task.WhenAll(recipients.Select(async player =>
            (Player: player, Sent: await TrySendAsync(player, payload, cancellationToken))));

        foreach (var result in results)
        {
            if (result.Sent || !RemovePlayer(result.Player.State.PlayerId))
            {
                continue;
            }

            _logger.LogDebug(
                "Removed disconnected player {PlayerId} after a failed broadcast.",
                result.Player.State.PlayerId);

            await RemovePlayerVehicleAsync(result.Player.State.PlayerId);
            await HandleGroupPlayerDisconnectedAsync(result.Player.State.PlayerId);
            await _voice.RemoveParticipantAsync(
                result.Player.State.PlayerId,
                CancellationToken.None);

            // Notify remaining players, but never let one dead socket abort the
            // original broadcast or take down the player who caused the event.
            await BroadcastAsync(new
            {
                type = "playerLeft",
                playerId = result.Player.State.PlayerId
            }, Guid.Empty, CancellationToken.None);
        }
    }

    private async Task<bool> TrySendAsync(
        PlayerSession session,
        object payload,
        CancellationToken cancellationToken)
    {
        if (session.Socket.State != WebSocketState.Open)
        {
            return false;
        }

        if (!_accounts.IsSessionFingerprintActive(
                session.SessionFingerprint,
                session.State.PlayerId))
        {
            session.Socket.Abort();
            return false;
        }

        using var sendTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        sendTimeout.CancelAfter(ClientSendTimeout);

        try
        {
            await SendAsync(session, payload, sendTimeout.Token);
            return session.Socket.State == WebSocketState.Open;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // A client that cannot accept a message within the timeout is stale.
            session.Socket.Abort();
            return false;
        }
        catch (WebSocketException)
        {
            session.Socket.Abort();
            return false;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }

    private static float DistanceSquared(PlayerState first, PlayerState second)
    {
        var dx = first.X - second.X;
        var dy = first.Y - second.Y;
        var dz = first.Z - second.Z;
        return (dx * dx) + (dy * dy) + (dz * dz);
    }

    private static float DistanceSquaredToPoint(
        PlayerState player,
        float x,
        float y,
        float z)
    {
        var dx = player.X - x;
        var dy = player.Y - y;
        var dz = player.Z - z;
        return (dx * dx) + (dy * dy) + (dz * dz);
    }

    private static float DistanceSquaredToCoordinates(
        float firstX, float firstY, float firstZ,
        float secondX, float secondY, float secondZ)
    {
        var dx = firstX - secondX;
        var dy = firstY - secondY;
        var dz = firstZ - secondZ;
        return (dx * dx) + (dy * dy) + (dz * dz);
    }

    private bool IsPositionNearOwnedVehicle(
        Guid playerId,
        float x,
        float y,
        float z,
        float radius)
    {
        lock (_vehiclesLock)
        {
            return _spawnedVehicles.TryGetValue(playerId, out var vehicle) &&
                DistanceSquaredToCoordinates(
                    x, y, z,
                    vehicle.X, vehicle.Y, vehicle.Z) <= radius * radius;
        }
    }

    private static Task SendPositionCorrectionAsync(
        PlayerSession session,
        string reason,
        CancellationToken cancellationToken)
    {
        return SendAsync(session, new
        {
            type = "positionCorrected",
            x = session.State.X,
            y = session.State.Y,
            z = session.State.Z,
            heading = session.State.Heading,
            worldId = session.State.WorldId,
            interiorId = session.State.InteriorId,
            reason
        }, cancellationToken);
    }

    private static async Task<string?> ReceiveTextAsync(
        WebSocket socket,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];

        using var stream = new MemoryStream();
        WebSocketReceiveResult result;

        do
        {
            result = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                cancellationToken);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            if (result.MessageType != WebSocketMessageType.Text)
            {
                throw new InvalidDataException("Only text JSON messages are accepted by this prototype.");
            }

            if (stream.Length + result.Count > MaxMessageBytes)
            {
                throw new InvalidDataException("The message exceeds the 8 KiB prototype limit.");
            }

            stream.Write(buffer, 0, result.Count);
        }
        while (!result.EndOfMessage);

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, checked((int)stream.Length));
    }

    private static bool TryReadString(
        JsonElement root,
        string propertyName,
        int maxLength,
        out string value)
    {
        value = string.Empty;

        if (!root.TryGetProperty(propertyName, out var property) ||
            property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var candidate = property.GetString();
        if (string.IsNullOrWhiteSpace(candidate) || candidate.Length > maxLength)
        {
            return false;
        }

        value = candidate.Trim();
        return value.Length > 0;
    }

    private static bool TryReadFiniteSingle(
        JsonElement root,
        string propertyName,
        out float value)
    {
        value = 0f;

        return root.TryGetProperty(propertyName, out var property) &&
               property.ValueKind == JsonValueKind.Number &&
               property.TryGetSingle(out value) &&
               float.IsFinite(value);
    }

    private static bool TryReadSafeId(
        JsonElement root,
        string propertyName,
        string defaultValue,
        out string value)
    {
        value = defaultValue;

        if (!root.TryGetProperty(propertyName, out var property))
        {
            return true;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var candidate = property.GetString();
        // Private home areas include the owner's 32-character account ID plus
        // a property ID. Authorization is checked separately against the session.
        if (string.IsNullOrWhiteSpace(candidate) || candidate.Length > 96)
        {
            return false;
        }

        if (!candidate.All(character =>
                char.IsLetterOrDigit(character) || character is '_' or '-'))
        {
            return false;
        }

        value = candidate;
        return true;
    }

    private static async Task SendErrorAsync(
        PlayerSession? session,
        WebSocket socket,
        string code,
        string message,
        CancellationToken cancellationToken)
    {
        if (session is not null)
        {
            await SendErrorAsync(session, code, message, cancellationToken);
            return;
        }

        await SendDirectAsync(socket, new
        {
            type = "error",
            code,
            message
        }, cancellationToken);
    }

    private static Task SendErrorAsync(
        PlayerSession session,
        string code,
        string message,
        CancellationToken cancellationToken)
    {
        return SendAsync(session, new
        {
            type = "error",
            code,
            message
        }, cancellationToken);
    }

    private static async Task SendAsync(
        PlayerSession session,
        object payload,
        CancellationToken cancellationToken)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);

        await session.SendLock.WaitAsync(cancellationToken);
        try
        {
            if (session.Socket.State == WebSocketState.Open)
            {
                await session.Socket.SendAsync(
                    new ArraySegment<byte>(bytes),
                    WebSocketMessageType.Text,
                    true,
                    cancellationToken);
            }
        }
        finally
        {
            session.SendLock.Release();
        }
    }

    private static async Task SendDirectAsync(
        WebSocket socket,
        object payload,
        CancellationToken cancellationToken)
    {
        if (socket.State != WebSocketState.Open)
        {
            return;
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        await socket.SendAsync(
            new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text,
            true,
            cancellationToken);
    }

    private static async Task CloseQuietlyAsync(
        WebSocket socket,
        WebSocketCloseStatus status = WebSocketCloseStatus.NormalClosure,
        string description = "Connection closed.")
    {
        try
        {
            if (socket.State == WebSocketState.Open)
            {
                await socket.CloseAsync(status, description, CancellationToken.None);
            }
            else if (socket.State == WebSocketState.CloseReceived)
            {
                await socket.CloseOutputAsync(status, description, CancellationToken.None);
            }
        }
        catch (WebSocketException)
        {
            // The peer may already have closed the connection.
        }
        catch (ObjectDisposedException)
        {
            // The request pipeline already disposed the socket.
        }
    }

    private enum PlayerAddResult
    {
        Added,
        ServerFull,
        AlreadyOnline
    }
}
