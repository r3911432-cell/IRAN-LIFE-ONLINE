using Livekit.Server.Sdk.Dotnet;

namespace IranLifeOnline.Server;

/// <summary>
/// Issues short-lived LiveKit credentials and forwards audio only between players
/// that the authoritative game state places within the proximity radius.
/// Each player receives a token for their own private room; clients cannot join
/// another player's room or choose the participants forwarded into theirs.
/// </summary>
public sealed class LiveKitVoiceService
{
    public const float ProximityRadius = 35f;
    private const string RoomPrefix = "ilo_voice_p_";

    private readonly string? _serverUrl;
    private readonly string? _apiKey;
    private readonly string? _apiSecret;
    private readonly RoomServiceClient? _rooms;
    private readonly ILogger<LiveKitVoiceService> _logger;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly HashSet<(Guid PublisherId, Guid ListenerId)> _forwardedPairs = new();
    private readonly HashSet<Guid> _knownGamePlayers = new();

    public LiveKitVoiceService(
        IConfiguration configuration,
        ILogger<LiveKitVoiceService> logger)
    {
        _logger = logger;
        _serverUrl = ReadSetting(configuration, "LiveKit:Url", "LIVEKIT_URL");
        _apiKey = ReadSetting(configuration, "LiveKit:ApiKey", "LIVEKIT_API_KEY");
        _apiSecret = ReadSetting(configuration, "LiveKit:ApiSecret", "LIVEKIT_API_SECRET");

        if (string.IsNullOrWhiteSpace(_serverUrl) ||
            string.IsNullOrWhiteSpace(_apiKey) ||
            string.IsNullOrWhiteSpace(_apiSecret) ||
            System.Text.Encoding.UTF8.GetByteCount(_apiSecret) < 32)
        {
            _serverUrl = null;
            return;
        }

        if (!Uri.TryCreate(_serverUrl, UriKind.Absolute, out var serverUri) ||
            serverUri.Scheme != "wss")
        {
            _logger.LogWarning(
                "LiveKit voice is disabled because LIVEKIT_URL must use the secure wss:// endpoint.");
            _serverUrl = null;
            return;
        }

        var apiUri = new UriBuilder(serverUri)
        {
            Scheme = "https"
        };

        _rooms = new RoomServiceClient(apiUri.Uri.AbsoluteUri, _apiKey, _apiSecret);
    }

    public bool IsConfigured => _serverUrl is not null &&
                                _apiKey is not null &&
                                _apiSecret is not null &&
                                _rooms is not null;

    public VoiceSessionDetails? CreateSession(PlayerState player)
    {
        if (!IsConfigured ||
            player.PlayerId == Guid.Empty ||
            player.WorldId != "main" ||
            player.InteriorId != "outdoor")
        {
            return null;
        }

        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(2);
        var roomName = GetPersonalRoomName(player.PlayerId);
        var token = new AccessToken(_apiKey!, _apiSecret!)
            .WithIdentity(player.PlayerId.ToString("D"))
            // Do not put usernames, display names, email addresses, or other PII
            // in LiveKit identities, names, or room names.
            .WithGrants(new VideoGrants
            {
                RoomJoin = true,
                Room = roomName,
                CanPublish = true,
                CanPublishData = false,
                CanSubscribe = true,
                CanPublishSources = ["microphone"]
            })
            .WithExpiration(expiresAt)
            .ToJwt();

        return new VoiceSessionDetails(
            _serverUrl!,
            token,
            roomName,
            expiresAt,
            ProximityRadius,
            AutoSubscribe: true);
    }

    public async Task RefreshSubscriptionsAsync(
        IReadOnlyCollection<PlayerState> gamePlayers,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            return;
        }

        if (!await _refreshGate.WaitAsync(0, cancellationToken))
        {
            return;
        }

        try
        {
            if (gamePlayers.Count == 0)
            {
                await RemoveAllVoiceRoomsAsync(cancellationToken);
                return;
            }

            var playerStates = gamePlayers.ToDictionary(
                player => player.PlayerId,
                player => player);

            var currentGamePlayerIds = playerStates.Keys.ToHashSet();
            foreach (var stalePlayerId in _knownGamePlayers
                         .Except(currentGamePlayerIds)
                         .ToArray())
            {
                try
                {
                    await _rooms!.DeleteRoom(new DeleteRoomRequest
                    {
                        Room = GetPersonalRoomName(stalePlayerId)
                    });
                }
                catch (Exception exception)
                {
                    _logger.LogDebug(
                        exception,
                        "Expired player's LiveKit room was already absent for {PlayerId}.",
                        stalePlayerId);
                }

                _knownGamePlayers.Remove(stalePlayerId);
            }

            foreach (var playerId in currentGamePlayerIds)
            {
                _knownGamePlayers.Add(playerId);
            }

            var connectedVoiceParticipants = new Dictionary<Guid, ParticipantInfo>();
            foreach (var player in gamePlayers)
            {
                try
                {
                    var participant = await _rooms!.GetParticipant(
                        new RoomParticipantIdentity
                        {
                            Room = GetPersonalRoomName(player.PlayerId),
                            Identity = player.PlayerId.ToString("D")
                        });

                    connectedVoiceParticipants[player.PlayerId] = participant;
                }
                catch
                {
                    // A player may be in the game but has not joined voice.
                }
            }

            var activePublishers = connectedVoiceParticipants
                .Where(entry => entry.Value.Tracks.Any(track =>
                    track.Type == TrackType.Audio &&
                    track.Source == TrackSource.Microphone))
                .Select(entry => entry.Key)
                .ToArray();

            var desiredPairs = new HashSet<(Guid PublisherId, Guid ListenerId)>();
            foreach (var publisherId in activePublishers)
            {
                if (!playerStates.TryGetValue(publisherId, out var publisherState))
                {
                    continue;
                }

                foreach (var listenerId in connectedVoiceParticipants.Keys)
                {
                    if (listenerId == publisherId ||
                        !playerStates.TryGetValue(listenerId, out var listenerState) ||
                        !IsNearby(publisherState, listenerState))
                    {
                        continue;
                    }

                    desiredPairs.Add((publisherId, listenerId));
                }
            }

            // ForwardParticipant creates an audio-only presence inside the listener's
            // personal room. A token for one player's room cannot join any other room.
            foreach (var pair in desiredPairs.Except(_forwardedPairs).ToArray())
            {
                try
                {
                    await _rooms!.ForwardParticipant(new ForwardParticipantRequest
                    {
                        Room = GetPersonalRoomName(pair.PublisherId),
                        Identity = pair.PublisherId.ToString("D"),
                        DestinationRoom = GetPersonalRoomName(pair.ListenerId)
                    });

                    _forwardedPairs.Add(pair);
                }
                catch (Exception exception)
                {
                    _logger.LogDebug(
                        exception,
                        "Could not forward nearby voice from {PublisherId} to {ListenerId}.",
                        pair.PublisherId,
                        pair.ListenerId);
                }
            }

            // Removing the forwarded participant from the destination room stops the
            // forward. This is server-enforced; client settings cannot widen the range.
            foreach (var pair in _forwardedPairs.Except(desiredPairs).ToArray())
            {
                try
                {
                    await _rooms!.RemoveParticipant(new RoomParticipantIdentity
                    {
                        Room = GetPersonalRoomName(pair.ListenerId),
                        Identity = pair.PublisherId.ToString("D")
                    });
                }
                catch (Exception exception)
                {
                    _logger.LogDebug(
                        exception,
                        "Nearby voice forward was already absent for {PublisherId} -> {ListenerId}.",
                        pair.PublisherId,
                        pair.ListenerId);
                }
                finally
                {
                    _forwardedPairs.Remove(pair);
                }
            }
        }
        catch (Exception exception)
        {
            // Voice failures must not stop the dedicated game server or movement.
            _logger.LogWarning(exception, "LiveKit proximity reconciliation failed.");
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    public async Task RemoveParticipantAsync(
        Guid playerId,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured || playerId == Guid.Empty)
        {
            return;
        }

        await _refreshGate.WaitAsync(cancellationToken);
        try
        {
            // A forwarded publisher appears as a participant in each listener's
            // private room. Remove those remote copies explicitly when the publisher
            // leaves; deleting only the source room does not clean our local routing
            // registry and should not be relied on to remove destination participants.
            var affectedPairs = _forwardedPairs
                .Where(pair => pair.PublisherId == playerId ||
                               pair.ListenerId == playerId)
                .ToArray();

            foreach (var pair in affectedPairs)
            {
                try
                {
                    await _rooms!.RemoveParticipant(new RoomParticipantIdentity
                    {
                        Room = GetPersonalRoomName(pair.ListenerId),
                        Identity = pair.PublisherId.ToString("D")
                    });
                }
                catch (Exception exception)
                {
                    _logger.LogDebug(
                        exception,
                        "LiveKit forwarded participant was already absent during disconnect cleanup for {PublisherId} -> {ListenerId}.",
                        pair.PublisherId,
                        pair.ListenerId);
                }
                finally
                {
                    _forwardedPairs.Remove(pair);
                }
            }

            // Deleting the player's own room also removes their source participant
            // and any remaining remote tracks that LiveKit still associates with it.
            try
            {
                await _rooms!.DeleteRoom(new DeleteRoomRequest
                {
                    Room = GetPersonalRoomName(playerId)
                });
            }
            catch (Exception exception)
            {
                _logger.LogDebug(
                    exception,
                    "LiveKit private room was already absent for {PlayerId}.",
                    playerId);
            }

            _knownGamePlayers.Remove(playerId);
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private async Task RemoveAllVoiceRoomsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var rooms = await _rooms!.ListRooms(new ListRoomsRequest());
            foreach (var room in rooms.Rooms
                         .Where(room => room.Name.StartsWith(RoomPrefix, StringComparison.Ordinal))
                         .ToArray())
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await _rooms.DeleteRoom(new DeleteRoomRequest { Room = room.Name });
                }
                catch (Exception exception)
                {
                    _logger.LogDebug(
                        exception,
                        "LiveKit private room cleanup failed for {RoomName}.",
                        room.Name);
                }
            }

            _forwardedPairs.Clear();
            _knownGamePlayers.Clear();
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "No stale LiveKit voice rooms required cleanup.");
        }
    }

    private static string GetPersonalRoomName(Guid playerId)
    {
        return RoomPrefix + playerId.ToString("N");
    }

    private static bool IsNearby(PlayerState first, PlayerState second)
    {
        if (first.WorldId != second.WorldId ||
            first.InteriorId != second.InteriorId)
        {
            return false;
        }

        var dx = first.X - second.X;
        var dy = first.Y - second.Y;
        var dz = first.Z - second.Z;
        var radiusSquared = ProximityRadius * ProximityRadius;

        return (dx * dx) + (dy * dy) + (dz * dz) <= radiusSquared;
    }

    private static string? ReadSetting(
        IConfiguration configuration,
        string configurationKey,
        string environmentKey)
    {
        var value = configuration[configurationKey] ??
                    Environment.GetEnvironmentVariable(environmentKey);

        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

public sealed record VoiceSessionDetails(
    string ServerUrl,
    string ParticipantToken,
    string RoomName,
    DateTimeOffset ExpiresAtUtc,
    float ProximityRadius,
    bool AutoSubscribe);
