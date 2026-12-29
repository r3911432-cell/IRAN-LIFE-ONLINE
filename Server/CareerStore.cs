using System.Text.Json;

namespace IranLifeOnline.Server;

public sealed record JobObjective(
    string ObjectiveId,
    string Description,
    float X,
    float Y,
    float Z,
    float Radius,
    int Reward);

public sealed record JobDefinition(
    string JobId,
    string Title,
    string Description,
    float DepotX,
    float DepotY,
    float DepotZ,
    float DepotRadius,
    int MinimumSecondsPerLeg,
    JobObjective[] Objectives);

public static class JobCatalog
{
    private static readonly JobDefinition[] Definitions =
    [
        new JobDefinition(
            "courier",
            "Courier Driver",
            "Pick up parcels at the depot and deliver them around the district.",
            5f, 0f, 7f, 16f, 6,
            [
                new JobObjective("courier_north", "Deliver the first parcel at the north avenue.", 0f, 0f, 35f, 9f, 60),
                new JobObjective("courier_east", "Deliver the second parcel at the east crossing.", 35f, 0f, 0f, 9f, 75),
                new JobObjective("courier_south", "Finish the route at the south avenue.", 0f, 0f, -35f, 9f, 95)
            ]),
        new JobDefinition(
            "taxi",
            "Taxi Driver",
            "Pick up fares and drive passengers safely between district stops.",
            -5f, 0f, -7f, 16f, 7,
            [
                new JobObjective("taxi_market", "Reach the market pickup point.", -35f, 0f, 0f, 9f, 70),
                new JobObjective("taxi_station", "Drive the passenger to the station.", 0f, 0f, 35f, 9f, 85),
                new JobObjective("taxi_square", "Complete the final drop-off at the central square.", 0f, 0f, 0f, 10f, 105)
            ]),
        new JobDefinition(
            "bus_driver",
            "City Bus Driver",
            "Follow the city-bus route and serve three public stops.",
            35f, 0f, 35f, 16f, 7,
            [
                new JobObjective("bus_stop_one", "Serve the first bus stop.", 60f, 0f, 35f, 9f, 75),
                new JobObjective("bus_stop_two", "Serve the second bus stop.", 75f, 0f, 5f, 9f, 90),
                new JobObjective("bus_stop_three", "Finish at the southern terminal.", 45f, 0f, -20f, 9f, 110)
            ]),
        new JobDefinition(
            "mechanic",
            "Roadside Mechanic",
            "Visit three service calls and confirm each roadside repair.",
            -35f, 0f, 35f, 16f, 7,
            [
                new JobObjective("mechanic_call_one", "Reach the first service call.", -60f, 0f, 35f, 9f, 75),
                new JobObjective("mechanic_call_two", "Reach the second service call.", -75f, 0f, 5f, 9f, 90),
                new JobObjective("mechanic_call_three", "Return to the workshop.", -45f, 0f, -20f, 9f, 110)
            ]),
        new JobDefinition(
            "tour_guide",
            "Historic City Guide",
            "Visit three Isfahan heritage-viewing points in order.",
            0f, 0f, 70f, 16f, 7,
            [
                new JobObjective("guide_point_one", "Welcome visitors at the garden entrance.", 0f, 0f, 90f, 9f, 70),
                new JobObjective("guide_point_two", "Reach the northern heritage viewpoint.", 20f, 0f, 105f, 9f, 85),
                new JobObjective("guide_point_three", "Complete the guided walk at the western viewpoint.", -20f, 0f, 105f, 9f, 100)
            ]),
        new JobDefinition(
            "city_cleaner",
            "City Cleaner",
            "Inspect and service three public-space cleanup points.",
            0f, 0f, -70f, 16f, 6,
            [
                new JobObjective("cleaner_point_one", "Service the eastern cleanup point.", 25f, 0f, -85f, 9f, 65),
                new JobObjective("cleaner_point_two", "Service the western cleanup point.", -25f, 0f, -85f, 9f, 80),
                new JobObjective("cleaner_point_three", "Finish at the southern collection area.", 0f, 0f, -105f, 9f, 95)
            ]),
        new JobDefinition(
            "postal_worker",
            "Postal Worker",
            "Sort and deliver three registered letters around the district.",
            70f, 0f, 0f, 16f, 6,
            [
                new JobObjective("postal_drop_one", "Deliver the first letter.", 90f, 0f, 0f, 9f, 65),
                new JobObjective("postal_drop_two", "Deliver the second letter.", 100f, 0f, -25f, 9f, 80),
                new JobObjective("postal_drop_three", "Finish at the southern post box.", 80f, 0f, -45f, 9f, 95)
            ]),
        new JobDefinition(
            "farm_worker",
            "Farm Worker",
            "Collect produce from three fields outside the central district.",
            -70f, 0f, 0f, 16f, 7,
            [
                new JobObjective("farm_field_one", "Collect the first produce crate.", -90f, 0f, 0f, 9f, 75),
                new JobObjective("farm_field_two", "Collect the second produce crate.", -100f, 0f, 25f, 9f, 90),
                new JobObjective("farm_field_three", "Return the final crate to the farm depot.", -80f, 0f, 45f, 9f, 105)
            ]),
        new JobDefinition(
            "warehouse_worker",
            "Warehouse Worker",
            "Move three inventory orders between loading bays.",
            70f, 0f, 70f, 16f, 6,
            [
                new JobObjective("warehouse_bay_one", "Confirm loading bay one.", 90f, 0f, 70f, 9f, 65),
                new JobObjective("warehouse_bay_two", "Confirm loading bay two.", 100f, 0f, 90f, 9f, 80),
                new JobObjective("warehouse_bay_three", "Return to the dispatch office.", 70f, 0f, 100f, 9f, 95)
            ]),
        new JobDefinition(
            "airport_ground_crew",
            "Airport Ground Crew",
            "Complete three ground-service checks at the Isfahan airport apron.",
            0f, 0f, -100f, 16f, 8,
            [
                new JobObjective("airport_ground_one", "Inspect the first ground-service marker.", 25f, 0f, -115f, 9f, 80),
                new JobObjective("airport_ground_two", "Inspect the second apron marker.", -25f, 0f, -115f, 9f, 95),
                new JobObjective("airport_ground_three", "Return to the ground-crew office.", 0f, 0f, -90f, 9f, 115)
            ])
    ];

    public static IReadOnlyList<JobDefinition> All => Definitions;

    public static bool TryGet(string? jobId, out JobDefinition definition)
    {
        definition = Definitions.FirstOrDefault(job =>
            string.Equals(job.JobId, jobId, StringComparison.OrdinalIgnoreCase))!;
        return definition is not null;
    }
}

public sealed record CareerSnapshot(
    int WalletBalance,
    string? ActiveJobId,
    string? ActiveJobTitle,
    int NextObjectiveIndex,
    int ObjectiveCount,
    string? NextObjectiveId,
    string? NextObjectiveDescription,
    float NextObjectiveX,
    float NextObjectiveY,
    float NextObjectiveZ,
    float NextObjectiveRadius,
    DateTimeOffset? NextObjectiveAvailableAtUtc,
    int CompletedJobs);

public sealed record CareerActionResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    CareerSnapshot Career,
    int RewardPaid = 0,
    bool JobCompleted = false);

public sealed partial class CareerStore
{
    private const int StarterBalance = 250;
    private const int MaximumBalance = 2_000_000_000;

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _filePath;
    private readonly SemaphoreSlim _fileGate = new(1, 1);
    private readonly Dictionary<Guid, StoredCareer> _careers = new();

    private CareerStore(string dataDirectory)
    {
        _filePath = Path.Combine(dataDirectory, "player-careers.json");
    }

    public static async Task<CareerStore> CreateAsync(
        string dataDirectory,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            throw new ArgumentException("A data directory is required.", nameof(dataDirectory));
        }

        Directory.CreateDirectory(dataDirectory);
        var store = new CareerStore(dataDirectory);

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

        var stored = await JsonSerializer.DeserializeAsync<List<StoredCareer>>(
            stream, JsonOptions, cancellationToken) ?? [];

        foreach (var career in stored)
        {
            if (career.AccountId == Guid.Empty ||
                career.WalletBalance is < 0 or > MaximumBalance ||
                career.CompletedJobs < 0 ||
                career.Hydration is < 0 or > 100 ||
                career.Energy is < 0 or > 100 ||
                career.Health is < 0 or > 100 ||
                career.Hunger is < 0 or > 100 ||
                career.CriticalNeedsIntervalRemainder is < 0 or > 2)
            {
                throw new InvalidDataException(
                    "The career store contains an invalid player record. Refusing to overwrite it.");
            }

            if (career.ActiveJobId is not null)
            {
                if (!JobCatalog.TryGet(career.ActiveJobId, out var job) ||
                    career.NextObjectiveIndex < 0 ||
                    career.NextObjectiveIndex >= job.Objectives.Length ||
                    career.LastProgressAtUtc is null)
                {
                    throw new InvalidDataException(
                        "The career store contains an invalid active job. Refusing to overwrite it.");
                }
            }

            if (career.ActiveMissionId is not null &&
                (!MissionCatalog.TryGet(career.ActiveMissionId, out var mission) ||
                 career.NextMissionObjectiveIndex < 0 ||
                 career.NextMissionObjectiveIndex >= mission.Objectives.Length ||
                 career.LastMissionProgressAtUtc is null))
            {
                throw new InvalidDataException(
                    "The career store contains an invalid active mission. Refusing to overwrite it.");
            }

            var completedMissions = career.CompletedMissionIds ?? Array.Empty<string>();
            if (completedMissions.Any(missionId => !MissionCatalog.TryGet(missionId, out _)) ||
                completedMissions.Distinct(StringComparer.OrdinalIgnoreCase).Count() != completedMissions.Length)
            {
                throw new InvalidDataException(
                    "The career store contains invalid completed mission IDs. Refusing to overwrite it.");
            }

            if (!store._careers.TryAdd(career.AccountId, career))
            {
                throw new InvalidDataException(
                    "The career store contains duplicate player IDs. Refusing to overwrite it.");
            }
        }

        return store;
    }

    public async Task<CareerSnapshot> GetSnapshotAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var created = !_careers.ContainsKey(accountId);
            var career = GetOrCreateLocked(accountId);
            if (created)
            {
                try
                {
                    await SaveLockedAsync(cancellationToken);
                }
                catch
                {
                    _careers.Remove(accountId);
                    throw;
                }
            }

            return BuildSnapshot(career);
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<CareerActionResult> StartJobAsync(
        Guid accountId,
        string jobId,
        CancellationToken cancellationToken = default)
    {
        if (!JobCatalog.TryGet(jobId, out var definition))
        {
            var current = await GetSnapshotAsync(accountId, cancellationToken);
            return Failure("unknown_job", "That job is not available.", current);
        }

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);

            if (career.ActiveJobId is not null)
            {
                return Failure(
                    "job_already_active",
                    "Finish or cancel your current job before starting another.",
                    BuildSnapshot(career));
            }

            var updated = career with
            {
                ActiveJobId = definition.JobId,
                NextObjectiveIndex = 0,
                LastProgressAtUtc = DateTimeOffset.UtcNow
            };

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);

            return Success(BuildSnapshot(updated));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<CareerActionResult> CompleteObjectiveAsync(
        Guid accountId,
        string objectiveId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);

            if (career.ActiveJobId is null ||
                !JobCatalog.TryGet(career.ActiveJobId, out var job))
            {
                return Failure(
                    "no_active_job",
                    "Start a job before completing a delivery point.",
                    BuildSnapshot(career));
            }

            if (career.NextObjectiveIndex >= job.Objectives.Length)
            {
                return Failure(
                    "job_state_invalid",
                    "The active job needs to be restarted.",
                    BuildSnapshot(career));
            }

            var expected = job.Objectives[career.NextObjectiveIndex];
            if (!string.Equals(
                    expected.ObjectiveId,
                    objectiveId,
                    StringComparison.OrdinalIgnoreCase))
            {
                return Failure(
                    "wrong_job_objective",
                    "Reach the current job checkpoint first.",
                    BuildSnapshot(career));
            }

            var isFinalObjective = career.NextObjectiveIndex == job.Objectives.Length - 1;
            var updated = career with
            {
                WalletBalance = (int)Math.Min(
                    MaximumBalance,
                    (long)career.WalletBalance + expected.Reward),
                ActiveJobId = isFinalObjective ? null : career.ActiveJobId,
                NextObjectiveIndex = isFinalObjective ? 0 : career.NextObjectiveIndex + 1,
                CompletedJobs = isFinalObjective ? career.CompletedJobs + 1 : career.CompletedJobs,
                LastProgressAtUtc = DateTimeOffset.UtcNow
            };

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);

            return new CareerActionResult(
                true,
                null,
                null,
                BuildSnapshot(updated),
                expected.Reward,
                isFinalObjective);
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<CareerActionResult> CancelJobAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);

            if (career.ActiveJobId is null)
            {
                return Failure(
                    "no_active_job",
                    "There is no active job to cancel.",
                    BuildSnapshot(career));
            }

            var updated = career with
            {
                ActiveJobId = null,
                NextObjectiveIndex = 0,
                LastProgressAtUtc = null
            };

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            return Success(BuildSnapshot(updated));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<bool> CheckStorageReadyAsync(
        CancellationToken cancellationToken = default)
    {
        var probePath = Path.Combine(
            Path.GetDirectoryName(_filePath)!,
            $".career-ready-{Guid.NewGuid():N}.tmp");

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
                await stream.WriteAsync(new byte[] { 0x43 }, cancellationToken);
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

    private async Task SaveWithRollbackAsync(
        Guid accountId,
        bool existed,
        StoredCareer? oldCareer,
        CancellationToken cancellationToken)
    {
        try
        {
            await SaveLockedAsync(cancellationToken);
        }
        catch
        {
            if (existed && oldCareer is not null)
            {
                _careers[accountId] = oldCareer;
            }
            else
            {
                _careers.Remove(accountId);
            }

            throw;
        }
    }

    private StoredCareer GetOrCreateLocked(Guid accountId)
    {
        if (accountId == Guid.Empty)
        {
            throw new ArgumentException("A valid account ID is required.", nameof(accountId));
        }

        if (_careers.TryGetValue(accountId, out var career))
        {
            return career;
        }

        career = CreateStarterCareer(accountId);
        _careers.Add(accountId, career);
        return career;
    }

    private static StoredCareer CreateStarterCareer(Guid accountId)
    {
        return new StoredCareer(
            accountId,
            StarterBalance,
            null,
            0,
            0,
            null);
    }

    private static CareerSnapshot BuildSnapshot(StoredCareer career)
    {
        JobDefinition? job = null;
        JobObjective? objective = null;

        if (career.ActiveJobId is not null &&
            JobCatalog.TryGet(career.ActiveJobId, out var definition))
        {
            job = definition;
            if (career.NextObjectiveIndex >= 0 &&
                career.NextObjectiveIndex < job.Objectives.Length)
            {
                objective = job.Objectives[career.NextObjectiveIndex];
            }
        }

        DateTimeOffset? availableAt =
            objective is null || career.LastProgressAtUtc is null || job is null
                ? null
                : career.LastProgressAtUtc.Value.AddSeconds(job.MinimumSecondsPerLeg);

        return new CareerSnapshot(
            career.WalletBalance,
            career.ActiveJobId,
            job?.Title,
            career.NextObjectiveIndex,
            job?.Objectives.Length ?? 0,
            objective?.ObjectiveId,
            objective?.Description,
            objective?.X ?? 0f,
            objective?.Y ?? 0f,
            objective?.Z ?? 0f,
            objective?.Radius ?? 0f,
            availableAt,
            career.CompletedJobs);
    }

    private async Task SaveLockedAsync(CancellationToken cancellationToken)
    {
        var temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        var snapshot = _careers.Values
            .OrderBy(career => career.AccountId)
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
                    JsonOptions,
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

    private static CareerActionResult Success(CareerSnapshot snapshot)
    {
        return new CareerActionResult(true, null, null, snapshot);
    }

    private static CareerActionResult Failure(
        string code,
        string message,
        CareerSnapshot snapshot)
    {
        return new CareerActionResult(false, code, message, snapshot);
    }

    private sealed record StoredCareer(
        Guid AccountId,
        int WalletBalance,
        string? ActiveJobId,
        int NextObjectiveIndex,
        int CompletedJobs,
        DateTimeOffset? LastProgressAtUtc)
    {
        public string[] OwnedVehicleIds { get; init; } = Array.Empty<string>();
        public string? ActiveVehicleId { get; init; }
        public string[] OwnedPropertyIds { get; init; } = Array.Empty<string>();
        public string? ActivePropertyId { get; init; }
        public Dictionary<string, int> InventoryItems { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Dictionary<string, int>> HomeStorageItems { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        public int Hydration { get; init; } = 80;
        public int Energy { get; init; } = 80;
        public int Health { get; init; } = 100;
        public int Hunger { get; init; } = 80;
        public int CriticalNeedsIntervalRemainder { get; init; }
        public bool FlashlightEnabled { get; init; }
        public DateTimeOffset LastNeedsUpdatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
        public string? ActiveMissionId { get; init; }
        public int NextMissionObjectiveIndex { get; init; }
        public DateTimeOffset? LastMissionProgressAtUtc { get; init; }
        public string[] CompletedMissionIds { get; init; } = Array.Empty<string>();
        public string? LastCompletedMissionId { get; init; }
    }
}