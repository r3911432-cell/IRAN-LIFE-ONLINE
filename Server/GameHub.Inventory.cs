using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed partial class GameHub
{
    private readonly object _inventoryRateLimitLock = new();
    private readonly System.Collections.Generic.Dictionary<Guid, DateTimeOffset> _lastInventoryActionAt = new();

    private async Task HandleInventoryAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "action", 24, out var action))
        {
            await SendErrorAsync(session, "invalid_inventory_action",
                "An inventory action is required.", cancellationToken);
            return;
        }

        var normalizedAction = action.ToLowerInvariant();
        if (normalizedAction is not ("sync" or "buy" or "use" or "deposit" or "withdraw"))
        {
            await SendErrorAsync(session, "invalid_inventory_action",
                "Supported inventory actions are sync, buy, use, deposit and withdraw.", cancellationToken);
            return;
        }

        var rateLimited = false;
        lock (_inventoryRateLimitLock)
        {
            var now = DateTimeOffset.UtcNow;
            var minimumDelay = normalizedAction == "sync"
                ? TimeSpan.FromMilliseconds(250)
                : TimeSpan.FromMilliseconds(650);

            if (_lastInventoryActionAt.TryGetValue(session.State.PlayerId, out var previous) &&
                now - previous < minimumDelay)
            {
                rateLimited = true;
            }
            else
            {
                _lastInventoryActionAt[session.State.PlayerId] = now;
            }
        }

        if (rateLimited)
        {
            await SendErrorAsync(session, "inventory_rate_limited",
                "Please wait before using the inventory again.", cancellationToken);
            return;
        }

        InventoryActionResult? result = null;
        string? selectedPropertyId = null;
        string notice;

        if (normalizedAction == "sync")
        {
            if (session.State.InteriorId != "outdoor" &&
                EconomyCatalog.TryGetPropertyFromInteriorId(session.State.InteriorId, out var activeHome) &&
                IsAuthorizedPropertyInterior(session.State.PlayerId, session.State.InteriorId))
            {
                selectedPropertyId = activeHome.PropertyId;
            }

            var snapshot = await _careers.GetInventorySnapshotAsync(
                session.State.PlayerId,
                selectedPropertyId,
                cancellationToken);

            await SendInventoryStateAsync(
                session,
                snapshot,
                selectedPropertyId is null
                    ? "Bag inventory refreshed. Visit your home to access private storage."
                    : "Bag and home storage refreshed.",
                cancellationToken);
            return;
        }

        if (normalizedAction == "buy")
        {
            if (session.State.WorldId != "main" ||
                session.State.InteriorId != "outdoor" ||
                DistanceSquaredToPoint(
                    session.State,
                    InventoryCatalog.StoreX,
                    InventoryCatalog.StoreY,
                    InventoryCatalog.StoreZ) >
                InventoryCatalog.StoreRadius * InventoryCatalog.StoreRadius)
            {
                await SendErrorAsync(session, "item_store_required",
                    "Visit the general store at the marked district location before buying items.",
                    cancellationToken);
                return;
            }

            if (!TryReadString(root, "itemId", 40, out var itemId) ||
                !root.TryGetProperty("quantity", out var quantityValue) ||
                !quantityValue.TryGetInt32(out var quantity))
            {
                await SendErrorAsync(session, "invalid_item_purchase",
                    "Choose an item and a whole-number quantity.", cancellationToken);
                return;
            }

            result = await _careers.PurchaseInventoryItemAsync(
                session.State.PlayerId,
                itemId,
                quantity,
                cancellationToken);
            notice = result.Succeeded
                ? "Purchase added to your bag."
                : result.Error ?? "The item purchase was rejected.";
        }
        else if (normalizedAction == "use")
        {
            if (!TryReadString(root, "itemId", 40, out var itemId))
            {
                await SendErrorAsync(session, "invalid_item_use",
                    "Choose an item from your bag to use.", cancellationToken);
                return;
            }

            if (session.State.InteriorId != "outdoor" &&
                EconomyCatalog.TryGetPropertyFromInteriorId(session.State.InteriorId, out var activeHome) &&
                IsAuthorizedPropertyInterior(session.State.PlayerId, session.State.InteriorId))
            {
                selectedPropertyId = activeHome.PropertyId;
            }

            result = await _careers.UseInventoryItemAsync(
                session.State.PlayerId,
                itemId,
                selectedPropertyId,
                cancellationToken);
            notice = result.Succeeded
                ? itemId.ToLowerInvariant() switch
                {
                    "bottled_water" => "Water used. Hydration restored.",
                    "snack_pack" => "Snack used. Energy restored.",
                    "flashlight" => result.Inventory.FlashlightEnabled
                        ? "Flashlight switched on."
                        : "Flashlight switched off.",
                    _ => "Item use completed."
                }
                : result.Error ?? "The item could not be used.";
        }
        else
        {
            if (session.State.WorldId != "main" ||
                session.State.InteriorId == "outdoor" ||
                !EconomyCatalog.TryGetPropertyFromInteriorId(session.State.InteriorId, out var property) ||
                !IsAuthorizedPropertyInterior(session.State.PlayerId, session.State.InteriorId))
            {
                await SendErrorAsync(session, "home_storage_required",
                    "Enter one of your owned homes to use its private storage.", cancellationToken);
                return;
            }

            if (!TryReadString(root, "itemId", 40, out var itemId) ||
                !root.TryGetProperty("quantity", out var quantityValue) ||
                !quantityValue.TryGetInt32(out var quantity))
            {
                await SendErrorAsync(session, "invalid_storage_action",
                    "Choose an item and a whole-number quantity.", cancellationToken);
                return;
            }

            selectedPropertyId = property.PropertyId;
            result = await _careers.MoveInventoryItemToHomeStorageAsync(
                session.State.PlayerId,
                property.PropertyId,
                itemId,
                quantity,
                deposit: normalizedAction == "deposit",
                cancellationToken: cancellationToken);
            notice = result.Succeeded
                ? normalizedAction == "deposit"
                    ? "Items placed in your private home storage."
                    : "Items moved from home storage into your bag."
                : result.Error ?? "The home-storage action was rejected.";
        }

        if (result is null)
        {
            await SendErrorAsync(session, "inventory_action_failed",
                "The inventory action could not be completed.", cancellationToken);
            return;
        }

        await SendInventoryStateAsync(
            session,
            result.Inventory,
            notice,
            cancellationToken);

        if (!result.Succeeded)
        {
            await SendErrorAsync(
                session,
                result.ErrorCode ?? "inventory_action_rejected",
                result.Error ?? "The inventory action was rejected.",
                cancellationToken);
        }
    }

    private static Task SendInventoryStateAsync(
        PlayerSession session,
        InventorySnapshot inventory,
        string? notice,
        CancellationToken cancellationToken)
    {
        return SendAsync(session, new
        {
            type = "inventoryState",
            inventory,
            notice
        }, cancellationToken);
    }
}
