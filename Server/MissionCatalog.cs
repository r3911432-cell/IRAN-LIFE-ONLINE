namespace IranLifeOnline.Server;

public sealed record MissionObjectiveDefinition(
    string ObjectiveId,
    string Description,
    float X,
    float Y,
    float Z,
    float Radius,
    int Reward,
    int MinimumSecondsBeforeCompletion);

public sealed record MissionDefinition(
    string MissionId,
    string Title,
    string Description,
    float BoardX,
    float BoardY,
    float BoardZ,
    float BoardRadius,
    MissionObjectiveDefinition[] Objectives);

public sealed record MissionSnapshot(
    int WalletBalance,
    string? ActiveMissionId,
    string? ActiveMissionTitle,
    string? ActiveMissionDescription,
    int NextObjectiveIndex,
    int ObjectiveCount,
    string? NextObjectiveId,
    string? NextObjectiveDescription,
    float NextObjectiveX,
    float NextObjectiveY,
    float NextObjectiveZ,
    float NextObjectiveRadius,
    DateTimeOffset? NextObjectiveAvailableAtUtc,
    string[] CompletedMissionIds,
    string? LastCompletedMissionId);

public sealed record MissionActionResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    MissionSnapshot Mission,
    int RewardPaid = 0,
    bool MissionCompleted = false);

public static class MissionCatalog
{
    private static readonly MissionDefinition[] Definitions =
    [
        new MissionDefinition(
            "city_intro",
            "First Day in the City",
            "Explore the central square, visit the garage and finish at the district market.",
            0f, 0f, 0f, 16f,
            [
                new MissionObjectiveDefinition(
                    "reach_square",
                    "Reach the central square.",
                    0f, 0f, 0f, 8f, 40, 2),
                new MissionObjectiveDefinition(
                    "visit_garage",
                    "Visit the vehicle garage.",
                    5f, 0f, 7f, 8f, 60, 4),
                new MissionObjectiveDefinition(
                    "reach_market",
                    "Continue to the district market.",
                    20f, 0f, 20f, 10f, 90, 6)
            ])
    ];

    public static IReadOnlyList<MissionDefinition> All => Definitions;

    public static bool TryGet(string? missionId, out MissionDefinition definition)
    {
        definition = Definitions.FirstOrDefault(mission =>
            string.Equals(mission.MissionId, missionId, StringComparison.OrdinalIgnoreCase))!;
        return definition is not null;
    }
}
