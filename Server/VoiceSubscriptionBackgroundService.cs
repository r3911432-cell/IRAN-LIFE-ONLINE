namespace IranLifeOnline.Server;

/// <summary>
/// Reconciles LiveKit audio forwarding against the latest authenticated game positions.
/// Each player is joined to a private room; the coordinator forwards a microphone
/// track into another player's room only while the pair is inside the server-owned radius.
/// </summary>
public sealed class VoiceSubscriptionBackgroundService : BackgroundService
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(2);

    private readonly GameHub _gameHub;
    private readonly LiveKitVoiceService _voice;
    private readonly ILogger<VoiceSubscriptionBackgroundService> _logger;

    public VoiceSubscriptionBackgroundService(
        GameHub gameHub,
        LiveKitVoiceService voice,
        ILogger<VoiceSubscriptionBackgroundService> logger)
    {
        _gameHub = gameHub;
        _voice = voice;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_voice.IsConfigured)
        {
            _logger.LogInformation(
                "Proximity voice is not configured. Set LIVEKIT_URL, LIVEKIT_API_KEY, and LIVEKIT_API_SECRET to enable it.");
            return;
        }

        using var timer = new PeriodicTimer(RefreshInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await _voice.RefreshSubscriptionsAsync(
                    _gameHub.GetPlayerStates(),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Voice proximity coordinator iteration failed.");
            }
        }
    }
}
