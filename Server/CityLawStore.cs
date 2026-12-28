using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed record CityLawSnapshot(
    int ActiveCitations,
    int TotalCitations,
    int WantedLevel,
    bool IsDetained,
    DateTimeOffset? DetentionUntilUtc,
    int SentenceSeconds,
    int RemainingSeconds,
    bool LawyerAppealAvailable);

public sealed record CityLawActionResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    CityLawSnapshot Snapshot,
    bool CitationIssued = false);

/// <summary>
/// Persistent, non-violent city-law gameplay: verified in-game traffic citations,
/// voluntary station processing, timed holding and a one-time lawyer appeal.
/// This system does not implement pursuits, weapons or evasion gameplay.
/// </summary>
public sealed class CityLawStore
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private static readonly TimeSpan CitationCooldown = TimeSpan.FromSeconds(20);

    private readonly string _filePath;
    private readonly SemaphoreSlim _fileGate = new(1, 1);
    private readonly Dictionary<Guid, StoredLegalRecord> _records = new();

    private CityLawStore(string dataDirectory)
    {
        _filePath = Path.Combine(dataDirectory, "player-city-law.json");
    }

    public static async Task<CityLawStore> CreateAsync(
        string dataDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        Directory.CreateDirectory(dataDirectory);

        var store = new CityLawStore(dataDirectory);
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

        var stored = await JsonSerializer.DeserializeAsync<List<StoredLegalRecord>>(
            stream, JsonOptions, cancellationToken) ?? new List<StoredLegalRecord>();

        foreach (var record in stored)
        {
            if (record.AccountId == Guid.Empty ||
                record.ActiveCitations < 0 ||
                record.TotalCitations < record.ActiveCitations ||
                record.SentenceSeconds is < 0 or > 10800 ||
                (record.DetentionUntilUtc is null && record.SentenceSeconds != 0))
            {
                throw new InvalidDataException(
                    "The city-law store contains an invalid player record. Refusing to overwrite it.");
            }

            if (!store._records.TryAdd(record.AccountId, record))
            {
                throw new InvalidDataException(
                    "The city-law store contains duplicate player IDs. Refusing to overwrite it.");
            }
        }

        return store;
    }

    public async Task<bool> CheckStorageReadyAsync(
        CancellationToken cancellationToken = default)
    {
        var probePath = Path.Combine(
            Path.GetDirectoryName(_filePath)!,
            ".city-law-ready-" + Guid.NewGuid().ToString("N") + ".tmp");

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
                await stream.WriteAsync(new byte[] { 0x4C }, cancellationToken);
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
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    public async Task<CityLawSnapshot> GetSnapshotAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var record = GetOrCreate(accountId);
            var normalized = NormalizeExpiredDetention(record);
            if (!ReferenceEquals(normalized, record))
            {
                _records[accountId] = normalized;
                await SaveLockedAsync(cancellationToken);
                record = normalized;
            }

            return BuildSnapshot(record);
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<CityLawActionResult> RecordTrafficViolationAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _records.TryGetValue(accountId, out var oldRecord);
            var record = NormalizeExpiredDetention(oldRecord ?? CreateRecord(accountId));
            var now = DateTimeOffset.UtcNow;

            if (record.DetentionUntilUtc is not null ||
                (record.LastCitationAtUtc is not null &&
                 now - record.LastCitationAtUtc.Value < CitationCooldown))
            {
                return new CityLawActionResult(
                    true, null, null, BuildSnapshot(record), CitationIssued: false);
            }

            var updated = record with
            {
                ActiveCitations = checked(record.ActiveCitations + 1),
                TotalCitations = checked(record.TotalCitations + 1),
                LastCitationAtUtc = now
            };

            _records[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldRecord, cancellationToken);

            var level = GetWantedLevel(updated.ActiveCitations);
            var notice = level == 0
                ? "Traffic citation recorded. Drive carefully in the central district."
                : "Repeated traffic citations recorded. Visit the city police service centre to resolve your case.";

            return new CityLawActionResult(
                true, null, notice, BuildSnapshot(updated), CitationIssued: true);
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<CityLawActionResult> StartDetentionAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _records.TryGetValue(accountId, out var oldRecord);
            var record = NormalizeExpiredDetention(oldRecord ?? CreateRecord(accountId));
            if (record.DetentionUntilUtc is not null)
            {
                return Failure("already_detained",
                    "Your city-law sentence is already being served.", BuildSnapshot(record));
            }

            var wantedLevel = GetWantedLevel(record.ActiveCitations);
            if (wantedLevel == 0)
            {
                return Failure("no_open_case",
                    "There is no outstanding city-law case to process.", BuildSnapshot(record));
            }

            var seconds = GetSentenceSeconds(wantedLevel);
            var updated = record with
            {
                DetentionUntilUtc = DateTimeOffset.UtcNow.AddSeconds(seconds),
                SentenceSeconds = seconds,
                LawyerAppealUsed = false
            };

            _records[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldRecord, cancellationToken);

            return new CityLawActionResult(
                true, null,
                "Your in-game case has been processed. The timed sentence has started.",
                BuildSnapshot(updated));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<CityLawActionResult> AppealWithLawyerAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _records.TryGetValue(accountId, out var oldRecord);
            var record = NormalizeExpiredDetention(oldRecord ?? CreateRecord(accountId));
            if (record.DetentionUntilUtc is null)
            {
                return Failure("not_detained",
                    "A lawyer appeal is available only while serving a city-law sentence.",
                    BuildSnapshot(record));
            }

            if (record.LawyerAppealUsed)
            {
                return Failure("lawyer_appeal_used",
                    "The one-time lawyer appeal for this sentence has already been used.",
                    BuildSnapshot(record));
            }

            var reducedSeconds = GetReducedSentenceSeconds(record.SentenceSeconds);
            var updated = record with
            {
                SentenceSeconds = reducedSeconds,
                DetentionUntilUtc = reducedSeconds == 0
                    ? null
                    : DateTimeOffset.UtcNow.AddSeconds(reducedSeconds),
                LawyerAppealUsed = true
            };

            _records[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldRecord, cancellationToken);

            return new CityLawActionResult(
                true, null,
                reducedSeconds == 0
                    ? "The lawyer appeal was accepted. You are released."
                    : "The lawyer appeal was accepted. Your remaining sentence has been reduced.",
                BuildSnapshot(updated));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    private StoredLegalRecord GetOrCreate(Guid accountId)
    {
        if (accountId == Guid.Empty)
        {
            throw new ArgumentException("A valid account ID is required.", nameof(accountId));
        }

        if (_records.TryGetValue(accountId, out var record))
        {
            return record;
        }

        record = CreateRecord(accountId);
        _records.Add(accountId, record);
        return record;
    }

    private static StoredLegalRecord CreateRecord(Guid accountId) =>
        new(accountId, 0, 0, null, null, 0, false);

    private static StoredLegalRecord NormalizeExpiredDetention(StoredLegalRecord record)
    {
        if (record.DetentionUntilUtc is null ||
            record.DetentionUntilUtc.Value > DateTimeOffset.UtcNow)
        {
            return record;
        }

        return record with
        {
            ActiveCitations = Math.Max(0, record.ActiveCitations - 3),
            DetentionUntilUtc = null,
            SentenceSeconds = 0,
            LawyerAppealUsed = false
        };
    }

    private static int GetWantedLevel(int activeCitations) => activeCitations switch
    {
        < 3 => 0,
        < 5 => 1,
        < 7 => 2,
        < 9 => 3,
        _ => 4
    };

    private static int GetSentenceSeconds(int wantedLevel) => wantedLevel switch
    {
        1 => 60,
        2 => 300,
        3 => 600,
        _ => 10800
    };

    private static int GetReducedSentenceSeconds(int currentSeconds) => currentSeconds switch
    {
        >= 10800 => 600,
        >= 600 => 300,
        >= 300 => 60,
        _ => 0
    };

    private static CityLawSnapshot BuildSnapshot(StoredLegalRecord record)
    {
        var remaining = record.DetentionUntilUtc is null
            ? 0
            : Math.Max(0, (int)Math.Ceiling(
                (record.DetentionUntilUtc.Value - DateTimeOffset.UtcNow).TotalSeconds));

        return new CityLawSnapshot(
            record.ActiveCitations,
            record.TotalCitations,
            GetWantedLevel(record.ActiveCitations),
            remaining > 0,
            remaining > 0 ? record.DetentionUntilUtc : null,
            record.SentenceSeconds,
            remaining,
            remaining > 0 && !record.LawyerAppealUsed);
    }

    private async Task SaveWithRollbackAsync(
        Guid accountId,
        bool existed,
        StoredLegalRecord? oldRecord,
        CancellationToken cancellationToken)
    {
        try
        {
            await SaveLockedAsync(cancellationToken);
        }
        catch
        {
            if (existed && oldRecord is not null)
            {
                _records[accountId] = oldRecord;
            }
            else
            {
                _records.Remove(accountId);
            }

            throw;
        }
    }

    private async Task SaveLockedAsync(CancellationToken cancellationToken)
    {
        var temporaryPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var snapshot = _records.Values.OrderBy(record => record.AccountId).ToArray();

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
                await JsonSerializer.SerializeAsync(stream, snapshot, JsonOptions, cancellationToken);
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

    private static CityLawActionResult Failure(
        string code,
        string message,
        CityLawSnapshot snapshot) =>
        new(false, code, message, snapshot);

    private sealed record StoredLegalRecord(
        Guid AccountId,
        int ActiveCitations,
        int TotalCitations,
        DateTimeOffset? LastCitationAtUtc,
        DateTimeOffset? DetentionUntilUtc,
        int SentenceSeconds,
        bool LawyerAppealUsed);
}
