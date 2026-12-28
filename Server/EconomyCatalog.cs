using System;
using System.Collections.Generic;
using System.Linq;

namespace IranLifeOnline.Server;

public sealed record VehicleOffer(
    string VehicleId,
    string DisplayName,
    int Price,
    string PrefabKey,
    string Description);

public sealed record PropertyOffer(
    string PropertyId,
    string DisplayName,
    int Price,
    string PrefabKey,
    string Description,
    float EntranceX,
    float EntranceY,
    float EntranceZ,
    float EntranceRadius,
    float InteriorSpawnX,
    float InteriorSpawnY,
    float InteriorSpawnZ);

public static class EconomyCatalog
{
    private static readonly VehicleOffer[] Vehicles =
    [
        new("compact_sedan", "Compact Sedan", 900, "vehicle_compact_sedan",
            "A practical first car for city streets."),
        new("family_sedan", "Family Sedan", 1_800, "vehicle_family_sedan",
            "A comfortable everyday city car."),
        new("utility_pickup", "Utility Pickup", 2_500, "vehicle_utility_pickup",
            "A useful pickup for delivery work."),
        new("city_taxi", "City Taxi", 3_200, "vehicle_city_taxi",
            "A taxi configured for passenger jobs."),
        new("executive_sedan", "Executive Sedan", 5_500, "vehicle_executive_sedan",
            "A premium sedan for experienced drivers.")
    ];

    private static readonly PropertyOffer[] Properties =
    [
        new("studio_apartment", "Studio Apartment", 4_000, "property_studio_apartment",
            "A small first home in the city.", -45f, 0f, 20f, 8f, 0f, 0f, 0f),
        new("family_house", "Family House", 9_000, "property_family_house",
            "A larger home with room for a family.", -65f, 0f, 20f, 8f, 0f, 0f, 0f),
        new("garden_villa", "Garden Villa", 18_000, "property_garden_villa",
            "A spacious villa with a private garden.", -85f, 0f, 20f, 8f, 0f, 0f, 0f)
    ];

    public static IReadOnlyList<VehicleOffer> AllVehicles => Vehicles;
    public static IReadOnlyList<PropertyOffer> AllProperties => Properties;

    public static bool TryGetVehicle(string? vehicleId, out VehicleOffer offer)
    {
        offer = Vehicles.FirstOrDefault(item =>
            string.Equals(item.VehicleId, vehicleId, StringComparison.OrdinalIgnoreCase))!;
        return offer is not null;
    }

    public static bool TryGetProperty(string? propertyId, out PropertyOffer offer)
    {
        offer = Properties.FirstOrDefault(item =>
            string.Equals(item.PropertyId, propertyId, StringComparison.OrdinalIgnoreCase))!;
        return offer is not null;
    }

    public static bool TryGetPropertyFromInteriorId(
        string? interiorId,
        out PropertyOffer offer)
    {
        offer = null!;
        if (string.IsNullOrWhiteSpace(interiorId) ||
            !interiorId.StartsWith("home_", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var homeKey = interiorId.Substring("home_".Length);
        var accountSeparator = homeKey.IndexOf('_');
        if (accountSeparator > 0 &&
            Guid.TryParseExact(homeKey.Substring(0, accountSeparator), "N", out _))
        {
            homeKey = homeKey.Substring(accountSeparator + 1);
        }

        return TryGetProperty(homeKey, out offer);
    }
}

public sealed record EconomySnapshot(
    int WalletBalance,
    string[] OwnedVehicleIds,
    string? ActiveVehicleId,
    string[] OwnedPropertyIds,
    string? ActivePropertyId);

public sealed record EconomyActionResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    CareerSnapshot Career,
    EconomySnapshot Economy);

public sealed record TransferActionResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    CareerSnapshot SenderCareer,
    EconomySnapshot SenderEconomy,
    CareerSnapshot? RecipientCareer,
    EconomySnapshot? RecipientEconomy,
    int Amount);
