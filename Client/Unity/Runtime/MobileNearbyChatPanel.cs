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
        private readonly HashSet<string> mutedChatPlayerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private RectTransform panel;
        private Text transcript;
        private Text statusLabel;
        private InputField messageInput;
        private Button sendButton;
        private Button reportLastSenderButton;
        private Button muteLastSenderButton;
        private RectTransform reportPanel;
        private string lastChatPlayerId;
        private bool sendInProgress;
        private bool reportInProgress;
        private string loadedMuteAccountId;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            BuildPanel();
            EnsureMutePreferencesLoaded();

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

            reportLastSenderButton = MobileUiFactory.CreateButton(
                panel,
                "Nearby Chat Report Last Sender",
                "REPORT LAST",
                new Vector2(142f, 42f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-18f, -20f),
                ToggleReportMenu,
                16);
            reportLastSenderButton.interactable = false;
            BuildReportCategoryPanel();

            muteLastSenderButton = MobileUiFactory.CreateButton(
                panel,
                "Nearby Chat Mute Last Sender",
                "MUTE LAST",
                new Vector2(130f, 42f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-18f, 80f),
                ToggleMuteLastSender,
                16);
            muteLastSenderButton.interactable = false;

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
                new Vector2(360f, 28f),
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
                EnsureMutePreferencesLoaded();
                var name = string.IsNullOrWhiteSpace(message.displayName)
                    ? "Player"
                    : message.displayName;

                var line = name + ": " + (message.chatText ?? string.Empty);
                if (!string.IsNullOrWhiteSpace(message.playerId))
                {
                    lastChatPlayerId = message.playerId;
                    UpdateReportButton();
                    UpdateMuteButton();
                    if (mutedChatPlayerIds.Contains(lastChatPlayerId))
                    {
                        SetStatus("A muted player's new chat message was hidden.");
                        return;
                    }
                }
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

        private void BuildReportCategoryPanel()
        {
            reportPanel = MobileUiFactory.CreatePanel(
                panel,
                "Nearby Chat Report Categories",
                new Vector2(490f, 178f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.045f, 0.065f, 0.085f, 0.99f));

            MobileUiFactory.CreateText(
                reportPanel,
                "Nearby Chat Report Heading",
                "WHY ARE YOU REPORTING THIS PLAYER?",
                19,
                TextAnchor.MiddleCenter,
                new Vector2(460f, 38f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -10f),
                Color.white);

            CreateReportCategoryButton("Harassment", "harassment", -116f, -66f);
            CreateReportCategoryButton("Privacy", "privacy", 116f, -66f);
            CreateReportCategoryButton("Spam", "spam", -116f, -120f);
            CreateReportCategoryButton("Other", "other", 116f, -120f);
            reportPanel.gameObject.SetActive(false);
        }

        private void CreateReportCategoryButton(string label, string category, float x, float y)
        {
            MobileUiFactory.CreateButton(
                reportPanel,
                "Nearby Chat Report " + category,
                label,
                new Vector2(218f, 44f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(x, y),
                () => _ = ReportLastSenderAsync(category),
                18);
        }

        private void ToggleReportMenu()
        {
            if (reportPanel == null ||
                string.IsNullOrWhiteSpace(lastChatPlayerId) ||
                client == null ||
                !client.IsConnected)
            {
                SetStatus("A connected nearby sender is required to submit a report.");
                return;
            }

            var profile = client.CurrentProfile;
            if (profile != null &&
                string.Equals(profile.accountId, lastChatPlayerId, StringComparison.OrdinalIgnoreCase))
            {
                SetStatus("You cannot report your own message.");
                return;
            }

            reportPanel.gameObject.SetActive(!reportPanel.gameObject.activeSelf);
        }

        private async Task ReportLastSenderAsync(string category)
        {
            if (reportInProgress ||
                string.IsNullOrWhiteSpace(lastChatPlayerId) ||
                client == null ||
                !client.IsConnected)
            {
                SetStatus("A connected nearby sender is required to submit a report.");
                return;
            }

            var profile = client.CurrentProfile;
            if (profile != null &&
                string.Equals(profile.accountId, lastChatPlayerId, StringComparison.OrdinalIgnoreCase))
            {
                SetStatus("You cannot report your own message.");
                return;
            }

            reportInProgress = true;
            if (reportLastSenderButton != null)
            {
                reportLastSenderButton.interactable = false;
            }

            try
            {
                await client.ReportPlayerAsync(lastChatPlayerId, category, "chat");
                if (reportPanel != null)
                {
                    reportPanel.gameObject.SetActive(false);
                }
                SetStatus("Report submitted for the last nearby chat sender.");
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                reportInProgress = false;
                UpdateReportButton();
            }
        }

        private void ToggleMuteLastSender()
        {
            EnsureMutePreferencesLoaded();
            if (string.IsNullOrWhiteSpace(lastChatPlayerId) ||
                client == null ||
                !client.IsConnected)
            {
                SetStatus("A connected nearby sender is required.");
                return;
            }

            var profile = client.CurrentProfile;
            if (profile != null &&
                string.Equals(profile.accountId, lastChatPlayerId, StringComparison.OrdinalIgnoreCase))
            {
                SetStatus("You cannot mute your own chat messages.");
                return;
            }

            if (mutedChatPlayerIds.Contains(lastChatPlayerId))
            {
                mutedChatPlayerIds.Remove(lastChatPlayerId);
                SaveMutePreferences();
                SetStatus("Nearby chat messages from this player are visible again.");
            }
            else
            {
                mutedChatPlayerIds.Add(lastChatPlayerId);
                SaveMutePreferences();
                SetStatus("New nearby chat messages from this player are hidden on this account.");
            }

            UpdateMuteButton();
        }

        private void UpdateMuteButton()
        {
            EnsureMutePreferencesLoaded();
            if (muteLastSenderButton == null)
            {
                return;
            }

            var profile = client != null ? client.CurrentProfile : null;
            var isSelf = profile != null &&
                string.Equals(profile.accountId, lastChatPlayerId, StringComparison.OrdinalIgnoreCase);
            var isMuted = !string.IsNullOrWhiteSpace(lastChatPlayerId) &&
                mutedChatPlayerIds.Contains(lastChatPlayerId);

            muteLastSenderButton.interactable =
                client != null &&
                client.IsConnected &&
                !string.IsNullOrWhiteSpace(lastChatPlayerId) &&
                !isSelf;

            var label = muteLastSenderButton.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.text = isMuted ? "UNMUTE LAST" : "MUTE LAST";
            }
        }


        private void EnsureMutePreferencesLoaded()
        {
            var profile = client != null ? client.CurrentProfile : null;
            var accountId = profile != null ? profile.accountId : null;

            if (string.IsNullOrWhiteSpace(accountId))
            {
                if (!string.IsNullOrEmpty(loadedMuteAccountId))
                {
                    mutedChatPlayerIds.Clear();
                    loadedMuteAccountId = null;
                }
                return;
            }

            if (string.Equals(loadedMuteAccountId, accountId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            mutedChatPlayerIds.Clear();
            loadedMuteAccountId = accountId;

            var saved = PlayerPrefs.GetString(GetMutePreferencesKey(accountId), string.Empty);
            if (string.IsNullOrWhiteSpace(saved))
            {
                return;
            }

            try
            {
                var preferences = JsonUtility.FromJson<MutedPlayerPreferences>(saved);
                if (preferences == null || preferences.playerIds == null)
                {
                    return;
                }

                foreach (var playerId in preferences.playerIds)
                {
                    if (Guid.TryParse(playerId, out var parsedId) && parsedId != Guid.Empty)
                    {
                        mutedChatPlayerIds.Add(parsedId.ToString());
                    }
                }
            }
            catch (Exception)
            {
                // Ignore malformed local preferences; chat remains usable.
                mutedChatPlayerIds.Clear();
            }
        }

        private void SaveMutePreferences()
        {
            EnsureMutePreferencesLoaded();
            if (string.IsNullOrWhiteSpace(loadedMuteAccountId))
            {
                return;
            }

            var playerIds = new List<string>(mutedChatPlayerIds);
            playerIds.Sort(StringComparer.OrdinalIgnoreCase);
            var preferences = new MutedPlayerPreferences
            {
                playerIds = playerIds.ToArray()
            };

            PlayerPrefs.SetString(
                GetMutePreferencesKey(loadedMuteAccountId),
                JsonUtility.ToJson(preferences));
            PlayerPrefs.Save();
        }

        private static string GetMutePreferencesKey(string accountId)
        {
            return "iran_life_muted_chat_players_" + accountId;
        }

        [Serializable]
        private sealed class MutedPlayerPreferences
        {
            public string[] playerIds;
        }

        private void UpdateReportButton()
        {
            if (reportLastSenderButton == null)
            {
                return;
            }

            var profile = client != null ? client.CurrentProfile : null;
            var isSelf = profile != null &&
                string.Equals(profile.accountId, lastChatPlayerId, StringComparison.OrdinalIgnoreCase);
            reportLastSenderButton.interactable =
                !reportInProgress &&
                client != null &&
                client.IsConnected &&
                !string.IsNullOrWhiteSpace(lastChatPlayerId) &&
                !isSelf;
        }

        private void HandleDisconnected(string reason)
        {
            lastChatPlayerId = null;
            if (reportPanel != null)
            {
                reportPanel.gameObject.SetActive(false);
            }
            UpdateReportButton();
            UpdateMuteButton();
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
