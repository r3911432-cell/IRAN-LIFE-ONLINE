using System;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Non-violent city-law UI for traffic citations, station processing and a
    /// one-time lawyer appeal. It contains no pursuit or evasion controls.
    /// </summary>
    public sealed class MobileCityLawPanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;

        private RectTransform panel;
        private Text statusText;
        private Text caseText;
        private Button stationButton;
        private Button lawyerButton;
        private CityLawStateDto currentLaw;
        private string currentNotice;
        private float nextCountdownUpdate;

        public void Configure(IranLifeOnlineClient networkClient)
        {
            client = networkClient;
        }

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
                client.Error += HandleClientError;
                client.Connected += HandleConnected;
                client.Disconnected += HandleDisconnected;
                currentLaw = client.CurrentCityLaw;
                if (client.IsConnected)
                {
                    _ = SendActionAsync("sync");
                }
            }
            else
            {
                SetStatus("Game server client is not configured.");
            }

            Refresh();
        }

        private void Update()
        {
            if (currentLaw == null || !currentLaw.isDetained ||
                Time.unscaledTime < nextCountdownUpdate)
            {
                return;
            }

            nextCountdownUpdate = Time.unscaledTime + 1f;
            currentLaw.remainingSeconds = Mathf.Max(0, currentLaw.remainingSeconds - 1);
            Refresh();
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
                client.Error -= HandleClientError;
                client.Connected -= HandleConnected;
                client.Disconnected -= HandleDisconnected;
            }
        }

        private void BuildUi()
        {
            var canvas = MobileUiFactory.EnsureCanvas();

            MobileUiFactory.CreateButton(
                canvas.transform,
                "City Law Toggle",
                "LEGAL",
                new Vector2(150f, 60f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(28f, -106f),
                TogglePanel,
                20);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "City Law Panel",
                new Vector2(560f, 410f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.025f, 0.04f, 0.055f, 0.97f));

            MobileUiFactory.CreateText(
                panel,
                "City Law Heading",
                "CITY LAW & LEGAL SERVICES",
                27,
                TextAnchor.MiddleCenter,
                new Vector2(520f, 54f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -16f),
                Color.white);

            caseText = MobileUiFactory.CreateText(
                panel,
                "City Law Case",
                "Loading your city-law record...",
                19,
                TextAnchor.UpperLeft,
                new Vector2(500f, 120f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -82f),
                new Color(0.82f, 0.88f, 0.92f));

            statusText = MobileUiFactory.CreateText(
                panel,
                "City Law Notice",
                string.Empty,
                15,
                TextAnchor.MiddleCenter,
                new Vector2(500f, 50f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 66f),
                new Color(0.58f, 0.83f, 0.72f));

            stationButton = MobileUiFactory.CreateButton(
                panel,
                "Process Case At Police Station",
                "PROCESS CASE AT POLICE STATION",
                new Vector2(480f, 54f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 22f),
                ProcessAtStation,
                16);

            lawyerButton = MobileUiFactory.CreateButton(
                panel,
                "Request One Time Lawyer Appeal",
                "REQUEST LAWYER APPEAL",
                new Vector2(480f, 54f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 86f),
                RequestLawyer,
                17);

            var refresh = MobileUiFactory.CreateButton(
                panel,
                "Refresh City Law Record",
                "REFRESH",
                new Vector2(118f, 40f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-14f, -14f),
                RefreshFromServer,
                14);

            panel.gameObject.SetActive(false);
        }

        private void HandleConnected()
        {
            _ = SendActionAsync("sync");
        }

        private void HandleDisconnected(string reason)
        {
            if (stationButton != null)
            {
                stationButton.interactable = false;
            }

            if (lawyerButton != null)
            {
                lawyerButton.interactable = false;
            }

            SetStatus("Game disconnected. Reconnect to load your legal record.");
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null || message.type != "lawState" || message.law == null)
            {
                return;
            }

            currentLaw = message.law;
            currentNotice = message.notice;
            nextCountdownUpdate = Time.unscaledTime + 1f;
            Refresh();
        }

        private void HandleClientError(string error)
        {
            SetStatus(string.IsNullOrWhiteSpace(error) ? "Legal service request failed." : error);
        }

        private void Refresh()
        {
            if (caseText == null)
            {
                return;
            }

            if (currentLaw == null)
            {
                caseText.text = "Connect to the game server to load your legal record.";
                if (stationButton != null) stationButton.interactable = false;
                if (lawyerButton != null) lawyerButton.interactable = false;
                return;
            }

            if (currentLaw.isDetained)
            {
                caseText.text =
                    "STATUS: SERVING IN-GAME SENTENCE\n" +
                    "Remaining time: " + FormatDuration(currentLaw.remainingSeconds) + "\n" +
                    "Citations on record: " + currentLaw.activeCitations + "\n" +
                    "A lawyer may request one sentence review.";
            }
            else if (currentLaw.wantedLevel > 0)
            {
                caseText.text =
                    "STATUS: OPEN CITY-LAW CASE\n" +
                    "Active citations: " + currentLaw.activeCitations + "\n" +
                    "Case level: " + currentLaw.wantedLevel + " / 4\n" +
                    "Visit the marked city police service centre to process the case.";
            }
            else
            {
                caseText.text =
                    "STATUS: CLEAR\n" +
                    "Active citations: " + currentLaw.activeCitations + "\n" +
                    "Total citations: " + currentLaw.totalCitations + "\n" +
                    "The central district has a server-measured in-game speed zone.";
            }

            if (stationButton != null)
            {
                stationButton.interactable =
                    !currentLaw.isDetained && currentLaw.wantedLevel > 0 && client != null && client.IsConnected;
            }

            if (lawyerButton != null)
            {
                lawyerButton.interactable =
                    currentLaw.isDetained && currentLaw.lawyerAppealAvailable &&
                    client != null && client.IsConnected;
            }

            if (!string.IsNullOrWhiteSpace(currentNotice))
            {
                SetStatus(currentNotice);
            }
        }

        private void TogglePanel()
        {
            if (panel != null)
            {
                panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            }

            RefreshFromServer();
        }

        private void ProcessAtStation()
        {
            _ = SendActionAsync("surrender");
        }

        private void RequestLawyer()
        {
            _ = SendActionAsync("lawyer");
        }

        private void RefreshFromServer()
        {
            _ = SendActionAsync("sync");
        }

        private async System.Threading.Tasks.Task SendActionAsync(string action)
        {
            if (client == null || !client.IsConnected)
            {
                SetStatus("Connect to the game server first.");
                return;
            }

            try
            {
                await client.SendCityLawActionAsync(action);
                SetStatus("Legal service request sent...");
            }
            catch (Exception exception)
            {
                SetStatus("Legal service unavailable: " + exception.Message);
            }
        }

        private void SetStatus(string value)
        {
            if (statusText != null)
            {
                statusText.text = value;
            }
        }

        private static string FormatDuration(int seconds)
        {
            seconds = Mathf.Max(0, seconds);
            var hours = seconds / 3600;
            var minutes = (seconds % 3600) / 60;
            var remaining = seconds % 60;

            return hours > 0
                ? string.Format("{0:00}:{1:00}:{2:00}", hours, minutes, remaining)
                : string.Format("{0:00}:{1:00}", minutes, remaining);
        }
    }
}
