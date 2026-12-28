using System.Security.Cryptography;
using System.Text.Json;

namespace IranLifeOnline.Server;

/// <summary>
/// Persists game-only SIM numbers. ISF numbers are fictional account identifiers,
/// not routable telephone numbers.
/// </summary>
public sealed class PhoneStore
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<Guid, string> _numbersByAccount = new();
    private readonly Dictionary<string, Guid> _accountsByNumber =
        new(StringComparer.OrdinalIgnoreCase);

    private PhoneStore(string dataDirectory)
    {
        _filePath = Path.Combine(dataDirectory, "player-phone-numbers.json");
    }

    public static async Task<PhoneStore> CreateAsync(
        string dataDirectory,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            throw new ArgumentException("A data directory is required.", nameof(dataDirectory));
        }

        Directory.CreateDirectory(dataDirectory);
        var store = new PhoneStore(dataDirectory);
        if (!File.Exists(store._filePath))
        {
            return store;
        }

        await using var stream = new FileStream(
            store._filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 8 * 1024,
            useAsync: true);

        var entries = await JsonSerializer.DeserializeAsync<List<PhoneNumberEntry>>(
            stream, JsonOptions, cancellationToken) ?? [];

        foreach (var entry in entries)
        {
            if (entry.AccountId == Guid.Empty || !IsValidNumber(entry.PhoneNumber) ||
                !store._numbersByAccount.TryAdd(entry.AccountId, entry.PhoneNumber) ||
                !store._accountsByNumber.TryAdd(entry.PhoneNumber, entry.AccountId))
            {
                throw new InvalidDataException(
                    "The phone-number store contains an invalid or duplicate SIM record. Refusing to overwrite it.");
            }
        }

        return store;
    }

    public async Task<string?> GetPhoneNumberAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return _numbersByAccount.TryGetValue(accountId, out var phoneNumber)
                ? phoneNumber
                : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> GetOrAssignPhoneNumberAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        if (accountId == Guid.Empty)
        {
            throw new ArgumentException("A valid account is required.", nameof(accountId));
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_numbersByAccount.TryGetValue(accountId, out var existing))
            {
                return existing;
            }

            var phoneNumber = CreateUniqueNumberLocked();
            _numbersByAccount.Add(accountId, phoneNumber);
            _accountsByNumber.Add(phoneNumber, accountId);

            try
            {
                await SaveLockedAsync(cancellationToken);
            }
            catch
            {
                _numbersByAccount.Remove(accountId);
                _accountsByNumber.Remove(phoneNumber);
                throw;
            }

            return phoneNumber;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<Guid?> FindAccountIdAsync(
        string? phoneNumber,
        CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeNumber(phoneNumber);
        if (!IsValidNumber(normalized))
        {
            return null;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            return _accountsByNumber.TryGetValue(normalized, out var accountId)
                ? accountId
                : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public static bool IsValidNumber(string? phoneNumber)
    {
        var value = NormalizeNumber(phoneNumber);
        if (value.Length != 12 ||
            !value.StartsWith("ISF-", StringComparison.Ordinal))
        {
            return false;
        }

        for (var index = 4; index < value.Length; index++)
        {
            if (index == 7)
            {
                if (value[index] != '-')
                {
                    return false;
                }
            }
            else if (!char.IsDigit(value[index]))
            {
                return false;
            }
        }

        return true;
    }

    private string CreateUniqueNumberLocked()
    {
        for (var attempt = 0; attempt < 64; attempt++)
        {
            var digits = RandomNumberGenerator.GetInt32(0, 10_000_000)
                .ToString("D7", System.Globalization.CultureInfo.InvariantCulture);
            var candidate = "ISF-" + digits[..3] + "-" + digits[3..];
            if (!_accountsByNumber.ContainsKey(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Could not allocate a unique in-game SIM number.");
    }

    private async Task SaveLockedAsync(CancellationToken cancellationToken)
    {
        var entries = _numbersByAccount
            .OrderBy(pair => pair.Key)
            .Select(pair => new PhoneNumberEntry(pair.Key, pair.Value))
            .ToArray();

        var temporaryPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 8 * 1024,
                useAsync: true))
            {
                await JsonSerializer.SerializeAsync(
                    stream, entries, JsonOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
            catch (IOException)
            {
                // A stale temporary file is harmless; the committed file remains intact.
            }
            catch (UnauthorizedAccessException)
            {
                // Preserve the original storage error.
            }
        }
    }

    private static string NormalizeNumber(string? phoneNumber)
    {
        return (phoneNumber ?? string.Empty).Trim().ToUpperInvariant();
    }

    private sealed record PhoneNumberEntry(Guid AccountId, string PhoneNumber);
}
