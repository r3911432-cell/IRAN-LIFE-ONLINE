using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Builds a compact touch emote menu and plays the local animation after sending.
    /// Remote players receive the same event through NetworkPlayerRoster.
    /// </summary>
    public sealed class MobileEmotePanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField] private RemotePlayerView localPlayerView;

        private RectTransform menu;
        private Text statusLabel;
        private bool sendInProgress;

        private static readonly string[] Emotes =
        {
            "sit", "stand", "wave", "greet",
            "clap", "cheer", "dance", "point"
        };

        public void Configure(IranLifeOnlineClient networkClient, RemotePlayerView localView)
        {
            client = networkClient;
            localPlayerView = localView;
        }

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            BuildMenu();
        }

        private void BuildMenu()
        {
            var canvas = MobileUiFactory.EnsureCanvas();

            var toggle = MobileUiFactory.CreateButton(
                canvas.transform,
                "Emote Menu Toggle",
                "EMOTES",
                new Vector2(190f, 76f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-42f, 42f),
                ToggleMenu,
                25);

            menu = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Emote Menu",
                new Vector2(360f, 390f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-42f, 132f),
                new Color(0.035f, 0.055f, 0.075f, 0.9f));

            menu.gameObject.SetActive(false);

            MobileUiFactory.CreateText(
                menu,
                "Emote Menu Heading",
                "PLAYER EMOTES",
                27,
                TextAnchor.MiddleCenter,
                new Vector2(320f, 52f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -28f),
                Color.white);

            for (var i = 0; i < Emotes.Length; i++)
            {
                var index = i;
                var column = i % 2;
                var row = i / 2;
                var offset = new Vector2(
                    column == 0 ? -86f : 86f,
                    -105f - (row * 78f));

                MobileUiFactory.CreateButton(
                    menu,
                    "Emote " + Emotes[i],
                    Emotes[i].ToUpperInvariant(),
                    new Vector2(150f, 62f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    offset,
                    () => _ = SendEmoteAsync(Emotes[index]),
                    23);
            }

            statusLabel = MobileUiFactory.CreateText(
                canvas.transform,
                "Emote Status",
                string.Empty,
                20,
                TextAnchor.MiddleRight,
                new Vector2(420f, 44f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-42f, 215f),
                Color.white);
        }

        private void ToggleMenu()
        {
            if (menu != null)
            {
                menu.gameObject.SetActive(!menu.gameObject.activeSelf);
            }
        }

        private async Task SendEmoteAsync(string emoteId)
        {
            if (sendInProgress)
            {
                return;
            }

            if (client == null || !client.IsConnected)
            {
                SetStatus("Connect to the server first.");
                return;
            }

            sendInProgress = true;
            try
            {
                await client.SendEmoteAsync(emoteId);

                if (localPlayerView != null)
                {
                    localPlayerView.ApplyEmote(emoteId);
                }

                SetStatus(emoteId.ToUpperInvariant());
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                sendInProgress = false;
            }
        }

        private void SetStatus(string value)
        {
            if (statusLabel != null)
            {
                statusLabel.text = value;
            }
        }
    }
}