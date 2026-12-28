using System.Text.Json;

namespace IranLifeOnline.Server;

/// <summary>
/// Stores minimal moderation reports for private prototype review.
/// Reports contain account IDs and fixed categories only; no message or audio content is recorded.
/// </summary>
public sealed class ModerationReportStore
{
    private const int MaxStoredReports = 2_000;
    private static readonly TimeSpan ReporterCooldown = TimeSpan.FromSeconds(15);
    private static readonly HashSet<string> AllowedCategories = new(StringComparer.Ordinal)
    {
        "harassment",
        "privacy",
        "spam",
        "other"
    };

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<ModerationReport> _reports = new();
    private readonly Dictionary<Guid, DateTimeOffset> _lastReportByAccount = new();

    private ModerationReportStore(string dataDirectory)
    {
        _filePath = Path.Combine(dataDirectory, "moderation-reports.json");
    }

    public static async Task<ModerationReportStore> CreateAsync(
        string dataDirectory,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(dataDirectory);
        var store = new ModerationReportStore(dataDirectory);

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

        var stored = await JsonSerializer.DeserializeAsync<List<ModerationReport>>(
            stream,
            JsonOptions,
            cancellationToken) ?? new List<ModerationReport>();

        store._reports.AddRange(stored
            .Where(report =>
                report.ReportId != Guid.Empty &&
                report.ReporterAccountId != Guid.Empty &&
                report.TargetAccountId != Guid.Empty &&
                report.ReporterAccountId != report.TargetAccountId &&
                AllowedCategories.Contains(report.Category) &&
                (report.Source == "voice" || report.Source == "chat"))
            .TakeLast(MaxStoredReports));

        foreach (var latestByReporter in store._reports
                     .GroupBy(report => report.ReporterAccountId)
                     .Select(group => group.MaxBy(report => report.CreatedAtUtc)))
        {
            if (latestByReporter is not null)
            {
                store._lastReportByAccount[latestByReporter.ReporterAccountId] =
                    latestByReporter.CreatedAtUtc;
            }
        }

        return store;
    }


    public async Task<bool> CheckStorageReadyAsync(
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        var directory = Path.GetDirectoryName(_filePath)!;
        var probePath = Path.Combine(directory, $".moderation-ready-{Guid.NewGuid():N}.tmp");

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
                await stream.WriteAsync(new byte[] { 0x4D }, cancellationToken);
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
                // A failed cleanup is monitored separately from the readiness result.
            }
            catch (UnauthorizedAccessException)
            {
                // Preserve the original readiness result during cleanup.
            }

            _gate.Release();
        }
    }

    public async Task<ModerationReportResult> SubmitAsync(
        Guid reporterAccountId,
        Guid targetAccountId,
        string? category,
        string? source,
        CancellationToken cancellationToken = default)
    {
        if (reporterAccountId == Guid.Empty ||
            targetAccountId == Guid.Empty ||
            reporterAccountId == targetAccountId)
        {
            return new ModerationReportResult(false, "invalid_target");
        }

        var cleanCategory = (category ?? string.Empty).Trim().ToLowerInvariant();
        var cleanSource = (source ?? string.Empty).Trim().ToLowerInvariant();
        if (!AllowedCategories.Contains(cleanCategory) ||
            (cleanSource != "voice" && cleanSource != "chat"))
        {
            return new ModerationReportResult(false, "invalid_report");
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTimeOffset.UtcNow;
            if (_lastReportByAccount.TryGetValue(reporterAccountId, out var previous) &&
                now - previous < ReporterCooldown)
            {
                return new ModerationReportResult(false, "report_rate_limited");
            }

            var report = new ModerationReport(
                Guid.NewGuid(),
                reporterAccountId,
                targetAccountId,
                cleanCategory,
                cleanSource,
                now);

            _reports.Add(report);
            if (_reports.Count > MaxStoredReports)
            {
                _reports.RemoveRange(0, _reports.Count - MaxStoredReports);
            }

            try
            {
                await SaveLockedAsync(cancellationToken);
            }
            catch
            {
                _reports.RemoveAll(item => item.ReportId == report.ReportId);
                throw;
            }

            _lastReportByAccount[reporterAccountId] = now;
            return new ModerationReportResult(true, null);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveLockedAsync(CancellationToken cancellationToken)
    {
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
                    stream,
                    _reports,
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
}

public sealed record ModerationReport(
    Guid ReportId,
    Guid ReporterAccountId,
    Guid TargetAccountId,
    string Category,
    string Source,
    DateTimeOffset CreatedAtUtc);

public sealed record ModerationReportResult(bool Accepted, string? ErrorCode);

public sealed record ModerationReportRequest(
    string? TargetPlayerId,
    string? Category,
    string? Source);
