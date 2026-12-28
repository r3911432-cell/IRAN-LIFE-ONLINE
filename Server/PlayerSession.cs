using System.Net.WebSockets;

namespace IranLifeOnline.Server;

public sealed class PlayerSession(WebSocket socket, PlayerState state, string sessionFingerprint)
{
    public WebSocket Socket { get; } = socket;

    public PlayerState State { get; set; } = state;

    public string SessionFingerprint { get; } = sessionFingerprint;

    public SemaphoreSlim SendLock { get; } = new(1, 1);

    public DateTimeOffset PositionWindowStartedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset LastPositionAcceptedAt { get; set; } = DateTimeOffset.UtcNow;

    public int PositionUpdatesInWindow { get; set; }

    public DateTimeOffset LastEmoteAt { get; set; } = DateTimeOffset.MinValue;

    public DateTimeOffset LastSkinChangeAt { get; set; } = DateTimeOffset.MinValue;

    public DateTimeOffset LastChatAt { get; set; } = DateTimeOffset.MinValue;

    public DateTimeOffset LastJobActionAt { get; set; } = DateTimeOffset.MinValue;

    public DateTimeOffset LastMissionActionAt { get; set; } = DateTimeOffset.MinValue;

    public DateTimeOffset LastPhoneActionAt { get; set; } = DateTimeOffset.MinValue;

    public DateTimeOffset LastLicenseActionAt { get; set; } = DateTimeOffset.MinValue;

    public DateTimeOffset LastLawActionAt { get; set; } = DateTimeOffset.MinValue;

    public bool HasDriverLicense { get; set; }

    public DateTimeOffset? DetainedUntilUtc { get; set; }
}

public sealed record PlayerState(
    Guid PlayerId,
    string DisplayName,
    float X,
    float Y,
    float Z,
    float Heading,
    string WorldId,
    string InteriorId,
    string? ActiveEmote,
    string SkinId = "urban_blue");
