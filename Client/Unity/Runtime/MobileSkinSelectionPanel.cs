using System;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Post-login skin picker. A confirmed selection is persisted by the server
    /// and also cached locally for immediate preview on this device.
    /// </summary>
    public sealed class MobileSkinSelectionPanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField] private Renderer[] localCharacterRenderers;

        private static readonly string[] SkinIds =
        {
            "urban_blue", "urban_red", "forest", "sand", "graphite", "violet"
        };

        private static readonly string[] SkinNames =
        {
            "URBAN BLUE", "URBAN RED", "FOREST", "SAND", "GRAPHITE", "VIOLET"
        };

        private static readonly Color[] SkinColors =
        {
            new Color(0.12f, 0.38f, 0.72f),
            new Color(0.68f, 0.16f, 0.18f),
            new Color(0.18f, 0.42f, 0.25f),
            new Color(0.70f, 0.55f, 0.32f),
            new Color(0.20f, 0.23f, 0.27f),
            new Color(0.40f, 0.24f, 0.62f)
        };

        private RectTransform panel;
        private Text selectionStatus;
        private int selectedIndex;

        public void Configure(IranLifeOnlineClient networkClient, Renderer[] characterRenderers)
        {
            client = networkClient;
            localCharacterRenderers = characterRenderers ?? Array.Empty<Renderer>();
        }

        private void Start()
        {
            if (client == null)
                client = FindObjectOfType<IranLifeOnlineClient>();

            selectedIndex = Mathf.Clamp(
                PlayerPrefs.GetInt("ilo.skin.index", 0), 0, SkinIds.Length - 1);

            BuildPanel();
            ApplySelectedSkin();

            if (client != null)
            {
                client.Connected += ShowPicker;
                client.Disconnected += HidePicker;
                client.ServerMessageReceived += HandleServerMessage;
                if (client.IsConnected) ShowPicker();
            }
            else
            {
                SetStatus("Login first to choose your character skin.");
            }
        }

        private void OnDestroy()
        {
            if (client == null) return;
            client.Connected -= ShowPicker;
            client.Disconnected -= HidePicker;
            client.ServerMessageReceived -= HandleServerMessage;
        }

        private void BuildPanel()
        {
            var canvas = MobileUiFactory.EnsureCanvas();
            panel = MobileUiFactory.CreatePanel(
                canvas.transform, "Skin Selection Panel",
                new Vector2(820f, 790f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero,
                new Color(0.025f, 0.045f, 0.065f, 0.98f));

            MobileUiFactory.CreateText(panel, "Skin Heading",
                "CHOOSE YOUR CHARACTER", 36, TextAnchor.MiddleCenter,
                new Vector2(760f, 70f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -48f), Color.white);

            MobileUiFactory.CreateText(panel, "Skin Subtitle",
                "SELECT A LOOK FOR YOUR PLAYER", 19, TextAnchor.MiddleCenter,
                new Vector2(760f, 42f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -105f),
                new Color(0.65f, 0.75f, 0.82f));

            for (var i = 0; i < SkinIds.Length; i++)
            {
                var index = i;
                var column = i % 2;
                var row = i / 2;
                var x = column == 0 ? -190f : 190f;
                var y = -235f - row * 125f;
                var button = MobileUiFactory.CreateButton(
                    panel, "Skin_" + SkinIds[i], SkinNames[i],
                    new Vector2(340f, 94f), new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f), new Vector2(x, y),
                    () => SelectSkin(index), 23);
                button.GetComponent<Image>().color = SkinColors[i];
            }

            selectionStatus = MobileUiFactory.CreateText(
                panel, "Skin Selection Status", string.Empty, 20,
                TextAnchor.MiddleCenter, new Vector2(740f, 46f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 112f), Color.white);

            MobileUiFactory.CreateButton(
                panel, "Enter World Button", "ENTER WORLD",
                new Vector2(680f, 82f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 22f),
                ConfirmSelection, 27);

            panel.gameObject.SetActive(false);
        }

        private void SelectSkin(int index)
        {
            selectedIndex = Mathf.Clamp(index, 0, SkinIds.Length - 1);
            ApplySelectedSkin();
            SetStatus("Selected: " + SkinNames[selectedIndex]);
        }

        private async void ConfirmSelection()
        {
            if (client == null || !client.IsConnected)
            {
                SetStatus("Connect to the game server before saving your skin.");
                return;
            }

            SetStatus("Saving appearance to your account...");

            try
            {
                await client.SendSkinAsync(SkinIds[selectedIndex]);

                PlayerPrefs.SetInt("ilo.skin.index", selectedIndex);
                PlayerPrefs.SetString("ilo.skin.id", SkinIds[selectedIndex]);
                PlayerPrefs.Save();

                ApplySelectedSkin();
                SetStatus("Appearance saved to your account.");
                panel.gameObject.SetActive(false);
            }
            catch (Exception exception)
            {
                SetStatus("Could not save appearance. Please try again.");
                Debug.LogWarning("Player skin save failed: " + exception.Message, this);
            }
        }

        private void ApplySelectedSkin()
        {
            if (localCharacterRenderers != null)
            {
                foreach (var target in localCharacterRenderers)
                {
                    if (target == null) continue;
                    var material = target.material;
                    if (material != null && material.HasProperty("_Color"))
                        material.color = SkinColors[selectedIndex];
                }
            }

            SetStatus("Selected: " + SkinNames[selectedIndex]);
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null ||
                message.type != "welcome" ||
                message.player == null ||
                string.IsNullOrEmpty(message.player.skinId))
            {
                return;
            }

            for (var i = 0; i < SkinIds.Length; i++)
            {
                if (SkinIds[i] != message.player.skinId)
                {
                    continue;
                }

                selectedIndex = i;
                PlayerPrefs.SetInt("ilo.skin.index", selectedIndex);
                PlayerPrefs.SetString("ilo.skin.id", SkinIds[selectedIndex]);
                PlayerPrefs.Save();
                ApplySelectedSkin();
                SetStatus("Loaded saved appearance: " + SkinNames[selectedIndex]);
                return;
            }
        }

        private void ShowPicker()
        {
            if (panel != null) panel.gameObject.SetActive(true);
        }

        private void HidePicker(string reason)
        {
            if (panel != null) panel.gameObject.SetActive(false);
        }

        private void SetStatus(string value)
        {
            if (selectionStatus != null) selectionStatus.text = value;
        }

        public string SelectedSkinId => SkinIds[selectedIndex];
    }
}