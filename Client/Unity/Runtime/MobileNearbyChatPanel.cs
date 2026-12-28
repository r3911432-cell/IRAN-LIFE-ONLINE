using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Lightweight runtime nearby-chat panel. The server decides who can receive
    /// each message based on the sender's current world, interior and position.
    /// </summary>
    public sealed class MobileNearbyChatPanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField, Range(3, 12)] private int visibleMessageCount = 8;

        private readonly List<string> recentMessages = new List<string>();
        private RectTransform panel;
        private Text transcript;
        private Text statusLabel;
        private InputField messageInput;
        private Button sendButton;
        private bool sendInProgress;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            BuildPanel();

            if (client != null)
            {
                client.ServerMessageReceived += HandleServerMessage;
                client.Disconnected += HandleDisconnected;
            }
            else
            {
                SetStatus("Login to use nearby chat.");
            }
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
                client.Disconnected -= HandleDisconnected;
            }
        }

        private void BuildPanel()
        {
            var canvas = MobileUiFactory.EnsureCanvas();

            MobileUiFactory.CreateButton(
                canvas.transform,
                "Nearby Chat Toggle",
                "CHAT",
                new Vector2(150f, 64f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(30f, -28f),
                TogglePanel,
                24);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Nearby Chat Panel",
                new Vector2(570f, 410f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(30f, -105f),
                new Color(0.025f, 0.045f, 0.062f, 0.96f));

            MobileUiFactory.CreateText(
                panel,
                "Nearby Chat Heading",
                "NEARBY CHAT  ·  60 UNITS",
                24,
                TextAnchor.MiddleLeft,
                new Vector2(520f, 48f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(22f, -18f),
                Color.white);

            transcript = MobileUiFactory.CreateText(
                panel,
                "Nearby Chat Transcript",
                "Messages from players close to you will appear here.",
                19,
                TextAnchor.UpperLeft,
                new Vector2(520f, 270f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(22f, -72f),
                new Color(0.88f, 0.92f, 0.95f));
            transcript.supportRichText = false;
            transcript.verticalOverflow = VerticalWrapMode.Truncate;

            messageInput = MobileUiFactory.CreateInputField(
                panel,
                "Nearby Chat Input",
                "Write a message...",
                new Vector2(390f, 62f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(18f, 20f),
                InputField.ContentType.Standard,
                180);

            // Never interpret player-entered text as rich-text markup.
            if (messageInput.textComponent != null)
            {
                messageInput.textComponent.supportRichText = false;
            }

            if (messageInput.placeholder is Text inputPlaceholder)
            {
                inputPlaceholder.supportRichText = false;
            }

            sendButton = MobileUiFactory.CreateButton(
                panel,
                "Nearby Chat Send",
                "SEND",
                new Vector2(130f, 62f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-18f, 20f),
                () => _ = SendCurrentMessageAsync(),
                22);

            statusLabel = MobileUiFactory.CreateText(
                panel,
                "Nearby Chat Status",
                "Only nearby players in your current area can see these messages.",
                15,
                TextAnchor.MiddleLeft,
                new Vector2(520f, 28f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(22f, 88f),
                new Color(0.62f, 0.72f, 0.80f));

            panel.gameObject.SetActive(false);
        }

        private void TogglePanel()
        {
            if (panel == null)
            {
                return;
            }

            panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            if (panel.gameObject.activeSelf && messageInput != null)
            {
                messageInput.ActivateInputField();
            }
        }

        private async Task SendCurrentMessageAsync()
        {
            if (sendInProgress || messageInput == null)
            {
                return;
            }

            var text = (messageInput.text ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                SetStatus("Type a message first.");
                return;
            }

            if (text.Length > 180)
            {
                SetStatus("Messages are limited to 180 characters.");
                return;
            }

            if (client == null || !client.IsConnected)
            {
                SetStatus("Connect to the game server first.");
                return;
            }

            sendInProgress = true;
            if (sendButton != null)
            {
                sendButton.interactable = false;
            }

            try
            {
                await client.SendChatAsync(text);
                messageInput.text = string.Empty;
                SetStatus("Sent to nearby players.");
                messageInput.ActivateInputField();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                sendInProgress = false;
                if (sendButton != null)
                {
                    sendButton.interactable = true;
                }
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            if (message.type == "chatMessage")
            {
                var name = string.IsNullOrWhiteSpace(message.displayName)
                    ? "Player"
                    : message.displayName;

                var line = name + ": " + (message.chatText ?? string.Empty);
                recentMessages.Add(line);

                var limit = Mathf.Clamp(visibleMessageCount, 3, 12);
                while (recentMessages.Count > limit)
                {
                    recentMessages.RemoveAt(0);
                }

                if (transcript != null)
                {
                    transcript.text = string.Join("\n", recentMessages);
                }

                if (panel != null && !panel.gameObject.activeSelf)
                {
                    SetStatus("New nearby message.");
                }
            }
            else if (message.type == "error" &&
                     (message.code == "chat_rate_limited" ||
                      message.code == "invalid_chat"))
            {
                SetStatus(message.message ?? "The chat message was not accepted.");
            }
        }

        private void HandleDisconnected(string reason)
        {
            SetStatus("Disconnected. Nearby chat is unavailable.");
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
