using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Shows the game driving-license status and lets a player start the course
    /// at the Isfahan driving school. Server checkpoints grant the license.
    /// </summary>
    public sealed class MobileDriverLicensePanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;

        private RectTransform panel;
        private Text licenseText;
        private Text statusText;
        private Button startButton;
        private bool requestInProgress;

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
            }

            Refresh(client != null ? client.CurrentDriverLicense : null);
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
                client.Error -= HandleClientError;
                client.Connected -= HandleConnected;
            }
        }

        private void BuildUi()
        {
            var canvas = MobileUiFactory.EnsureCanvas();
            MobileUiFactory.CreateButton(
                canvas.transform,
                "Driving License Toggle",
                "LICENSE",
                new Vector2(158f, 60f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(30f, -180f),
                TogglePanel,
                18);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Driving License Panel",
                new Vector2(620f, 400f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.025f, 0.045f, 0.06f, 0.98f));

            MobileUiFactory.CreateText(
                panel,
                "Driving License Heading",
                "ISFAHAN DRIVING SCHOOL",
                27,
                TextAnchor.MiddleCenter,
                new Vector2(580f, 48f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -18f),
                Color.white);

            licenseText = MobileUiFactory.CreateText(
                panel,
                "Driving License Status",
                "Connect to the city server to check your license.",
                20,
                TextAnchor.MiddleCenter,
                new Vector2(560f, 110f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -82f),
                new Color(0.86f, 0.92f, 0.96f, 1f));

            startButton = MobileUiFactory.CreateButton(
                panel,
                "Start Driving Test",
                "START TEST AT THE DRIVING SCHOOL",
                new Vector2(560f, 64f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -220f),
                StartTest,
                18);

            statusText = MobileUiFactory.CreateText(
                panel,
                "Driving License Notice",
                "Complete the three marked checkpoints in order.",
                17,
                TextAnchor.MiddleCenter,
                new Vector2(560f, 54f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 22f),
                new Color(0.7f, 0.82f, 0.9f, 1f));

            panel.gameObject.SetActive(false);
        }

        private void TogglePanel()
        {
            if (panel == null)
            {
                return;
            }

            panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            if (panel.gameObject.activeSelf)
            {
                _ = SendActionAsync("sync");
            }
        }

        private void HandleConnected()
        {
            _ = SendActionAsync("sync");
        }

        private void StartTest()
        {
            _ = SendActionAsync("start");
        }

        private async Task SendActionAsync(string action)
        {
            if (client == null || !client.IsConnected)
            {
                SetStatus("Log in and connect to the city first.");
                return;
            }

            if (requestInProgress)
            {
                return;
            }

            requestInProgress = true;
            if (startButton != null)
            {
                startButton.interactable = false;
            }

            try
            {
                await client.SendLicenseActionAsync(action);
                SetStatus("Request sent. The server will confirm your progress.");
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
                Refresh(client.CurrentDriverLicense);
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            if (message.type == "licenseState" && message.driverLicense != null)
            {
                Refresh(message.driverLicense);
                if (!string.IsNullOrEmpty(message.notice))
                {
                    SetStatus(message.notice);
                }
            }
        }

        private void HandleClientError(string error)
        {
            SetStatus(error);
        }

        private void Refresh(DriverLicenseDto license)
        {
            if (licenseText == null)
            {
                return;
            }

            if (license == null)
            {
                licenseText.text = "Connect to the city server to check your license.";
            }
            else if (license.hasDriverLicense)
            {
                licenseText.text = "LICENSE ACTIVE\nYou can collect and drive your owned cars.";
            }
            else if (license.testInProgress)
            {
                licenseText.text = "TEST IN PROGRESS  ·  " +
                    (license.nextObjectiveIndex + 1) + " / " + license.objectiveCount +
                    "\n" + (license.nextObjectiveDescription ?? "Reach the next course marker.");
            }
            else
            {
                licenseText.text = "NO DRIVING LICENSE\nVisit the driving school and pass the three checkpoint course.";
            }

            if (startButton != null)
            {
                startButton.interactable = !requestInProgress &&
                    license != null &&
                    !license.hasDriverLicense &&
                    !license.testInProgress;
                startButton.gameObject.SetActive(
                    license == null || (!license.hasDriverLicense && !license.testInProgress));
            }
        }

        private void SetStatus(string message)
        {
            if (statusText != null)
            {
                statusText.text = message ?? string.Empty;
            }
        }
    }
}
