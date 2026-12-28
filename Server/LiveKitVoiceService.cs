using Livekit.Server.Sdk.Dotnet;

namespace IranLifeOnline.Server;

/// <summary>
/// Issues short-lived LiveKit credentials and enforces server-owned proximity
/// subscriptions. Client tokens never include room-admin privileges.
/// </summary>
public sealed class LiveKitVoiceService
{
    public const float ProximityRadius = 35f;
    private const string RoomName = "ilo-main-outdoor-v1";

    private readonly string? _serverUrl;
    private readonly string? _apiKey;
    private readonly string? _apiSecret;
    private readonly RoomServiceClient? _rooms;
    private readonly ILogger<LiveKitVoiceService> _logger;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly Dictionary<string, HashSet<string>> _subscriptions =
        new(StringComparer.Ordinal);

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
            (serverUri.Scheme != "wss" && serverUri.Scheme != "https"))
        {
            _logger.LogWarning(
                "LiveKit voice is disabled because LIVEKIT_URL must use wss:// or https://.");
            _serverUrl = null;
            return;
        }

        var apiUri = new UriBuilder(serverUri)
        {
            Scheme = serverUri.Scheme == "wss" ? "https" : serverUri.Scheme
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
        var token = new AccessToken(_apiKey!, _apiSecret!)
            .WithIdentity(player.PlayerId.ToString("D"))
            // Do not put usernames, display names, email addresses, or other PII
            // in LiveKit identities, names, or room names.
            .WithGrants(new VideoGrants
            {
                RoomJoin = true,
                Room = RoomName,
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
            RoomName,
            expiresAt,
            ProximityRadius,
            AutoSubscribe: false);
    }

    public async Task RefreshSubscriptionsAsync(
        IReadOnlyCollection<PlayerState> gamePlayers,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured || gamePlayers.Count == 0)
        {
            if (IsConfigured && gamePlayers.Count == 0)
            {
                await RemoveAllParticipantsAsync(cancellationToken);
            }

            return;
        }

        if (!await _refreshGate.WaitAsync(0, cancellationToken))
        {
            return;
        }

        try
        {
            var playerStates = gamePlayers.ToDictionary(
                player => player.PlayerId,
                player => player);

            var response = await _rooms!.ListParticipants(
                new ListParticipantsRequest { Room = RoomName });

            var liveParticipants = response.Participants.ToArray();
            var activeIdentities = new HashSet<string>(
                liveParticipants.Select(participant => participant.Identity),
                StringComparer.Ordinal);

            // A voice participant without a live game WebSocket is removed. This
            // closes the audio path immediately after logout or game disconnect.
            foreach (var participant in liveParticipants)
            {
                if (!Guid.TryParse(participant.Identity, out var playerId) ||
                    !playerStates.ContainsKey(playerId))
                {
                    await RemoveParticipantCoreAsync(participant.Identity, cancellationToken);
                }
            }

            var publishers = liveParticipants
                .Where(participant =>
                    Guid.TryParse(participant.Identity, out var playerId) &&
                    playerStates.ContainsKey(playerId))
                .SelectMany(participant =>
                    participant.Tracks
                        .Where(track =>
                            track.Type == TrackType.Audio &&
                            track.Source == TrackSource.Microphone)
                        .Select(track => new
                        {
                            participant.Identity,
                            PlayerId = Guid.Parse(participant.Identity),
                            TrackSid = track.Sid
                        }))
                .ToArray();

            foreach (var subscriber in liveParticipants)
            {
                if (!Guid.TryParse(subscriber.Identity, out var subscriberId) ||
                    !playerStates.TryGetValue(subscriberId, out var subscriberState))
                {
                    continue;
                }

                var desired = publishers
                    .Where(publisher =>
                        publisher.PlayerId != subscriberId &&
                        playerStates.TryGetValue(publisher.PlayerId, out var publisherState) &&
                        IsNearby(subscriberState, publisherState))
                    .Select(publisher => publisher.TrackSid)
                    .Where(trackSid => !string.IsNullOrWhiteSpace(trackSid))
                    .ToHashSet(StringComparer.Ordinal);

                if (!_subscriptions.TryGetValue(subscriber.Identity, out var previous))
                {
                    previous = new HashSet<string>(StringComparer.Ordinal);
                }

                var toSubscribe = desired.Except(previous).ToArray();
                var toUnsubscribe = previous.Except(desired).ToArray();

                if (toSubscribe.Length > 0)
                {
                    var request = new UpdateSubscriptionsRequest
                    {
                        Room = RoomName,
                        Identity = subscriber.Identity,
                        Subscribe = true
                    };
                    request.TrackSids.AddRange(toSubscribe);
                    await _rooms!.UpdateSubscriptions(request);
                }

                if (toUnsubscribe.Length > 0)
                {
                    var request = new UpdateSubscriptionsRequest
                    {
                        Room = RoomName,
                        Identity = subscriber.Identity,
                        Subscribe = false
                    };
                    request.TrackSids.AddRange(toUnsubscribe);
                    await _rooms!.UpdateSubscriptions(request);
                }

                _subscriptions[subscriber.Identity] = desired;
            }

            foreach (var staleIdentity in _subscriptions.Keys
                         .Where(identity => !activeIdentities.Contains(identity))
                         .ToArray())
            {
                _subscriptions.Remove(staleIdentity);
            }
        }
        catch (Exception exception)
        {
            // Voice failures must not stop the dedicated game server or movement.
            _logger.LogWarning(exception, "LiveKit proximity subscription refresh failed.");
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
            await RemoveParticipantCoreAsync(
                playerId.ToString("D"),
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogDebug(
                exception,
                "LiveKit participant cleanup failed for {PlayerId}.",
                playerId);
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private async Task RemoveAllParticipantsAsync(CancellationToken cancellationToken)
    {
        if (!await _refreshGate.WaitAsync(0, cancellationToken))
        {
            return;
        }

        try
        {
            var response = await _rooms!.ListParticipants(
                new ListParticipantsRequest { Room = RoomName });

            foreach (var participant in response.Participants)
            {
                await RemoveParticipantCoreAsync(participant.Identity, cancellationToken);
            }

            _subscriptions.Clear();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "LiveKit empty-room cleanup failed.");
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private async Task RemoveParticipantCoreAsync(
        string identity,
        CancellationToken cancellationToken)
    {
        if (_rooms is null || string.IsNullOrWhiteSpace(identity))
        {
            return;
        }

        try
        {
            await _rooms.RemoveParticipant(new RoomParticipantIdentity
            {
                Room = RoomName,
                Identity = identity
            });

            _subscriptions.Remove(identity);
        }
        catch (Exception exception)
        {
            // The participant may already have disconnected; that is a successful
            // cleanup outcome from the game's point of view.
            _logger.LogDebug(
                exception,
                "LiveKit participant {Identity} was already absent or could not be removed.",
                identity);
        }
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
