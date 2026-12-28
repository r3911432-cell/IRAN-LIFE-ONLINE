namespace IranLifeOnline.Server;

public sealed record RegisterRequest(
    string? UserName,
    string? DisplayName,
    string? Password);

public sealed record LoginRequest(
    string? UserName,
    string? Password);

public sealed record AccountProfile(
    Guid AccountId,
    string UserName,
    string DisplayName,
    DateTimeOffset CreatedAtUtc);

public sealed record AuthSession(
    string SessionToken,
    DateTimeOffset ExpiresAtUtc,
    AccountProfile Profile);

public sealed record AccountOperationResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    AuthSession? Session);
