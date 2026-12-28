using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Runtime city-services panel for the vehicle dealership, estate office,
    /// garage selection and nearby player credit transfers.
    /// </summary>
    public sealed class MobileCityServicesPanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;

        private static readonly string[] VehicleIds =
        {
            "compact_sedan", "family_sedan", "utility_pickup", "city_taxi", "executive_sedan"
        };

        private static readonly string[] VehicleNames =
        {
            "Compact Sedan", "Family Sedan", "Utility Pickup", "City Taxi", "Executive Sedan"
        };

        private static readonly int[] VehiclePrices = { 900, 1800, 2500, 3200, 5500 };

        private static readonly string[] PropertyIds =
        {
            "studio_apartment", "family_house", "garden_villa"
        };

        private static readonly string[] PropertyNames =
        {
            "Studio Apartment", "Family House", "Garden Villa"
        };

        private static readonly int[] PropertyPrices = { 4000, 9000, 18000 };

        private RectTransform panel;
        private Text balanceText;
        private Text statusText;
        private InputField recipientInput;
        private InputField amountInput;
        private Button[] vehicleButtons;
        private Button[] propertyButtons;
        private Button spawnButton;
        private Button storeButton;
        private Button homeAccessButton;
        private OwnedVehicleSpawner vehicleSpawner;
        private MobileVehicleInteraction vehicleInteraction;
        private float nextUiRefreshTime;
        private bool requestInProgress;
        private EconomyStateDto economy;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            if (vehicleSpawner == null)
            {
                vehicleSpawner = FindObjectOfType<OwnedVehicleSpawner>();
            }

            if (vehicleInteraction == null)
            {
                vehicleInteraction = FindObjectOfType<MobileVehicleInteraction>();
            }

            BuildUi();
            if (client != null)
            {
                client.ServerMessageReceived += HandleServerMessage;
                economy = client.CurrentEconomy;
            }

            Refresh();
            SetStatus(client != null && client.IsConnected
                ? "Visit the dealer or estate office to make a purchase."
                : "Log in and connect to load your garage and properties.");
        }

        private void Update()
        {
            if (panel != null && panel.gameObject.activeSelf &&
                Time.unscaledTime >= nextUiRefreshTime)
            {
                nextUiRefreshTime = Time.unscaledTime + 0.25f;
                Refresh();
            }
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
            }
        }

        private void BuildUi()
        {
            var canvas = MobileUiFactory.EnsureCanvas();
            MobileUiFactory.CreateButton(
                canvas.transform,
                "City Services Toggle",
                "CITY",
                new Vector2(150f, 64f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-30f, -108f),
                TogglePanel,
                22);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "City Services Panel",
                new Vector2(760f, 840f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.025f, 0.045f, 0.06f, 0.98f));

            MobileUiFactory.CreateText(
                panel,
                "City Services Heading",
                "CITY SERVICES  /  DEALERSHIP  /  REAL ESTATE",
                27,
                TextAnchor.MiddleCenter,
                new Vector2(700f, 48f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -15f),
                Color.white);

            balanceText = MobileUiFactory.CreateText(
                panel,
                "City Services Balance",
                "WALLET: --- IR CREDITS",
                22,
                TextAnchor.MiddleCenter,
                new Vector2(700f, 36f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -64f),
                new Color(0.66f, 0.94f, 0.77f, 1f));

            MobileUiFactory.CreateText(
                panel,
                "Dealership Section Heading",
                "VEHICLE DEALERSHIP  ·  BUY OR SELECT A CAR",
                19,
                TextAnchor.MiddleLeft,
                new Vector2(690f, 32f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(30f, -106f),
                new Color(0.9f, 0.93f, 0.96f));

            vehicleButtons = new Button[VehicleIds.Length];
            for (var index = 0; index < VehicleIds.Length; index++)
            {
                var captured = index;
                vehicleButtons[index] = MobileUiFactory.CreateButton(
                    panel,
                    "Dealership " + VehicleIds[index],
                    VehicleNames[index] + "  ·  " + VehiclePrices[index].ToString("N0") + " CR",
                    new Vector2(680f, 43f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -145f - (index * 48f)),
                    () => _ = BuyOrSelectVehicleAsync(captured),
                    18);
            }

            MobileUiFactory.CreateText(
                panel,
                "Estate Section Heading",
                "REAL ESTATE  ·  BUY OR SET YOUR HOME",
                19,
                TextAnchor.MiddleLeft,
                new Vector2(690f, 32f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(30f, -395f),
                new Color(0.9f, 0.93f, 0.96f));

            propertyButtons = new Button[PropertyIds.Length];
            for (var index = 0; index < PropertyIds.Length; index++)
            {
                var captured = index;
                propertyButtons[index] = MobileUiFactory.CreateButton(
                    panel,
                    "Estate " + PropertyIds[index],
                    PropertyNames[index] + "  ·  " + PropertyPrices[index].ToString("N0") + " CR",
                    new Vector2(680f, 43f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -434f - (index * 48f)),
                    () => _ = BuyOrSelectPropertyAsync(captured),
                    18);
            }

            MobileUiFactory.CreateText(
                panel,
                "Credit Transfer Heading",
                "PLAYER TRANSFER  ·  STAND WITHIN 12 METRES",
                19,
                TextAnchor.MiddleLeft,
                new Vector2(690f, 32f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(30f, -590f),
                new Color(0.9f, 0.93f, 0.96f));

            recipientInput = MobileUiFactory.CreateInputField(
                panel,
                "Credit Recipient Name",
                "Exact player display name",
                new Vector2(325f, 54f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(28f, 20f),
                InputField.ContentType.Standard,
                48);

            amountInput = MobileUiFactory.CreateInputField(
                panel,
                "Credit Transfer Amount",
                "Amount",
                new Vector2(130f, 54f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(366f, 20f),
                InputField.ContentType.IntegerNumber,
                8);

            MobileUiFactory.CreateButton(
                panel,
                "Send Credit Transfer",
                "SEND",
                new Vector2(190f, 54f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-28f, 20f),
                () => _ = SendTransferAsync(),
                20);

            spawnButton = MobileUiFactory.CreateButton(
                panel,
                "Spawn Active Owned Vehicle",
                "COLLECT ACTIVE CAR",
                new Vector2(330f, 50f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(-175f, 92f),
                () => _ = SpawnVehicleAsync(),
                17);

            storeButton = MobileUiFactory.CreateButton(
                panel,
                "Store Spawned Owned Vehicle",
                "STORE CAR",
                new Vector2(260f, 50f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(190f, 92f),
                () => _ = StoreVehicleAsync(),
                17);

            homeAccessButton = MobileUiFactory.CreateButton(
                panel,
                "Enter Or Exit Active Home",
                "ENTER ACTIVE HOME  ·  STAND AT ITS FRONT DOOR",
                new Vector2(560f, 46f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 210f),
                () => _ = EnterOrExitHomeAsync(),
                17);

            statusText = MobileUiFactory.CreateText(
                panel,
                "City Services Status",
                string.Empty,
                15,
                TextAnchor.MiddleCenter,
                new Vector2(700f, 30f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 153f),
                new Color(0.65f, 0.78f, 0.86f));

            MobileUiFactory.CreateButton(
                panel,
                "City Services Close",
                "X",
                new Vector2(54f, 46f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-12f, -12f),
                TogglePanel,
                20);

            panel.gameObject.SetActive(false);
        }

        private void TogglePanel()
        {
            if (panel != null)
            {
                panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            }
        }

        private async Task BuyOrSelectVehicleAsync(int index)
        {
            if (!CanSend())
            {
                return;
            }

            requestInProgress = true;
            Refresh();
            try
            {
                if (OwnsVehicle(VehicleIds[index]))
                {
                    await client.SelectVehicleAsync(VehicleIds[index]);
                    SetStatus(VehicleNames[index] + " selected as your active garage vehicle.");
                }
                else
                {
                    await client.BuyVehicleAsync(VehicleIds[index]);
                    SetStatus("Purchase request sent. The server checks your balance and dealership location.");
                }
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

        private async Task BuyOrSelectPropertyAsync(int index)
        {
            if (!CanSend())
            {
                return;
            }

            requestInProgress = true;
            Refresh();
            try
            {
                if (OwnsProperty(PropertyIds[index]))
                {
                    await client.SelectPropertyAsync(PropertyIds[index]);
                    SetStatus(PropertyNames[index] + " selected as your active home.");
                }
                else
                {
                    await client.BuyPropertyAsync(PropertyIds[index]);
                    SetStatus("Home purchase request sent. The server checks your balance and estate-office location.");
                }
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

        private async Task SendTransferAsync()
        {
            if (!CanSend())
            {
                return;
            }

            if (!int.TryParse(amountInput != null ? amountInput.text : string.Empty, out var amount) ||
                amount < 1 || amount > 100000)
            {
                SetStatus("Enter a transfer amount from 1 to 100,000.");
                return;
            }

            requestInProgress = true;
            Refresh();
            try
            {
                await client.TransferCreditsAsync(recipientInput.text, amount);
                SetStatus("Transfer requested. Both players must be nearby in the same area.");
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

        private async Task StoreVehicleAsync()
        {
            if (!CanSend())
            {
                return;
            }

            if (vehicleSpawner == null || vehicleSpawner.SpawnedVehicle == null)
            {
                SetStatus("There is no owned car currently spawned in the world.");
                return;
            }

            if (vehicleSpawner.SpawnedVehicle.HasDriver)
            {
                SetStatus("Exit your car before storing it in the garage.");
                return;
            }

            requestInProgress = true;
            Refresh();
            try
            {
                await client.StoreOwnedVehicleAsync();
                SetStatus("Garage storage requested. Return to the dealership first.");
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

        private async Task EnterOrExitHomeAsync()
        {
            if (!CanSend())
            {
                return;
            }

            var isInsideHome = client.CurrentInteriorId != null &&
                client.CurrentInteriorId.StartsWith("home_", StringComparison.OrdinalIgnoreCase);
            if (!isInsideHome && vehicleInteraction != null && vehicleInteraction.IsDriving)
            {
                SetStatus("Exit your vehicle before entering your home.");
                return;
            }

            requestInProgress = true;
            Refresh();
            try
            {
                if (isInsideHome)
                {
                    await client.ExitCurrentPropertyAsync();
                    SetStatus("Home exit requested.");
                }
                else
                {
                    await client.EnterActivePropertyAsync();
                    SetStatus("Home entry requested. Stand at your selected home's front entrance.");
                }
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

        private async Task SpawnVehicleAsync()
        {
            if (!CanSend())
            {
                return;
            }

            if (economy == null || string.IsNullOrEmpty(economy.activeVehicleId))
            {
                SetStatus("Buy a car and select it before collecting it from the garage.");
                return;
            }

            requestInProgress = true;
            Refresh();
            try
            {
                await client.SpawnActiveVehicleAsync();
                SetStatus("Garage request sent. A matching original 3D vehicle prefab must be assigned in OwnedVehicleSpawner.");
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
            if (requestInProgress)
            {
                return false;
            }

            if (client == null || !client.IsConnected)
            {
                SetStatus("Connect to the game server first.");
                return false;
            }

            return true;
        }

        private bool OwnsVehicle(string id)
        {
            return economy != null && economy.ownedVehicleIds != null &&
                Array.IndexOf(economy.ownedVehicleIds, id) >= 0;
        }

        private bool OwnsProperty(string id)
        {
            return economy != null && economy.ownedPropertyIds != null &&
                Array.IndexOf(economy.ownedPropertyIds, id) >= 0;
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            if (message.type == "economyState" && message.economy != null)
            {
                economy = message.economy;
                Refresh();
                if (!string.IsNullOrWhiteSpace(message.notice))
                {
                    SetStatus(message.notice);
                }
            }
            else if (message.type == "creditTransferReceived")
            {
                SetStatus("Received " + message.amount.ToString("N0") + " IR Credits from " +
                    (message.fromDisplayName ?? "another player") + ".");
            }
            else if (message.type == "vehicleSpawned")
            {
                SetStatus("Vehicle added to the shared world. Nearby players can see it.");
            }
            else if (message.type == "vehicleStored")
            {
                SetStatus(message.notice ?? "Vehicle stored in your garage.");
                Refresh();
            }
            else if (message.type == "propertyTransition")
            {
                SetStatus(message.action == "enter"
                    ? "Entered your owned home."
                    : "Returned outside your home.");
                Refresh();
            }
            else if (message.type == "error" &&
                (message.code != null &&
                 (message.code.Contains("vehicle") ||
                  message.code.Contains("property") ||
                  message.code.Contains("transfer") ||
                  message.code.Contains("economy") ||
                  message.code.Contains("funds") ||
                  message.code.Contains("garage") ||
                  message.code.Contains("dealer") ||
                  message.code.Contains("estate"))))
            {
                SetStatus(message.message ?? "The city-service request was not accepted.");
            }
        }

        private void Refresh()
        {
            if (balanceText != null)
            {
                balanceText.text = economy == null
                    ? "WALLET: --- IR CREDITS"
                    : "WALLET: " + economy.walletBalance.ToString("N0") + " IR CREDITS";
            }

            if (vehicleButtons != null)
            {
                for (var index = 0; index < vehicleButtons.Length; index++)
                {
                    var owned = OwnsVehicle(VehicleIds[index]);
                    var selected = economy != null && economy.activeVehicleId == VehicleIds[index];
                    SetButtonLabel(vehicleButtons[index],
                        (owned ? (selected ? "ACTIVE  ·  " : "SELECT  ·  ") : "BUY  ·  ") +
                        VehicleNames[index] + (owned ? string.Empty : "  ·  " + VehiclePrices[index].ToString("N0") + " CR"));
                    vehicleButtons[index].interactable = !requestInProgress && client != null && client.IsConnected;
                }
            }

            if (propertyButtons != null)
            {
                for (var index = 0; index < propertyButtons.Length; index++)
                {
                    var owned = OwnsProperty(PropertyIds[index]);
                    var selected = economy != null && economy.activePropertyId == PropertyIds[index];
                    SetButtonLabel(propertyButtons[index],
                        (owned ? (selected ? "CURRENT HOME  ·  " : "SET HOME  ·  ") : "BUY  ·  ") +
                        PropertyNames[index] + (owned ? string.Empty : "  ·  " + PropertyPrices[index].ToString("N0") + " CR"));
                    propertyButtons[index].interactable = !requestInProgress && client != null && client.IsConnected;
                }
            }

            if (spawnButton != null)
            {
                spawnButton.interactable = !requestInProgress && client != null &&
                    client.IsConnected && economy != null &&
                    !string.IsNullOrEmpty(economy.activeVehicleId);
            }

            if (storeButton != null)
            {
                if (vehicleSpawner == null)
                {
                    vehicleSpawner = FindObjectOfType<OwnedVehicleSpawner>();
                }

                storeButton.interactable = !requestInProgress && client != null &&
                    client.IsConnected && vehicleSpawner != null &&
                    vehicleSpawner.CanStoreVehicle;
            }

            if (homeAccessButton != null)
            {
                var insideHome = client != null && client.CurrentInteriorId != null &&
                    client.CurrentInteriorId.StartsWith("home_", StringComparison.OrdinalIgnoreCase);
                if (vehicleInteraction == null)
                {
                    vehicleInteraction = FindObjectOfType<MobileVehicleInteraction>();
                }
                var driving = vehicleInteraction != null && vehicleInteraction.IsDriving;
                SetButtonLabel(homeAccessButton, insideHome
                    ? "EXIT HOME"
                    : "ENTER ACTIVE HOME  ·  STAND AT ITS FRONT DOOR");
                homeAccessButton.interactable = !requestInProgress && client != null &&
                    client.IsConnected && (insideHome ||
                    (!driving && economy != null && !string.IsNullOrEmpty(economy.activePropertyId)));
            }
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
