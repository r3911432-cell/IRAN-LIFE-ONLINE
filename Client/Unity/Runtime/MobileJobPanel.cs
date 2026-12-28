using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Mobile work board for server-owned starter jobs and the persistent wallet.
    /// Job progress and money values are received from the game server, not calculated here.
    /// </summary>
    public sealed class MobileJobPanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;

        private RectTransform panel;
        private Text walletBadge;
        private Text panelWallet;
        private Text activeJobText;
        private Text objectiveText;
        private Text statusText;
        private static readonly string[] JobIds =
        {
            "courier", "taxi", "bus_driver", "mechanic", "tour_guide",
            "city_cleaner", "postal_worker", "farm_worker", "warehouse_worker",
            "airport_ground_crew"
        };

        private static readonly string[] JobLabels =
        {
            "COURIER", "TAXI", "CITY BUS", "MECHANIC", "CITY GUIDE",
            "CITY CLEANER", "POSTAL", "FARM WORKER", "WAREHOUSE", "AIRPORT CREW"
        };

        private Button[] jobButtons;
        private Button cancelButton;
        private bool isOpen;
        private CareerStateDto career;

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
                career = client.CurrentCareer;
            }

            Refresh();
            SetStatus(client != null && client.IsConnected
                ? "Choose a job near its depot."
                : "Log in and connect to see your wallet.");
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

            walletBadge = MobileUiFactory.CreateText(
                canvas.transform,
                "Wallet HUD",
                "CASH  --- CR",
                22,
                TextAnchor.MiddleRight,
                new Vector2(280f, 48f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-32f, -28f),
                new Color(0.66f, 0.94f, 0.77f, 1f));

            MobileUiFactory.CreateButton(
                canvas.transform,
                "Work Board Toggle",
                "JOBS",
                new Vector2(150f, 64f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(30f, -108f),
                TogglePanel,
                23);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Work Board Panel",
                new Vector2(680f, 780f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.025f, 0.045f, 0.06f, 0.97f));

            MobileUiFactory.CreateText(
                panel,
                "Work Board Heading",
                "WORK & WALLET",
                30,
                TextAnchor.MiddleCenter,
                new Vector2(560f, 52f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -18f),
                Color.white);

            panelWallet = MobileUiFactory.CreateText(
                panel,
                "Work Board Wallet",
                "BALANCE: --- CR",
                23,
                TextAnchor.MiddleCenter,
                new Vector2(560f, 40f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -75f),
                new Color(0.66f, 0.94f, 0.77f, 1f));

            activeJobText = MobileUiFactory.CreateText(
                panel,
                "Active Job Summary",
                "No active job",
                22,
                TextAnchor.MiddleCenter,
                new Vector2(560f, 54f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -126f),
                Color.white);

            objectiveText = MobileUiFactory.CreateText(
                panel,
                "Job Objective",
                "Accept a job to receive your first route checkpoint.",
                20,
                TextAnchor.UpperCenter,
                new Vector2(550f, 96f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -184f),
                new Color(0.85f, 0.89f, 0.92f));

            jobButtons = new Button[JobIds.Length];
            for (var index = 0; index < JobIds.Length; index++)
            {
                var captured = index;
                var row = index / 2;
                var column = index % 2;
                var horizontalOffset = column == 0 ? -155f : 155f;

                jobButtons[index] = MobileUiFactory.CreateButton(
                    panel,
                    "Start Job " + JobIds[index],
                    JobLabels[index],
                    new Vector2(290f, 58f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(horizontalOffset, -292f - (row * 66f)),
                    () => _ = RequestStartJobAsync(JobIds[captured]),
                    17);
            }

            cancelButton = MobileUiFactory.CreateButton(
                panel,
                "Cancel Active Job",
                "CANCEL CURRENT JOB",
                new Vector2(330f, 58f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 58f),
                () => _ = RequestCancelJobAsync(),
                18);

            statusText = MobileUiFactory.CreateText(
                panel,
                "Work Board Status",
                string.Empty,
                15,
                TextAnchor.MiddleCenter,
                new Vector2(560f, 28f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 16f),
                new Color(0.62f, 0.75f, 0.82f));

            panel.gameObject.SetActive(false);
        }

        private void TogglePanel()
        {
            isOpen = !isOpen;
            if (panel != null)
            {
                panel.gameObject.SetActive(isOpen);
            }
        }

        private async Task RequestStartJobAsync(string jobId)
        {
            if (client == null || !client.IsConnected)
            {
                SetStatus("Connect to the game server first.");
                return;
            }

            try
            {
                await client.StartJobAsync(jobId);
                SetStatus("Request sent. The server will confirm your job.");
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
        }

        private async Task RequestCancelJobAsync()
        {
            if (client == null || !client.IsConnected)
            {
                SetStatus("Connect to the game server first.");
                return;
            }

            try
            {
                await client.CancelActiveJobAsync();
                SetStatus("Cancellation request sent.");
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            if (message.type == "careerState" && message.career != null)
            {
                career = message.career;
                Refresh();

                if (message.rewardPaid > 0)
                {
                    SetStatus("Reward received: +" + message.rewardPaid + " CR");
                }
                else if (message.jobCompleted)
                {
                    SetStatus("Route completed. Great work!");
                }
                else if (!string.IsNullOrWhiteSpace(message.notice))
                {
                    SetStatus(message.notice);
                }
            }
            else if (message.type == "error" &&
                     (!string.IsNullOrEmpty(message.code) &&
                      (message.code.StartsWith("job", StringComparison.OrdinalIgnoreCase) ||
                       message.code == "no_active_job" ||
                       message.code == "unknown_job" ||
                       message.code == "wrong_job_objective")))
            {
                SetStatus(message.message ?? "The server did not accept the job action.");
            }
        }

        private void Refresh()
        {
            if (career == null)
            {
                if (walletBadge != null) walletBadge.text = "CASH  --- CR";
                if (panelWallet != null) panelWallet.text = "BALANCE: --- CR";
                if (activeJobText != null) activeJobText.text = "No career data received yet.";
                if (objectiveText != null) objectiveText.text = "Connect to the game server to load your wallet and job progress.";
                if (cancelButton != null) cancelButton.gameObject.SetActive(false);
                return;
            }

            var balance = career.walletBalance.ToString("N0");
            if (walletBadge != null)
            {
                walletBadge.text = "CASH  " + balance + " CR";
            }

            if (panelWallet != null)
            {
                panelWallet.text = "BALANCE: " + balance + " IR CREDITS";
            }

            var hasActiveJob = !string.IsNullOrEmpty(career.activeJobId);
            if (activeJobText != null)
            {
                activeJobText.text = hasActiveJob
                    ? (career.activeJobTitle ?? career.activeJobId) +
                      "  ·  " + (career.nextObjectiveIndex + 1) +
                      " / " + career.objectiveCount
                    : "No active job  ·  Completed routes: " + career.completedJobs;
            }

            if (objectiveText != null)
            {
                objectiveText.text = hasActiveJob
                    ? (career.nextObjectiveDescription ?? "Reach the next checkpoint.") +
                      "\n\nFollow the route in the city. Checkpoints must be completed in order."
                    : "Choose from ten city jobs: courier, taxi, bus, mechanic, guide, cleaner, postal, farm, warehouse and airport ground crew. The airport is a non-travel service area.";
            }

            if (jobButtons != null)
            {
                for (var index = 0; index < jobButtons.Length; index++)
                {
                    if (jobButtons[index] != null)
                    {
                        jobButtons[index].interactable = !hasActiveJob;
                    }
                }
            }
            if (cancelButton != null) cancelButton.gameObject.SetActive(hasActiveJob);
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