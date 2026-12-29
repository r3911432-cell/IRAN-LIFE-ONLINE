using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Runtime bag, general-store and per-home storage interface.
    /// Prices, inventory counts and storage capacity are always decided by the server.
    /// </summary>
    public sealed class MobileInventoryPanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;

        private static readonly string[] ItemIds =
        {
            "bottled_water",
            "snack_pack",
            "flashlight",
            "first_aid_kit",
            "repair_kit",
            "toolbox"
        };

        private static readonly string[] ItemNames =
        {
            "Bottled Water",
            "Snack Pack",
            "Flashlight",
            "First Aid Kit",
            "Vehicle Repair Kit",
            "Mechanic Toolbox"
        };

        private static readonly int[] ItemPrices = { 10, 15, 45, 60, 90, 120 };

        private RectTransform panel;
        private InputField quantityInput;
        private Text walletText;
        private Text needsText;
        private Text bagText;
        private Text storageText;
        private Text statusText;
        private Button refreshButton;
        private Button[] buyButtons;
        private Button[] useButtons;
        private Button[] depositButtons;
        private Button[] withdrawButtons;
        private InventoryStateDto inventory;
        private bool requestInProgress;
        private float nextUiRefreshTime;
        private float nextNeedsSyncTime;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            inventory = client != null ? client.CurrentInventory : null;
            BuildUi();

            if (client != null)
            {
                client.ServerMessageReceived += HandleServerMessage;
                client.Connected += HandleConnected;
            }

            Refresh();
            SetStatus(client != null && client.IsConnected
                ? "Bag ready. Visit the general store to buy supplies."
                : "Log in and connect to load your bag.");
            if (client != null && client.IsConnected)
            {
                nextNeedsSyncTime = Time.unscaledTime + 60f;
                _ = RefreshInventoryAsync();
            }
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
                client.Connected -= HandleConnected;
            }
        }

        private void Update()
        {
            if (panel != null && panel.gameObject.activeSelf &&
                Time.unscaledTime >= nextUiRefreshTime)
            {
                nextUiRefreshTime = Time.unscaledTime + 0.25f;
                Refresh();
            }

            // Refresh once per minute even while the BAG panel is closed so server-side
            // hydration and energy decay stay synchronized with real elapsed play time.
            if (client != null && client.IsConnected &&
                Time.unscaledTime >= nextNeedsSyncTime)
            {
                nextNeedsSyncTime = Time.unscaledTime + 60f;
                _ = RefreshInventoryAsync();
            }
        }

        private void HandleConnected()
        {
            nextNeedsSyncTime = Time.unscaledTime + 60f;
            _ = RefreshInventoryAsync();
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            if (message.type == "inventoryState" && message.inventory != null)
            {
                inventory = message.inventory;
                if (!string.IsNullOrWhiteSpace(message.notice))
                {
                    SetStatus(message.notice);
                }
                Refresh();
            }
            else if (message.type == "propertyTransition")
            {
                _ = RefreshInventoryAsync();
            }
            else if (message.type == "error" && message.code != null &&
                (message.code.Contains("inventory") ||
                 message.code.Contains("item") ||
                 message.code.Contains("storage") ||
                 message.code.Contains("funds") ||
                 message.code.Contains("hydration") ||
                 message.code.Contains("energy")))
            {
                SetStatus(message.message ?? "The inventory action was not accepted.");
                Refresh();
            }
        }

        private void BuildUi()
        {
            var canvas = MobileUiFactory.EnsureCanvas();
            MobileUiFactory.CreateButton(
                canvas.transform,
                "Inventory Toggle",
                "BAG",
                new Vector2(150f, 64f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-30f, -184f),
                TogglePanel,
                22);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Inventory and Home Storage Panel",
                new Vector2(760f, 900f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.025f, 0.045f, 0.06f, 0.985f));

            MobileUiFactory.CreateText(
                panel,
                "Inventory Heading",
                "PLAYER BAG  /  GENERAL STORE  /  HOME STORAGE",
                25,
                TextAnchor.MiddleCenter,
                new Vector2(710f, 46f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -16f),
                Color.white);

            walletText = MobileUiFactory.CreateText(
                panel,
                "Inventory Wallet",
                "WALLET: --- IR CREDITS",
                20,
                TextAnchor.MiddleCenter,
                new Vector2(700f, 34f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -64f),
                new Color(0.66f, 0.94f, 0.77f, 1f));

            needsText = MobileUiFactory.CreateText(
                panel,
                "Player Needs",
                "HYDRATION: --  ·  ENERGY: --  ·  FLASHLIGHT: OFF",
                14,
                TextAnchor.MiddleCenter,
                new Vector2(700f, 22f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -89f),
                new Color(0.78f, 0.86f, 0.94f, 1f));

            quantityInput = MobileUiFactory.CreateInputField(
                panel,
                "Inventory Quantity",
                "Quantity (1-20)",
                new Vector2(190f, 52f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-120f, -112f),
                InputField.ContentType.IntegerNumber,
                2);
            quantityInput.text = "1";

            refreshButton = MobileUiFactory.CreateButton(
                panel,
                "Inventory Refresh",
                "REFRESH BAG / HOME",
                new Vector2(280f, 52f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(190f, -112f),
                () => _ = RefreshInventoryAsync(),
                18);

            MobileUiFactory.CreateText(
                panel,
                "Inventory Items Heading",
                "ITEM CATALOGUE  ·  BUY OUTSIDE AT THE GENERAL STORE",
                17,
                TextAnchor.MiddleLeft,
                new Vector2(700f, 30f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(28f, -164f),
                new Color(0.9f, 0.93f, 0.96f));

            buyButtons = new Button[ItemIds.Length];
            useButtons = new Button[ItemIds.Length];
            depositButtons = new Button[ItemIds.Length];
            withdrawButtons = new Button[ItemIds.Length];

            for (var index = 0; index < ItemIds.Length; index++)
            {
                var captured = index;
                var rowY = -207f - (index * 58f);
                MobileUiFactory.CreateText(
                    panel,
                    "Inventory Item " + ItemIds[index],
                    ItemNames[index] + "  ·  " + ItemPrices[index] + " CR",
                    16,
                    TextAnchor.MiddleLeft,
                    new Vector2(245f, 46f),
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(28f, rowY),
                    Color.white);

                buyButtons[index] = MobileUiFactory.CreateButton(
                    panel,
                    "Buy " + ItemIds[index],
                    "BUY",
                    new Vector2(118f, 44f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(-92f, rowY),
                    () => _ = BuyItemAsync(captured),
                    17);

                useButtons[index] = MobileUiFactory.CreateButton(
                    panel,
                    "Use " + ItemIds[index],
                    ItemIds[index] == "flashlight" ? "TOGGLE" : "USE",
                    new Vector2(92f, 44f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(306f, rowY),
                    () => _ = UseItemAsync(captured),
                    16);

                depositButtons[index] = MobileUiFactory.CreateButton(
                    panel,
                    "Store " + ItemIds[index],
                    "PUT",
                    new Vector2(112f, 44f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(48f, rowY),
                    () => _ = MoveItemAsync(captured, true),
                    17);

                withdrawButtons[index] = MobileUiFactory.CreateButton(
                    panel,
                    "Withdraw " + ItemIds[index],
                    "TAKE",
                    new Vector2(112f, 44f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(176f, rowY),
                    () => _ = MoveItemAsync(captured, false),
                    17);
            }

            MobileUiFactory.CreateText(
                panel,
                "Inventory Bag Section",
                "YOUR BAG",
                17,
                TextAnchor.MiddleLeft,
                new Vector2(700f, 28f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(28f, -570f),
                new Color(0.9f, 0.93f, 0.96f));

            bagText = MobileUiFactory.CreateText(
                panel,
                "Inventory Bag Contents",
                "No items loaded.",
                16,
                TextAnchor.UpperLeft,
                new Vector2(700f, 64f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(28f, -598f),
                Color.white);

            MobileUiFactory.CreateText(
                panel,
                "Home Storage Section",
                "PRIVATE HOME STORAGE",
                17,
                TextAnchor.MiddleLeft,
                new Vector2(700f, 28f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(28f, -670f),
                new Color(0.9f, 0.93f, 0.96f));

            storageText = MobileUiFactory.CreateText(
                panel,
                "Home Storage Contents",
                "Enter one of your owned homes to access its private storage.",
                16,
                TextAnchor.UpperLeft,
                new Vector2(700f, 88f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(28f, -700f),
                Color.white);

            statusText = MobileUiFactory.CreateText(
                panel,
                "Inventory Status",
                string.Empty,
                15,
                TextAnchor.MiddleCenter,
                new Vector2(700f, 32f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 16f),
                new Color(0.85f, 0.9f, 0.95f));

            panel.gameObject.SetActive(false);
        }

        private void TogglePanel()
        {
            if (panel == null)
            {
                return;
            }

            var opening = !panel.gameObject.activeSelf;
            panel.gameObject.SetActive(opening);
            if (opening)
            {
                _ = RefreshInventoryAsync();
            }
        }

        private async Task RefreshInventoryAsync()
        {
            if (client == null || !client.IsConnected || requestInProgress)
            {
                return;
            }

            try
            {
                await client.SendInventoryActionAsync("sync");
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
        }

        private async Task BuyItemAsync(int index)
        {
            if (!CanSend())
            {
                return;
            }

            if (!TryReadQuantity(out var quantity) || quantity > 20)
            {
                SetStatus("Choose a quantity between 1 and 20.");
                return;
            }

            await SendInventoryActionAsync("buy", index, quantity);
        }

        private async Task UseItemAsync(int index)
        {
            if (!CanSend())
            {
                return;
            }

            if (!IsUsableItemId(ItemIds[index]))
            {
                SetStatus("This item does not have an active use effect yet.");
                return;
            }

            await SendInventoryActionAsync("use", index, 1);
        }

        private static bool IsUsableItemId(string itemId)
        {
            return itemId == "bottled_water" ||
                   itemId == "snack_pack" ||
                   itemId == "first_aid_kit" ||
                   itemId == "flashlight";
        }

        private async Task MoveItemAsync(int index, bool deposit)
        {
            if (!CanSend())
            {
                return;
            }

            if (!TryReadQuantity(out var quantity))
            {
                SetStatus("Enter a whole-number quantity greater than zero.");
                return;
            }

            await SendInventoryActionAsync(deposit ? "deposit" : "withdraw", index, quantity);
        }

        private async Task SendInventoryActionAsync(string action, int index, int quantity)
        {
            requestInProgress = true;
            Refresh();
            try
            {
                await client.SendInventoryActionAsync(action, ItemIds[index], quantity);
                SetStatus(action == "buy"
                    ? "Purchase request sent to the general store."
                    : action == "use"
                        ? "Item-use request sent."
                        : action == "deposit"
                            ? "Storage deposit request sent."
                            : "Storage withdrawal request sent.");
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
                Refresh();
            }
        }

        private bool CanSend()
        {
            if (client == null || !client.IsConnected)
            {
                SetStatus("Log in and connect before using your inventory.");
                return false;
            }

            if (requestInProgress)
            {
                return false;
            }

            return true;
        }

        private bool TryReadQuantity(out int quantity)
        {
            return int.TryParse(quantityInput != null ? quantityInput.text : "1", out quantity) &&
                quantity > 0;
        }

        private void Refresh()
        {
            if (inventory == null && client != null)
            {
                inventory = client.CurrentInventory;
            }

            if (walletText != null)
            {
                walletText.text = inventory == null
                    ? "WALLET: --- IR CREDITS"
                    : "WALLET: " + inventory.walletBalance.ToString("N0") + " IR CREDITS";
            }

            if (needsText != null)
            {
                needsText.text = inventory == null
                    ? "HEALTH: --  ·  HUNGER: --  ·  THIRST: --  ·  ENERGY: --  ·  FLASHLIGHT: OFF"
                    : "HEALTH: " + inventory.health + "%  ·  HUNGER: " + inventory.hunger +
                      "%  ·  THIRST: " + inventory.hydration + "%  ·  ENERGY: " +
                      inventory.energy + "%  ·  FLASHLIGHT: " +
                      (inventory.flashlightEnabled ? "ON" : "OFF");
            }

            if (bagText != null)
            {
                bagText.text = BuildItemList(inventory != null ? inventory.inventoryItems : null);
            }

            if (storageText != null)
            {
                if (inventory == null || string.IsNullOrWhiteSpace(inventory.storagePropertyId))
                {
                    storageText.text = "Enter one of your owned homes to access its private storage.";
                }
                else
                {
                    storageText.text =
                        "HOME: " + inventory.storagePropertyId +
                        "  ·  CAPACITY: " + inventory.storageUsed +
                        " / " + inventory.storageCapacity +
                        "\n" + BuildItemList(inventory.storageItems);
                }
            }

            var hasHomeStorage = inventory != null &&
                !string.IsNullOrWhiteSpace(inventory.storagePropertyId);

            for (var index = 0; index < ItemIds.Length; index++)
            {
                if (buyButtons != null && buyButtons[index] != null)
                {
                    SetButtonLabel(buyButtons[index], "BUY " + ItemPrices[index] + " CR");
                    buyButtons[index].interactable = !requestInProgress &&
                        client != null && client.IsConnected;
                }

                if (useButtons != null && useButtons[index] != null)
                {
                    SetButtonLabel(useButtons[index], ItemIds[index] == "flashlight" ? "TOGGLE" : "USE");
                    useButtons[index].interactable = !requestInProgress &&
                        client != null && client.IsConnected &&
                        IsUsableItemId(ItemIds[index]) &&
                        GetQuantity(inventory != null ? inventory.inventoryItems : null, ItemIds[index]) > 0;
                }

                if (depositButtons != null && depositButtons[index] != null)
                {
                    depositButtons[index].interactable = !requestInProgress &&
                        client != null && client.IsConnected && hasHomeStorage &&
                        GetQuantity(inventory != null ? inventory.inventoryItems : null, ItemIds[index]) > 0;
                }

                if (withdrawButtons != null && withdrawButtons[index] != null)
                {
                    withdrawButtons[index].interactable = !requestInProgress &&
                        client != null && client.IsConnected && hasHomeStorage &&
                        GetQuantity(inventory != null ? inventory.storageItems : null, ItemIds[index]) > 0;
                }
            }

            if (refreshButton != null)
            {
                refreshButton.interactable = !requestInProgress && client != null && client.IsConnected;
            }
        }

        private static string BuildItemList(InventoryItemDto[] items)
        {
            if (items == null || items.Length == 0)
            {
                return "No items.";
            }

            var lines = new string[items.Length];
            for (var index = 0; index < items.Length; index++)
            {
                var item = items[index];
                lines[index] = (item.displayName ?? item.itemId ?? "Item") +
                    "  × " + item.quantity;
            }

            return string.Join("   ·   ", lines);
        }

        private static int GetQuantity(InventoryItemDto[] items, string itemId)
        {
            if (items == null)
            {
                return 0;
            }

            foreach (var item in items)
            {
                if (item != null && string.Equals(item.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    return item.quantity;
                }
            }

            return 0;
        }

        private static void SetButtonLabel(Button button, string value)
        {
            if (button == null)
            {
                return;
            }

            var label = button.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.text = value;
            }
        }

        private void SetStatus(string value)
        {
            if (statusText != null)
            {
                statusText.text = value;
            }
        }
    }
}
