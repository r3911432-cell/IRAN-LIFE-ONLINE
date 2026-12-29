using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Always-visible, low-cost mobile vitals HUD.
    /// Values are read only from server-authoritative inventory snapshots.
    /// </summary>
    public sealed class MobileNeedsHud : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;

        private Canvas canvas;
        private RectTransform panel;
        private Text healthValue;
        private Text hungerValue;
        private Text thirstValue;
        private Image healthFill;
        private Image hungerFill;
        private Image thirstFill;
        private Rect lastSafeArea;
        private int lastScreenWidth;
        private int lastScreenHeight;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            BuildUi();

            if (client != null)
            {
                client.ServerMessageReceived += HandleServerMessage;
                client.Connected += HandleConnected;
                ApplyVitals(client.CurrentInventory);
            }
            else
            {
                ApplyVitals(null);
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
            // Safe-area checks are cheap and only reposition the HUD when the
            // device resolution/orientation or display cutout area changes.
            ApplySafeArea();
        }

        private void HandleConnected()
        {
            // MobileInventoryPanel requests the authoritative inventory snapshot
            // after login. This HUD intentionally avoids a duplicate network poll.
            ApplyVitals(client != null ? client.CurrentInventory : null);
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message != null &&
                message.type == "inventoryState" &&
                message.inventory != null)
            {
                ApplyVitals(message.inventory);
            }
        }

        private void BuildUi()
        {
            canvas = MobileUiFactory.EnsureCanvas();
            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Always Visible Player Vitals HUD",
                new Vector2(420f, 160f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -24f),
                new Color(0.035f, 0.055f, 0.075f, 0.82f));
            var panelImage = panel.GetComponent<Image>();
            if (panelImage != null)
            {
                panelImage.raycastTarget = false;
            }

            MobileUiFactory.CreateText(
                panel,
                "Vitals HUD Heading",
                "PLAYER STATUS",
                20,
                TextAnchor.MiddleLeft,
                new Vector2(370f, 28f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(16f, -10f),
                Color.white);

            AddMeter("HEALTH", -43f, new Color(0.82f, 0.22f, 0.25f), out healthFill, out healthValue);
            AddMeter("HUNGER", -82f, new Color(0.91f, 0.60f, 0.20f), out hungerFill, out hungerValue);
            AddMeter("THIRST", -121f, new Color(0.20f, 0.62f, 0.88f), out thirstFill, out thirstValue);

            ApplySafeArea(force: true);
        }

        private void AddMeter(
            string label,
            float topOffset,
            Color fillColor,
            out Image fill,
            out Text value)
        {
            AddMeterRow(label, topOffset, fillColor, out fill, out value);
        }

        private void AddMeterRow(
            string label,
            float topOffset,
            Color fillColor,
            out Image fill,
            out Text value)
        {
            MobileUiFactory.CreateText(
                panel,
                label + " Label",
                label,
                15,
                TextAnchor.MiddleLeft,
                new Vector2(92f, 24f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(16f, topOffset),
                new Color(0.91f, 0.94f, 0.97f, 1f));

            value = MobileUiFactory.CreateText(
                panel,
                label + " Value",
                "--",
                15,
                TextAnchor.MiddleRight,
                new Vector2(52f, 24f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-14f, topOffset),
                Color.white);

            var background = MobileUiFactory.CreatePanel(
                panel,
                label + " Meter Background",
                new Vector2(238f, 12f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(112f, topOffset - 6f),
                new Color(0.18f, 0.22f, 0.27f, 1f));
            var backgroundImage = background.GetComponent<Image>();
            if (backgroundImage != null)
            {
                backgroundImage.raycastTarget = false;
            }

            var fillObject = new GameObject(
                label + " Meter Fill",
                typeof(RectTransform),
                typeof(Image));
            fillObject.transform.SetParent(background, false);

            var fillRect = fillObject.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;

            fill = fillObject.GetComponent<Image>();
            fill.color = fillColor;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 0f;
            fill.raycastTarget = false;
        }

        private void ApplyVitals(InventoryStateDto snapshot)
        {
            SetMeter(healthFill, healthValue, snapshot != null ? snapshot.health : -1);
            SetMeter(hungerFill, hungerValue, snapshot != null ? snapshot.hunger : -1);
            SetMeter(thirstFill, thirstValue, snapshot != null ? snapshot.hydration : -1);
        }

        private static void SetMeter(Image fill, Text value, int amount)
        {
            if (fill == null || value == null)
            {
                return;
            }

            if (amount < 0)
            {
                fill.fillAmount = 0f;
                value.text = "--";
                return;
            }

            var clamped = Mathf.Clamp(amount, 0, 100);
            fill.fillAmount = clamped / 100f;
            value.text = clamped + "%";
        }

        private void ApplySafeArea(bool force = false)
        {
            if (canvas == null || panel == null)
            {
                return;
            }

            var safeArea = Screen.safeArea;
            if (!force &&
                safeArea == lastSafeArea &&
                Screen.width == lastScreenWidth &&
                Screen.height == lastScreenHeight)
            {
                return;
            }

            lastSafeArea = safeArea;
            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;

            var scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            var leftInset = safeArea.xMin / scale;
            var topInset = (Screen.height - safeArea.yMax) / scale;
            panel.anchoredPosition = new Vector2(leftInset + 18f, -topInset - 18f);
        }
    }
}
