using System;
using System.Collections.Generic;
using System.Linq;

namespace IranLifeOnline.Server;

public sealed record InventoryItemOffer(
    string ItemId,
    string DisplayName,
    int Price,
    int MaximumStack,
    string Description);

public sealed record ItemStack(
    string ItemId,
    string DisplayName,
    int Quantity);

public sealed record InventorySnapshot(
    int WalletBalance,
    string? StoragePropertyId,
    ItemStack[] InventoryItems,
    ItemStack[] StorageItems,
    int StorageCapacity,
    int StorageUsed,
    int Hydration,
    int Energy,
    int Health,
    int Hunger,
    bool FlashlightEnabled);

public sealed record InventoryActionResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    InventorySnapshot Inventory);

public static class InventoryCatalog
{
    public const float StoreX = 20f;
    public const float StoreY = 0f;
    public const float StoreZ = 20f;
    public const float StoreRadius = 18f;
    public const int MaximumPurchaseQuantity = 20;
    public const int MaximumStorageUnits = 60;

    public const float ArcadeGearShopX = 45f;
    public const float ArcadeGearShopY = 0f;
    public const float ArcadeGearShopZ = 20f;
    public const float ArcadeGearShopRadius = 18f;

    private static readonly InventoryItemOffer[] Definitions =
    [
        new("bottled_water", "Bottled Water", 10, 50,
            "A sealed bottle that restores up to 35 hydration points."),
        new("snack_pack", "Snack Pack", 15, 50,
            "A small snack that restores up to 30 hunger and 30 energy points."),
        new("flashlight", "Flashlight", 45, 10,
            "A reusable portable light that can be switched on and off."),
        new("first_aid_kit", "First Aid Kit", 60, 10,
            "A basic in-game medical supply pack."),
        new("repair_kit", "Vehicle Repair Kit", 90, 10,
            "A compact kit for vehicle maintenance."),
        new("toolbox", "Mechanic Toolbox", 120, 5,
            "A toolbox for future mechanic activities."),
        new("photon_tag_wand", "Photon Tag Wand", 850, 1,
            "A fictional arcade collectible with a glowing tag effect. No real-world counterpart."),
        new("gravity_orb", "Gravity Orb", 1100, 1,
            "A fictional sci-fi game collectible used for visual arcade effects only."),
        new("holo_boomerang", "Holo Boomerang", 650, 1,
            "A fictional holographic arcade prop collectible with no real-world counterpart.")
    ];

    public static IReadOnlyList<InventoryItemOffer> All => Definitions;

    public static bool IsArcadeGear(string? itemId)
    {
        return string.Equals(itemId, "photon_tag_wand", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(itemId, "gravity_orb", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(itemId, "holo_boomerang", StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryGet(string? itemId, out InventoryItemOffer offer)
    {
        offer = Definitions.FirstOrDefault(item =>
            string.Equals(item.ItemId, itemId, StringComparison.OrdinalIgnoreCase))!;
        return offer is not null;
    }
}
