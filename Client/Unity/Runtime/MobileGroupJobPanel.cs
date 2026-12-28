using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// In-game cooperative jobs board. Teams are server-managed and contain up to four players.
    /// </summary>
    public sealed class MobileGroupJobPanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;

        private RectTransform panel;
        private InputField targetNameInput;
        private Text teamText;
        private Text objectiveText;
        private Text statusText;
        private string pendingGroupId;
        private string activeGroupId;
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
                "Group Jobs Toggle",
                "TEAM JOB",
                new Vector2(170f, 64f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(30f, -184f),
                TogglePanel,
                20);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Group Jobs Panel",
                new Vector2(680f, 700f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.025f, 0.045f, 0.06f, 0.98f));

            MobileUiFactory.CreateText(
                panel,
                "Group Jobs Heading",
                "CO-OP CITY JOBS  ·  UP TO 4 PLAYERS",
                26,
                TextAnchor.MiddleCenter,
                new Vector2(640f, 48f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -18f),
                Color.white);

            teamText = MobileUiFactory.CreateText(
                panel,
                "Group Team Summary",
                "No team yet. Create a route to become the leader.",
                19,
                TextAnchor.UpperCenter,
                new Vector2(630f, 62f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -76f),
                new Color(0.86f, 0.91f, 0.94f));

            objectiveText = MobileUiFactory.CreateText(
                panel,
                "Group Objective",
                "Invite a nearby player by their exact display name, then start the route at the depot.",
                18,
                TextAnchor.UpperCenter,
                new Vector2(630f, 92f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -145f),
                new Color(0.72f, 0.83f, 0.9f));

            MobileUiFactory.CreateButton(
                panel,
                "Create Courier Team",
                "CREATE COURIER TEAM",
                new Vector2(300f, 62f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -258f),
                () => _ = RunActionAsync(() => client.CreateGroupJobAsync("courier"), "Creating courier team..."),
                18);

            MobileUiFactory.CreateButton(
                panel,
                "Create Taxi Team",
                "CREATE TAXI TEAM",
                new Vector2(300f, 62f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-24f, -258f),
                () => _ = RunActionAsync(() => client.CreateGroupJobAsync("taxi"), "Creating taxi team..."),
                18);

            targetNameInput = MobileUiFactory.CreateInputField(
                panel,
                "Group Invite Target",
                "Exact nearby player display name",
                new Vector2(420f, 56f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(22f, -346f),
                InputField.ContentType.Standard,
                48);

            MobileUiFactory.CreateButton(
                panel,
                "Invite Group Player",
                "INVITE",
                new Vector2(130f, 56f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-22f, -346f),
                () => _ = RunActionAsync(() => client.InviteGroupMemberAsync(targetNameInput.text), "Sending invitation..."),
                18);

            MobileUiFactory.CreateButton(
                panel,
                "Accept Group Invite",
                "ACCEPT INVITE",
                new Vector2(195f, 58f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -420f),
                () => _ = AcceptInviteAsync(),
                17);

            MobileUiFactory.CreateButton(
                panel,
                "Decline Group Invite",
                "DECLINE",
                new Vector2(160f, 58f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -420f),
                () => _ = RunActionAsync(() => client.DeclineGroupInviteAsync(), "Invitation declined."),
                17);

            MobileUiFactory.CreateButton(
                panel,
                "Start Group Route",
                "START ROUTE",
                new Vector2(195f, 58f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-24f, -420f),
                () => _ = RunActionAsync(() => client.StartGroupJobAsync(), "Starting team route..."),
                17);

            MobileUiFactory.CreateButton(
                panel,
                "Complete Current Group Stop",
                "COMPLETE CHECKPOINT",
                new Vector2(300f, 58f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -496f),
                () => _ = CompleteCurrentCheckpointAsync(),
                17);

            MobileUiFactory.CreateButton(
                panel,
                "Leave Group Route",
                "LEAVE TEAM",
                new Vector2(160f, 58f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -496f),
                () => _ = RunActionAsync(() => client.LeaveGroupJobAsync(), "Leaving the team..."),
                17);

            MobileUiFactory.CreateButton(
                panel,
                "Cancel Group Route",
                "CANCEL TEAM",
                new Vector2(160f, 58f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-24f, -496f),
                () => _ = RunActionAsync(() => client.CancelGroupJobAsync(), "Cancelling team route..."),
                17);

            statusText = MobileUiFactory.CreateText(
                panel,
                "Group Jobs Status",
                "Invitations expire after 60 seconds. The leader starts the route at the depot.",
                16,
                TextAnchor.MiddleCenter,
                new Vector2(630f, 42f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 18f),
                new Color(0.65f, 0.78f, 0.86f));

            MobileUiFactory.CreateButton(
                panel,
                "Group Jobs Close",
                "X",
                new Vector2(52f, 44f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-12f, -12f),
                TogglePanel,
                18);

            panel.gameObject.SetActive(false);
        }

        private void TogglePanel()
        {
            if (panel != null)
            {
                panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            }
        }

        private async Task AcceptInviteAsync()
        {
            if (string.IsNullOrWhiteSpace(pendingGroupId))
            {
                SetStatus("There is no pending group invitation.");
                return;
            }

            await RunActionAsync(
                () => client.AcceptGroupInviteAsync(pendingGroupId),
                "Joining group...");
        }

        private async Task CompleteCurrentCheckpointAsync()
        {
            if (string.IsNullOrWhiteSpace(currentObjectiveId))
            {
                SetStatus("No active group checkpoint is available.");
                return;
            }

            await RunActionAsync(
                () => client.CompleteGroupJobObjectiveAsync(currentObjectiveId),
                "Submitting checkpoint to the server...");
        }

        private string currentObjectiveId;

        private async Task RunActionAsync(Func<Task> action, string pendingMessage)
        {
            if (requestInProgress)
            {
                return;
            }

            if (client == null || !client.IsConnected)
            {
                SetStatus("Connect to the game server first.");
                return;
            }

            requestInProgress = true;
            SetStatus(pendingMessage);
            try
            {
                await action();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            if (message.type == "groupInvite")
            {
                pendingGroupId = message.groupId;
                SetStatus("Invitation from " + (message.leaderDisplayName ?? "a player") +
                    " to join " + (message.jobTitle ?? "a group job") + ". Open TEAM JOB and accept.");
                if (panel != null)
                {
                    panel.gameObject.SetActive(true);
                }
            }
            else if (message.type == "groupJobState")
            {
                if (message.completed || (!message.started && string.IsNullOrEmpty(message.groupId)))
                {
                    currentObjectiveId = null;
                    activeGroupId = null;
                    if (teamText != null)
                    {
                        teamText.text = message.completed
                            ? "TEAM ROUTE COMPLETED"
                            : "No active team";
                    }
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(message.objectiveId))
                    {
                        currentObjectiveId = message.objectiveId;
                    }

                    if (teamText != null)
                    {
                        var members = message.members == null ? 0 : message.members.Length;
                        teamText.text = (message.jobTitle ?? message.jobId ?? "Group route") +
                            "  ·  " + members + " member(s)  ·  " +
                            (message.started ? "IN PROGRESS" : "WAITING AT DEPOT");
                    }
                }

                if (objectiveText != null)
                {
                    objectiveText.text = !string.IsNullOrWhiteSpace(message.objectiveDescription)
                        ? message.objectiveDescription + "\nCheckpoint " +
                          Math.Min(message.nextObjectiveIndex + 1, Math.Max(1, message.objectiveCount)) +
                          " / " + message.objectiveCount
                        : (message.notice ?? "Team information updated.");
                }

                if (!string.IsNullOrWhiteSpace(message.notice))
                {
                    SetStatus(message.notice);
                }
                if (!string.IsNullOrWhiteSpace(message.groupId) && !message.completed)
                {
                    activeGroupId = message.groupId;
                    pendingGroupId = null;
                }
            }
            else if (message.type == "groupNotice")
            {
                SetStatus(message.notice ?? "Group updated.");
            }
            else if (message.type == "error" && message.code != null &&
                (message.code.Contains("group") || message.code.Contains("invite")))
            {
                SetStatus(message.message ?? "The group-job action was not accepted.");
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
