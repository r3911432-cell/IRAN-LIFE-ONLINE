using System.Text.Json;

namespace IranLifeOnline.Server;

public sealed record DrivingTestCheckpoint(
    string ObjectiveId,
    string Description,
    float X,
    float Y,
    float Z,
    float Radius,
    int MinimumSeconds);

public static class DrivingTestCatalog
{
    public const float SchoolX = -60f;
    public const float SchoolY = 0f;
    public const float SchoolZ = 45f;
    public const float SchoolRadius = 18f;

    private static readonly DrivingTestCheckpoint[] Checkpoints =
    [
        new DrivingTestCheckpoint(
            "driving_test_gate",
            "Reach the first marked driving-school checkpoint.",
            -40f, 0f, 45f, 8f, 2),
        new DrivingTestCheckpoint(
            "driving_test_turn",
            "Continue to the second checkpoint.",
            -20f, 0f, 65f, 8f, 3),
        new DrivingTestCheckpoint(
            "driving_test_finish",
            "Complete the course at the final checkpoint.",
            0f, 0f, 85f, 9f, 4)
    ];

    public static IReadOnlyList<DrivingTestCheckpoint> All => Checkpoints;

    public static bool TryGetNext(int index, out DrivingTestCheckpoint checkpoint)
    {
        if (index >= 0 && index < Checkpoints.Length)
        {
            checkpoint = Checkpoints[index];
            return true;
        }

        checkpoint = null!;
        return false;
    }
}

public sealed record DriverLicenseSnapshot(
    bool HasDriverLicense,
    DateTimeOffset? LicenseIssuedAtUtc,
    bool TestInProgress,
    int NextObjectiveIndex,
    int ObjectiveCount,
    string? NextObjectiveId,
    string? NextObjectiveDescription,
    float NextObjectiveX,
    float NextObjectiveY,
    float NextObjectiveZ,
    float NextObjectiveRadius,
    DateTimeOffset? NextObjectiveAvailableAtUtc);

public sealed record DriverLicenseActionResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    DriverLicenseSnapshot Snapshot,
    bool LicenseGranted = false);

/// <summary>
/// Persistent, server-owned driving test and driving-license records.
/// This is a fictional game credential and has no real-world validity.
/// </summary>
public sealed class DriverLicenseStore
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<Guid, StoredLicense> _licenses = new();

    private DriverLicenseStore(string dataDirectory)
    {
        _filePath = Path.Combine(dataDirectory, "player-driver-licenses.json");
    }

    public static async Task<DriverLicenseStore> CreateAsync(
        string dataDirectory,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            throw new ArgumentException("A data directory is required.", nameof(dataDirectory));
        }

        Directory.CreateDirectory(dataDirectory);
        var store = new DriverLicenseStore(dataDirectory);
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

        var stored = await JsonSerializer.DeserializeAsync<List<StoredLicense>>(
            stream, JsonOptions, cancellationToken) ?? [];

        foreach (var license in stored)
        {
            if (license.AccountId == Guid.Empty ||
                license.NextObjectiveIndex < 0 ||
                license.NextObjectiveIndex > DrivingTestCatalog.All.Count ||
                (license.TestInProgress &&
                    (license.LicenseIssuedAtUtc is not null ||
                     license.LastCheckpointAtUtc is null ||
                     license.NextObjectiveIndex >= DrivingTestCatalog.All.Count)) ||
                (license.LicenseIssuedAtUtc is not null &&
                    (license.TestInProgress || license.NextObjectiveIndex != 0)) ||
                !store._licenses.TryAdd(license.AccountId, license))
            {
                throw new InvalidDataException(
                    "The driver-license store contains an invalid player record. Refusing to overwrite it.");
            }
        }

        return store;
    }

    public async Task<DriverLicenseSnapshot> GetSnapshotAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return BuildSnapshot(GetOrCreateLocked(accountId));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> HasDriverLicenseAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return _licenses.TryGetValue(accountId, out var stored) &&
                   stored.LicenseIssuedAtUtc is not null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DriverLicenseActionResult> StartTestAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var existed = _licenses.TryGetValue(accountId, out var old);
            var current = old ?? CreateEmpty(accountId);
            if (current.LicenseIssuedAtUtc is not null)
            {
                return Failure("driver_license_already_issued",
                    "Your game driving license is already active.", current);
            }

            if (current.TestInProgress)
            {
                return Failure("driving_test_already_active",
                    "Finish or cancel your current driving test first.", current);
            }

            var updated = current with
            {
                TestInProgress = true,
                NextObjectiveIndex = 0,
                LastCheckpointAtUtc = DateTimeOffset.UtcNow
            };

            _licenses[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, old, cancellationToken);
            return Success(updated);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DriverLicenseActionResult> CompleteCheckpointAsync(
        Guid accountId,
        string objectiveId,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var existed = _licenses.TryGetValue(accountId, out var old);
            var current = old ?? CreateEmpty(accountId);

            if (!current.TestInProgress ||
                current.LastCheckpointAtUtc is null ||
                !DrivingTestCatalog.TryGetNext(current.NextObjectiveIndex, out var expected))
            {
                return Failure("driving_test_not_active",
                    "Start the driving test at the driving school first.", current);
            }

            if (!string.Equals(expected.ObjectiveId, objectiveId, StringComparison.OrdinalIgnoreCase))
            {
                return Failure("driving_test_wrong_checkpoint",
                    "Reach the next driving-test checkpoint in order.", current);
            }

            if (DateTimeOffset.UtcNow <
                current.LastCheckpointAtUtc.Value.AddSeconds(expected.MinimumSeconds))
            {
                return Failure("driving_test_too_fast",
                    "Keep to the course; this checkpoint is not available yet.", current);
            }

            var nextIndex = current.NextObjectiveIndex + 1;
            var completed = nextIndex >= DrivingTestCatalog.All.Count;
            var updated = current with
            {
                TestInProgress = !completed,
                NextObjectiveIndex = completed ? 0 : nextIndex,
                LastCheckpointAtUtc = completed ? null : DateTimeOffset.UtcNow,
                LicenseIssuedAtUtc = completed ? DateTimeOffset.UtcNow : null
            };

            _licenses[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, old, cancellationToken);
            return new DriverLicenseActionResult(
                true, null, null, BuildSnapshot(updated), completed);
        }
        finally
        {
            _gate.Release();
        }
    }

    private StoredLicense GetOrCreateLocked(Guid accountId)
    {
        if (accountId == Guid.Empty)
        {
            throw new ArgumentException("A valid account is required.", nameof(accountId));
        }

        if (_licenses.TryGetValue(accountId, out var existing))
        {
            return existing;
        }

        var created = CreateEmpty(accountId);
        _licenses.Add(accountId, created);
        return created;
    }

    private static StoredLicense CreateEmpty(Guid accountId)
    {
        return new StoredLicense(accountId, null, false, 0, null);
    }

    private static DriverLicenseSnapshot BuildSnapshot(StoredLicense stored)
    {
        if (!stored.TestInProgress ||
            !DrivingTestCatalog.TryGetNext(stored.NextObjectiveIndex, out var next))
        {
            return new DriverLicenseSnapshot(
                stored.LicenseIssuedAtUtc is not null,
                stored.LicenseIssuedAtUtc,
                stored.TestInProgress,
                stored.NextObjectiveIndex,
                DrivingTestCatalog.All.Count,
                null,
                null,
                0f, 0f, 0f, 0f,
                null);
        }

        var availableAt = stored.LastCheckpointAtUtc?.AddSeconds(next.MinimumSeconds);
        return new DriverLicenseSnapshot(
            false,
            null,
            true,
            stored.NextObjectiveIndex,
            DrivingTestCatalog.All.Count,
            next.ObjectiveId,
            next.Description,
            next.X,
            next.Y,
            next.Z,
            next.Radius,
            availableAt);
    }

    private static DriverLicenseActionResult Failure(
        string code,
        string error,
        StoredLicense stored)
    {
        return new DriverLicenseActionResult(
            false, code, error, BuildSnapshot(stored));
    }

    private static DriverLicenseActionResult Success(StoredLicense stored)
    {
        return new DriverLicenseActionResult(
            true, null, null, BuildSnapshot(stored));
    }

    private async Task SaveWithRollbackAsync(
        Guid accountId,
        bool existed,
        StoredLicense? old,
        CancellationToken cancellationToken)
    {
        try
        {
            await SaveLockedAsync(cancellationToken);
        }
        catch
        {
            if (existed && old is not null)
            {
                _licenses[accountId] = old;
            }
            else
            {
                _licenses.Remove(accountId);
            }

            throw;
        }
    }

    private async Task SaveLockedAsync(CancellationToken cancellationToken)
    {
        var entries = _licenses.Values.OrderBy(item => item.AccountId).ToArray();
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

    private sealed record StoredLicense(
        Guid AccountId,
        DateTimeOffset? LicenseIssuedAtUtc,
        bool TestInProgress,
        int NextObjectiveIndex,
        DateTimeOffset? LastCheckpointAtUtc);
}
