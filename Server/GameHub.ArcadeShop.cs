using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IranLifeOnline.Server;

public sealed partial class GameHub
{
    private readonly object _arcadeShopRateLimitLock = new();
    private readonly System.Collections.Generic.Dictionary<Guid, DateTimeOffset> _lastArcadeShopActionAt = new();

    private async Task HandleArcadeShopAsync(
        PlayerSession session,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadString(root, "action", 16, out var action) ||
            !string.Equals(action, "buy", StringComparison.OrdinalIgnoreCase))
        {
            await SendErrorAsync(session, "invalid_arcade_shop_action",
                "The arcade gear shop supports the buy action.", cancellationToken);
            return;
        }

        var limited = false;
        lock (_arcadeShopRateLimitLock)
        {
            var now = DateTimeOffset.UtcNow;
            if (_lastArcadeShopActionAt.TryGetValue(session.State.PlayerId, out var previous) &&
                now - previous < TimeSpan.FromMilliseconds(650))
            {
                limited = true;
            }
            else
            {
                _lastArcadeShopActionAt[session.State.PlayerId] = now;
            }
        }

        if (limited)
        {
            await SendErrorAsync(session, "arcade_shop_rate_limited",
                "Wait a moment before making another arcade gear purchase.", cancellationToken);
            return;
        }

        if (session.State.WorldId != "main" ||
            session.State.InteriorId != "outdoor" ||
            DistanceSquaredToPoint(
                session.State,
                InventoryCatalog.ArcadeGearShopX,
                InventoryCatalog.ArcadeGearShopY,
                InventoryCatalog.ArcadeGearShopZ) >
            InventoryCatalog.ArcadeGearShopRadius * InventoryCatalog.ArcadeGearShopRadius)
        {
            await SendErrorAsync(session, "arcade_shop_required",
                "Visit the marked fictional arcade gear shop before purchasing collectibles.", cancellationToken);
            return;
        }

        if (!TryReadString(root, "itemId", 40, out var itemId) ||
            !InventoryCatalog.IsArcadeGear(itemId) ||
            !root.TryGetProperty("quantity", out var quantityValue) ||
            !quantityValue.TryGetInt32(out var quantity))
        {
            await SendErrorAsync(session, "invalid_arcade_gear_purchase",
                "Choose one of the listed fictional arcade collectibles and a whole-number quantity.", cancellationToken);
            return;
        }

        var result = await _careers.PurchaseInventoryItemAsync(
            session.State.PlayerId,
            itemId,
            quantity,
            cancellationToken);

        await SendInventoryStateAsync(
            session,
            result.Inventory,
            result.Succeeded
                ? "Fictional arcade collectible purchased and saved to your account."
                : result.Error ?? "The arcade gear purchase was rejected.",
            cancellationToken);

        if (!result.Succeeded)
        {
            await SendErrorAsync(
                session,
                result.ErrorCode ?? "arcade_gear_purchase_failed",
                result.Error ?? "The arcade gear purchase was rejected.",
                cancellationToken);
        }
    }
}
