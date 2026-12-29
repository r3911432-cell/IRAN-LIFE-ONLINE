namespace IranLifeOnline.Server;

/// <summary>
/// Pure proximity policy shared by the voice coordinator and automated tests.
/// Players in different worlds or interiors can never hear one another.
/// </summary>
public static class VoiceProximityRules
{
    public const float Radius = 35f;

    public static bool IsWithinRange(PlayerState first, PlayerState second)
    {
        if (first.WorldId != second.WorldId ||
            first.InteriorId != second.InteriorId)
        {
            return false;
        }

        var dx = first.X - second.X;
        var dy = first.Y - second.Y;
        var dz = first.Z - second.Z;
        var radiusSquared = Radius * Radius;
        var distanceSquared = (dx * dx) + (dy * dy) + (dz * dz);

        return float.IsFinite(distanceSquared) && distanceSquared <= radiusSquared;
    }
}
