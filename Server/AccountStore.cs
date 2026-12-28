using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace IranLifeOnline.Server;

public sealed class AccountStore
{
    private const int PasswordIterations = 600_000;
    private const int PasswordSaltBytes = 16;
    private const int PasswordHashBytes = 32;
    private static readonly byte[] DummyPasswordSalt = RandomNumberGenerator.GetBytes(PasswordSaltBytes);
    private static readonly byte[] DummyPasswordHash = HashPassword(
        "not-a-real-account-password",
        DummyPasswordSalt);
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);

    private static readonly JsonSerializerOptions StorageJsonOptions =
        new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _filePath;
    private readonly SemaphoreSlim _fileGate = new(1, 1);
    private readonly Dictionary<string, StoredAccount> _accounts =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ActiveSession> _sessions =
        new(StringComparer.Ordinal);

    private AccountStore(string dataDirectory)
    {
        _filePath = Path.Combine(dataDirectory, "accounts.json");
    }

    public static async Task<AccountStore> CreateAsync(
        string dataDirectory,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            throw new ArgumentException("A data directory is required.", nameof(dataDirectory));
        }

        Directory.CreateDirectory(dataDirectory);
        var store = new AccountStore(dataDirectory);

        if (!File.Exists(store._filePath))
        {
            return store;
        }

        await using var stream = new FileStream(
            store._filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 16 * 1024,
            useAsync: true);

        var accounts = await JsonSerializer.DeserializeAsync<List<StoredAccount>>(
            stream,
            StorageJsonOptions,
            cancellationToken) ?? [];

        foreach (var account in accounts)
        {
            if (account.AccountId == Guid.Empty ||
                string.IsNullOrWhiteSpace(account.UserName) ||
                string.IsNullOrWhiteSpace(account.DisplayName) ||
                string.IsNullOrWhiteSpace(account.PasswordSalt) ||
                string.IsNullOrWhiteSpace(account.PasswordHash))
            {
                throw new InvalidDataException(
                    "The account store contains an incomplete record. Refusing to overwrite it.");
            }

            try
            {
                var salt = Convert.FromBase64String(account.PasswordSalt);
                var hash = Convert.FromBase64String(account.PasswordHash);
                if (salt.Length != PasswordSaltBytes || hash.Length != PasswordHashBytes)
                {
                    throw new InvalidDataException("An account password record has an invalid length.");
                }
            }
            catch (FormatException exception)
            {
                throw new InvalidDataException(
                    "The account store contains invalid password data. Refusing to overwrite it.",
                    exception);
            }

            if (!store._accounts.TryAdd(account.UserName, account))
            {
                throw new InvalidDataException(
                    "The account store contains duplicate usernames. Refusing to overwrite it.");
            }
        }

        return store;
    }

    public async Task<bool> CheckStorageReadyAsync(
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        var probePath = Path.Combine(
            Path.GetDirectoryName(_filePath)!,
            $".storage-ready-{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var stream = new FileStream(
                probePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 1,
                useAsync: true))
            {
                await stream.WriteAsync(new byte[] { 0x52 }, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            try
            {
                File.Delete(probePath);
            }
            catch (IOException)
            {
                // A failed cleanup is surfaced by storage monitoring/logs separately.
            }
            catch (UnauthorizedAccessException)
            {
                // Do not hide the original readiness result during cleanup.
            }

            _fileGate.Release();
        }
    }

    public async Task<AccountOperationResult> RegisterAsync(
        string? userName,
        string? displayName,
        string? password,
        CancellationToken cancellationToken = default)
    {
        var normalizedUserName = NormalizeUserName(userName);
        if (!IsValidUserName(normalizedUserName))
        {
            return Failure(
                "invalid_username",
                "Username must be 3–24 characters and use only English letters, numbers, or underscore.");
        }

        var cleanDisplayName = (displayName ?? string.Empty).Trim();
        if (cleanDisplayName.Length is < 2 or > 20 ||
            cleanDisplayName.Any(char.IsControl))
        {
            return Failure(
                "invalid_display_name",
                "Display name must be 2–20 characters and cannot contain control characters.");
        }

        if (password is null || password.Length is < 12 or > 128)
        {
            return Failure(
                "invalid_password",
                "Password must be between 12 and 128 characters.");
        }

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            if (_accounts.ContainsKey(normalizedUserName))
            {
                return Failure("username_taken", "That username is already registered.");
            }
        }
        finally
        {
            _fileGate.Release();
        }

        var salt = RandomNumberGenerator.GetBytes(PasswordSaltBytes);
        var hash = HashPassword(password, salt);

        var account = new StoredAccount(
            Guid.NewGuid(),
            normalizedUserName,
            cleanDisplayName,
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash),
            DateTimeOffset.UtcNow);

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            if (_accounts.ContainsKey(normalizedUserName))
            {
                return Failure("username_taken", "That username is already registered.");
            }

            _accounts.Add(normalizedUserName, account);
            try
            {
                await SaveLockedAsync(cancellationToken);
            }
            catch
            {
                _accounts.Remove(normalizedUserName);
                throw;
            }
        }
        finally
        {
            _fileGate.Release();
        }

        return Success(CreateSession(ToProfile(account)));
    }

    public async Task<AccountOperationResult> LoginAsync(
        string? userName,
        string? password,
        CancellationToken cancellationToken = default)
    {
        var normalizedUserName = NormalizeUserName(userName);
        if (!IsValidUserName(normalizedUserName) ||
            password is null ||
            password.Length is 0 or > 128)
        {
            return Failure("invalid_credentials", "Username or password is incorrect.");
        }

        StoredAccount? account;

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            _accounts.TryGetValue(normalizedUserName, out account);
        }
        finally
        {
            _fileGate.Release();
        }

        if (account is null)
        {
            var dummyHash = HashPassword(password, DummyPasswordSalt);
            CryptographicOperations.FixedTimeEquals(DummyPasswordHash, dummyHash);
            return Failure("invalid_credentials", "Username or password is incorrect.");
        }

        var salt = Convert.FromBase64String(account.PasswordSalt);
        var expectedHash = Convert.FromBase64String(account.PasswordHash);
        var suppliedHash = HashPassword(password, salt);

        if (!CryptographicOperations.FixedTimeEquals(expectedHash, suppliedHash))
        {
            return Failure("invalid_credentials", "Username or password is incorrect.");
        }

        return Success(CreateSession(ToProfile(account)));
    }

    public AccountProfile? GetProfileForSession(string? sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken) ||
            sessionToken.Length is < 40 or > 128)
        {
            return null;
        }

        var key = GetSessionKey(sessionToken);
        if (!_sessions.TryGetValue(key, out var session))
        {
            return null;
        }

        if (session.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            _sessions.TryRemove(key, out _);
            return null;
        }

        return session.Profile;
    }

    public string? GetActiveSessionFingerprint(
        string? sessionToken,
        Guid accountId)
    {
        var profile = GetProfileForSession(sessionToken);
        if (profile is null || profile.AccountId != accountId || sessionToken is null)
        {
            return null;
        }

        return GetSessionKey(sessionToken);
    }

    public bool IsSessionFingerprintActive(
        string? fingerprint,
        Guid accountId)
    {
        if (string.IsNullOrWhiteSpace(fingerprint) || fingerprint.Length != 64 ||
            !_sessions.TryGetValue(fingerprint, out var session))
        {
            return false;
        }

        if (session.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            _sessions.TryRemove(fingerprint, out _);
            return false;
        }

        return session.Profile.AccountId == accountId;
    }

    public bool RevokeSession(string? sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken) ||
            sessionToken.Length is < 40 or > 128)
        {
            return false;
        }

        return _sessions.TryRemove(GetSessionKey(sessionToken), out _);
    }

    private async Task SaveLockedAsync(CancellationToken cancellationToken)
    {
        var temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        var snapshot = _accounts.Values
            .OrderBy(account => account.UserName, StringComparer.Ordinal)
            .ToArray();

        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 16 * 1024,
                useAsync: true))
            {
                await JsonSerializer.SerializeAsync(
                    stream,
                    snapshot,
                    StorageJsonOptions,
                    cancellationToken);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static byte[] HashPassword(string password, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            PasswordIterations,
            HashAlgorithmName.SHA256,
            PasswordHashBytes);
    }

    private static string NormalizeUserName(string? userName)
    {
        return (userName ?? string.Empty).Trim().ToLowerInvariant();
    }

    private static bool IsValidUserName(string userName)
    {
        if (userName.Length is < 3 or > 24)
        {
            return false;
        }

        return userName.All(character =>
            character is >= 'a' and <= 'z' or
            >= '0' and <= '9' or
            '_');
    }

    private static AccountProfile ToProfile(StoredAccount account)
    {
        return new AccountProfile(
            account.AccountId,
            account.UserName,
            account.DisplayName,
            account.CreatedAtUtc);
    }

    private AuthSession CreateSession(AccountProfile profile)
    {
        var tokenBytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToBase64String(tokenBytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        var expiresAt = DateTimeOffset.UtcNow.Add(SessionLifetime);
        _sessions[GetSessionKey(token)] = new ActiveSession(profile, expiresAt);

        return new AuthSession(token, expiresAt, profile);
    }

    private static string GetSessionKey(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }

    private static AccountOperationResult Success(AuthSession session)
    {
        return new AccountOperationResult(true, null, null, session);
    }

    private static AccountOperationResult Failure(string code, string message)
    {
        return new AccountOperationResult(false, code, message, null);
    }

    private sealed record StoredAccount(
        Guid AccountId,
        string UserName,
        string DisplayName,
        string PasswordSalt,
        string PasswordHash,
        DateTimeOffset CreatedAtUtc);

    private sealed record ActiveSession(
        AccountProfile Profile,
        DateTimeOffset ExpiresAtUtc);
}
