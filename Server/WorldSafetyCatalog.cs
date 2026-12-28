namespace IranLifeOnline.Server;

/// <summary>
/// Server-owned safe arrival plaza for the Isfahan game world.
/// The coordinates and radius are gameplay metres, not real-world GIS data.
/// </summary>
public static class WorldSafetyCatalog
{
    public const string MainWorldId = "main";
    public const string OutdoorAreaId = "outdoor";
    public const string SpawnZoneId = "isfahan_spawn_plaza";
    public const float SpawnX = 0f;
    public const float SpawnY = 0f;
    public const float SpawnZ = 0f;
    public const float SpawnHeading = 0f;
    public const float SafeZoneRadius = 45f;

    public static bool IsInsideSpawnSafeZone(
        string worldId,
        string interiorId,
        float x,
        float y,
        float z)
    {
        if (!string.Equals(worldId, MainWorldId, StringComparison.Ordinal) ||
            !string.Equals(interiorId, OutdoorAreaId, StringComparison.Ordinal))
        {
            return false;
        }

        var dx = x - SpawnX;
        var dy = y - SpawnY;
        var dz = z - SpawnZ;
        return (dx * dx) + (dy * dy) + (dz * dz) <=
               SafeZoneRadius * SafeZoneRadius;
    }
}
