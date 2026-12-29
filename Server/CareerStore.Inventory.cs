using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed partial class CareerStore
{
    public async Task<InventorySnapshot> GetInventorySnapshotAsync(
        Guid accountId,
        string? propertyId = null,
        CancellationToken cancellationToken = default)
    {
        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);
            var updated = ApplyNeedsDecay(career, DateTimeOffset.UtcNow, out var needsChanged);

            if (!existed || needsChanged)
            {
                _careers[accountId] = updated;
                await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            }

            return BuildInventorySnapshot(updated, propertyId);
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<InventoryActionResult> UseInventoryItemAsync(
        Guid accountId,
        string? itemId,
        string? propertyId = null,
        CancellationToken cancellationToken = default)
    {
        if (!InventoryCatalog.TryGet(itemId, out var offer))
        {
            var current = await GetInventorySnapshotAsync(accountId, propertyId, cancellationToken);
            return InventoryFailure("unknown_item", "That item is not available in your bag.", current);
        }

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);
            var now = DateTimeOffset.UtcNow;
            career = ApplyNeedsDecay(career, now, out _);
            var inventory = CloneItemCounts(career.InventoryItems);
            var quantity = inventory.GetValueOrDefault(offer.ItemId);

            if (quantity < 1)
            {
                return InventoryFailure(
                    "inventory_item_missing",
                    "You do not have this item in your bag.",
                    BuildInventorySnapshot(career, propertyId));
            }

            var updated = career;

            switch (offer.ItemId)
            {
                case "bottled_water":
                    if (career.Hydration >= 100)
                    {
                        return InventoryFailure(
                            "hydration_already_full",
                            "Your hydration is already full.",
                            BuildInventorySnapshot(career, propertyId));
                    }

                    ConsumeOne(inventory, offer.ItemId);
                    var nextHydration = Math.Min(100, career.Hydration + 35);
                    updated = career with
                    {
                        Hydration = nextHydration,
                        CriticalNeedsIntervalRemainder = nextHydration > 0 && career.Hunger > 0
                            ? 0
                            : career.CriticalNeedsIntervalRemainder,
                        InventoryItems = inventory,
                        LastNeedsUpdatedAtUtc = now
                    };
                    break;

                case "snack_pack":
                    if (career.Hunger >= 100 && career.Energy >= 100)
                    {
                        return InventoryFailure(
                            "hunger_and_energy_already_full",
                            "Your hunger and energy are already full.",
                            BuildInventorySnapshot(career, propertyId));
                    }

                    ConsumeOne(inventory, offer.ItemId);
                    var nextHunger = Math.Min(100, career.Hunger + 30);
                    updated = career with
                    {
                        Hunger = nextHunger,
                        Energy = Math.Min(100, career.Energy + 30),
                        CriticalNeedsIntervalRemainder = nextHunger > 0 && career.Hydration > 0
                            ? 0
                            : career.CriticalNeedsIntervalRemainder,
                        InventoryItems = inventory,
                        LastNeedsUpdatedAtUtc = now
                    };
                    break;

                case "first_aid_kit":
                    if (career.Health >= 100)
                    {
                        return InventoryFailure(
                            "health_already_full",
                            "Your health is already full.",
                            BuildInventorySnapshot(career, propertyId));
                    }

                    ConsumeOne(inventory, offer.ItemId);
                    updated = career with
                    {
                        Health = Math.Min(100, career.Health + 35),
                        InventoryItems = inventory,
                        LastNeedsUpdatedAtUtc = now
                    };
                    break;

                case "flashlight":
                    updated = career with
                    {
                        FlashlightEnabled = !career.FlashlightEnabled,
                        LastNeedsUpdatedAtUtc = now
                    };
                    break;

                default:
                    return InventoryFailure(
                        "item_not_usable",
                        "This item has no active use effect yet.",
                        BuildInventorySnapshot(career, propertyId));
            }

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            return InventorySuccess(BuildInventorySnapshot(updated, propertyId));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    private static StoredCareer ApplyNeedsDecay(
        StoredCareer career,
        DateTimeOffset now,
        out bool changed)
    {
        var elapsedIntervals = (int)Math.Clamp(
            Math.Floor((now - career.LastNeedsUpdatedAtUtc).TotalMinutes / 5d),
            0d,
            10_000d);

        changed = elapsedIntervals > 0;
        if (!changed)
        {
            return career;
        }

        var intervalsUntilCritical = Math.Min(career.Hydration, career.Hunger);
        var criticalIntervals = Math.Max(0, elapsedIntervals - intervalsUntilCritical);
        var damageAccumulator = criticalIntervals > 0
            ? Math.Clamp(career.CriticalNeedsIntervalRemainder, 0, 2) + criticalIntervals
            : 0;
        var healthLoss = damageAccumulator / 3;

        return career with
        {
            Hydration = Math.Max(0, career.Hydration - elapsedIntervals),
            Energy = Math.Max(0, career.Energy - elapsedIntervals),
            Hunger = Math.Max(0, career.Hunger - elapsedIntervals),
            Health = Math.Max(0, career.Health - healthLoss),
            CriticalNeedsIntervalRemainder = criticalIntervals > 0
                ? damageAccumulator % 3
                : 0,
            LastNeedsUpdatedAtUtc = career.LastNeedsUpdatedAtUtc.AddMinutes(elapsedIntervals * 5d)
        };
    }

    private static void ConsumeOne(Dictionary<string, int> inventory, string itemId)
    {
        var remaining = inventory.GetValueOrDefault(itemId) - 1;
        if (remaining <= 0)
        {
            inventory.Remove(itemId);
        }
        else
        {
            inventory[itemId] = remaining;
        }
    }

    public async Task<InventoryActionResult> PurchaseInventoryItemAsync(
        Guid accountId,
        string? itemId,
        int quantity,
        CancellationToken cancellationToken = default)
    {
        if (!InventoryCatalog.TryGet(itemId, out var offer))
        {
            var current = await GetInventorySnapshotAsync(accountId, null, cancellationToken);
            return InventoryFailure("unknown_item", "That item is not available in the store.", current);
        }

        if (quantity < 1 || quantity > InventoryCatalog.MaximumPurchaseQuantity)
        {
            var current = await GetInventorySnapshotAsync(accountId, null, cancellationToken);
            return InventoryFailure("item_quantity_invalid", "Choose a quantity between 1 and 20.", current);
        }

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);
            var inventory = CloneItemCounts(career.InventoryItems);
            var currentCount = inventory.GetValueOrDefault(offer.ItemId);

            if (currentCount + quantity > offer.MaximumStack)
            {
                return InventoryFailure(
                    "inventory_stack_full",
                    "There is not enough room in this inventory stack.",
                    BuildInventorySnapshot(career, null));
            }

            var price = (long)offer.Price * quantity;
            if (price > career.WalletBalance)
            {
                return InventoryFailure(
                    "insufficient_funds",
                    "You do not have enough IR Credits for this purchase.",
                    BuildInventorySnapshot(career, null));
            }

            inventory[offer.ItemId] = currentCount + quantity;
            var updated = career with
            {
                WalletBalance = career.WalletBalance - (int)price,
                InventoryItems = inventory
            };

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            return InventorySuccess(BuildInventorySnapshot(updated, null));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public async Task<InventoryActionResult> MoveInventoryItemToHomeStorageAsync(
        Guid accountId,
        string? propertyId,
        string? itemId,
        int quantity,
        bool deposit,
        CancellationToken cancellationToken = default)
    {
        if (!EconomyCatalog.TryGetProperty(propertyId, out var property) ||
            !InventoryCatalog.TryGet(itemId, out var offer))
        {
            var current = await GetInventorySnapshotAsync(accountId, propertyId, cancellationToken);
            return InventoryFailure("storage_target_invalid", "Choose one of your listed homes and a valid item.", current);
        }

        if (quantity < 1 || quantity > offer.MaximumStack)
        {
            var current = await GetInventorySnapshotAsync(accountId, propertyId, cancellationToken);
            return InventoryFailure("item_quantity_invalid", "Choose a valid item quantity.", current);
        }

        await _fileGate.WaitAsync(cancellationToken);
        try
        {
            var existed = _careers.TryGetValue(accountId, out var oldCareer);
            var career = oldCareer ?? CreateStarterCareer(accountId);
            var ownedHomes = career.OwnedPropertyIds ?? Array.Empty<string>();
            if (!ownedHomes.Contains(property.PropertyId, StringComparer.OrdinalIgnoreCase))
            {
                return InventoryFailure(
                    "property_not_owned",
                    "You can only use storage in a home that you own.",
                    BuildInventorySnapshot(career, null));
            }

            var inventory = CloneItemCounts(career.InventoryItems);
            var allStorage = CloneHomeStorage(career.HomeStorageItems);
            var homeStorage = allStorage.TryGetValue(property.PropertyId, out var existingStorage)
                ? existingStorage
                : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            var inventoryCount = inventory.GetValueOrDefault(offer.ItemId);
            var storageCount = homeStorage.GetValueOrDefault(offer.ItemId);

            if (deposit)
            {
                if (inventoryCount < quantity)
                {
                    return InventoryFailure(
                        "inventory_item_missing",
                        "You do not have that many items in your bag.",
                        BuildInventorySnapshot(career, property.PropertyId));
                }

                var used = homeStorage.Values.Sum();
                if (used + quantity > InventoryCatalog.MaximumStorageUnits)
                {
                    return InventoryFailure(
                        "home_storage_full",
                        "Your home storage is full. Withdraw something first.",
                        BuildInventorySnapshot(career, property.PropertyId));
                }

                inventory[offer.ItemId] = inventoryCount - quantity;
                if (inventory[offer.ItemId] == 0)
                {
                    inventory.Remove(offer.ItemId);
                }

                homeStorage[offer.ItemId] = storageCount + quantity;
            }
            else
            {
                if (storageCount < quantity)
                {
                    return InventoryFailure(
                        "stored_item_missing",
                        "Your home does not contain that many of this item.",
                        BuildInventorySnapshot(career, property.PropertyId));
                }

                if (inventoryCount + quantity > offer.MaximumStack)
                {
                    return InventoryFailure(
                        "inventory_stack_full",
                        "There is not enough room in your bag for that stack.",
                        BuildInventorySnapshot(career, property.PropertyId));
                }

                homeStorage[offer.ItemId] = storageCount - quantity;
                if (homeStorage[offer.ItemId] == 0)
                {
                    homeStorage.Remove(offer.ItemId);
                }

                inventory[offer.ItemId] = inventoryCount + quantity;
            }

            if (homeStorage.Count > 0)
            {
                allStorage[property.PropertyId] = homeStorage;
            }
            else
            {
                allStorage.Remove(property.PropertyId);
            }

            var updated = career with
            {
                InventoryItems = inventory,
                HomeStorageItems = allStorage
            };

            _careers[accountId] = updated;
            await SaveWithRollbackAsync(accountId, existed, oldCareer, cancellationToken);
            return InventorySuccess(BuildInventorySnapshot(updated, property.PropertyId));
        }
        finally
        {
            _fileGate.Release();
        }
    }

    private static InventorySnapshot BuildInventorySnapshot(
        StoredCareer career,
        string? propertyId)
    {
        var inventoryItems = BuildItemStacks(career.InventoryItems);
        var storagePropertyId = !string.IsNullOrWhiteSpace(propertyId) &&
            (career.OwnedPropertyIds ?? Array.Empty<string>())
                .Contains(propertyId, StringComparer.OrdinalIgnoreCase)
                ? propertyId
                : null;

        var storageItems = storagePropertyId is not null &&
            career.HomeStorageItems is not null &&
            career.HomeStorageItems.TryGetValue(storagePropertyId, out var stored)
                ? BuildItemStacks(stored)
                : Array.Empty<ItemStack>();

        return new InventorySnapshot(
            career.WalletBalance,
            storagePropertyId,
            inventoryItems,
            storageItems,
            InventoryCatalog.MaximumStorageUnits,
            storageItems.Sum(item => item.Quantity),
            career.Hydration,
            career.Energy,
            career.Health,
            career.Hunger,
            career.FlashlightEnabled);
    }

    private static ItemStack[] BuildItemStacks(Dictionary<string, int>? counts)
    {
        if (counts is null || counts.Count == 0)
        {
            return Array.Empty<ItemStack>();
        }

        return counts
            .Where(pair => pair.Value > 0 && InventoryCatalog.TryGet(pair.Key, out _))
            .Select(pair =>
            {
                InventoryCatalog.TryGet(pair.Key, out var offer);
                return new ItemStack(offer.ItemId, offer.DisplayName, pair.Value);
            })
            .OrderBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static Dictionary<string, int> CloneItemCounts(Dictionary<string, int>? source)
    {
        return source is null
            ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, int>(source, StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, Dictionary<string, int>> CloneHomeStorage(
        Dictionary<string, Dictionary<string, int>>? source)
    {
        var result = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        if (source is null)
        {
            return result;
        }

        foreach (var pair in source)
        {
            result[pair.Key] = CloneItemCounts(pair.Value);
        }

        return result;
    }

    private static InventoryActionResult InventorySuccess(InventorySnapshot snapshot)
    {
        return new InventoryActionResult(true, null, null, snapshot);
    }

    private static InventoryActionResult InventoryFailure(
        string code,
        string message,
        InventorySnapshot snapshot)
    {
        return new InventoryActionResult(false, code, message, snapshot);
    }
}
