using System.Text.Json;
using IranLifeOnline.Server;

internal static class ModerationReportStoreChecks
{
    public static async Task RunAsync()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "iran-life-online-moderation-tests",
            Guid.NewGuid().ToString("N"));

        try
        {
            var reporterOne = Guid.NewGuid();
            var reporterTwo = Guid.NewGuid();
            var targetOne = Guid.NewGuid();
            var targetTwo = Guid.NewGuid();

            var store = await ModerationReportStore.CreateAsync(directory);
            Require(await store.CheckStorageReadyAsync(),
                "A writable moderation report directory should pass the readiness probe.");

            var first = await store.SubmitAsync(
                reporterOne, targetOne, "harassment", "chat");
            Require(first.Accepted, "A valid nearby chat report should be accepted.");

            var duplicate = await store.SubmitAsync(
                reporterOne, targetTwo, "spam", "voice");
            Require(!duplicate.Accepted &&
                    duplicate.ErrorCode == "report_rate_limited",
                "A reporter must not bypass the cooldown by changing target or source.");

            var invalidCategory = await store.SubmitAsync(
                reporterTwo, targetOne, "free-form accusation", "chat");
            Require(!invalidCategory.Accepted &&
                    invalidCategory.ErrorCode == "invalid_report",
                "Only fixed moderation categories may be stored.");

            var invalidSource = await store.SubmitAsync(
                reporterTwo, targetOne, "spam", "private-message");
            Require(!invalidSource.Accepted &&
                    invalidSource.ErrorCode == "invalid_report",
                "Reports must identify a supported nearby chat or voice source.");

            var selfReport = await store.SubmitAsync(
                reporterTwo, reporterTwo, "other", "chat");
            Require(!selfReport.Accepted &&
                    selfReport.ErrorCode == "invalid_target",
                "A player must not be able to report their own account.");

            var secondReporter = await store.SubmitAsync(
                reporterTwo, targetTwo, "privacy", "voice");
            Require(secondReporter.Accepted,
                "One player's cooldown must not block a different reporter.");

            var reportFile = Path.Combine(directory, "moderation-reports.json");
            var storedJson = await File.ReadAllTextAsync(reportFile);
            using (var document = JsonDocument.Parse(storedJson))
            {
                var reports = document.RootElement;
                Require(reports.GetArrayLength() == 2,
                    "Only accepted reports should be persisted.");

                foreach (var report in reports.EnumerateArray())
                {
                    Require(report.TryGetProperty("category", out _) &&
                            report.TryGetProperty("source", out _) &&
                            report.TryGetProperty("reporterAccountId", out _) &&
                            report.TryGetProperty("targetAccountId", out _),
                        "Stored reports should contain account IDs and fixed metadata.");

                    Require(!report.TryGetProperty("message", out _) &&
                            !report.TryGetProperty("audio", out _) &&
                            !report.TryGetProperty("transcript", out _),
                        "Moderation reports must not store message or audio content.");
                }
            }

            var reloaded = await ModerationReportStore.CreateAsync(directory);
            var persistedCooldown = await reloaded.SubmitAsync(
                reporterOne, Guid.NewGuid(), "spam", "chat");
            Require(!persistedCooldown.Accepted &&
                    persistedCooldown.ErrorCode == "report_rate_limited",
                "A server restart must not immediately reset a reporter's cooldown.");

            var independentReporter = await reloaded.SubmitAsync(
                Guid.NewGuid(), Guid.NewGuid(), "other", "chat");
            Require(independentReporter.Accepted,
                "A new account should be able to submit a valid report.");

            var blockedDirectory = Path.Combine(directory, "blocked");
            Directory.CreateDirectory(blockedDirectory);
            var blockedStore = await ModerationReportStore.CreateAsync(blockedDirectory);
            var blockedReportPath = Path.Combine(blockedDirectory, "moderation-reports.json");
            Directory.CreateDirectory(blockedReportPath);

            var failedReporter = Guid.NewGuid();
            try
            {
                await blockedStore.SubmitAsync(
                    failedReporter, Guid.NewGuid(), "spam", "chat");
                throw new InvalidOperationException(
                    "A report must not be accepted when durable storage fails.");
            }
            catch (IOException)
            {
                // Expected: the report destination is deliberately a directory.
            }

            Directory.Delete(blockedReportPath);
            var retryAfterStorageRecovery = await blockedStore.SubmitAsync(
                failedReporter, Guid.NewGuid(), "spam", "chat");
            Require(retryAfterStorageRecovery.Accepted,
                "A failed disk write must roll back the report and must not consume the reporter cooldown.");

            var unavailableDirectory = Path.Combine(directory, "unavailable");
            var unavailableStore = await ModerationReportStore.CreateAsync(unavailableDirectory);
            Directory.Delete(unavailableDirectory);
            await File.WriteAllTextAsync(unavailableDirectory, "not a directory");
            try
            {
                Require(!await unavailableStore.CheckStorageReadyAsync(),
                    "The readiness probe must fail when its parent path is not a directory.");
            }
            finally
            {
                File.Delete(unavailableDirectory);
            }

            Console.WriteLine("PASS: moderation report write failures roll back without consuming cooldown");
            Console.WriteLine("PASS: moderation report readiness detects unavailable storage");
            Console.WriteLine("PASS: moderation report storage readiness probe");
            Console.WriteLine("PASS: moderation reports validate categories, sources and targets");
            Console.WriteLine("PASS: per-account report cooldown survives reload");
            Console.WriteLine("PASS: accepted reports persist without chat or audio content");
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
