using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Runtime mobile mission board and active-objective HUD.
    /// The online server owns progress/rewards; local definitions supply display text
    /// and matching checkpoint trigger IDs.
    /// </summary>
    public sealed class MobileMissionPanel : MonoBehaviour
    {
        [SerializeField] private MissionManager missionManager;

        private RectTransform panel;
        private Text missionSummary;
        private Text objectiveText;
        private Text statusText;
        private Button[] missionButtons;
        private Button cancelButton;
        private bool isOpen;

        public void Configure(MissionManager manager)
        {
            missionManager = manager;
        }

        private void Start()
        {
            if (missionManager == null)
            {
                missionManager = FindObjectOfType<MissionManager>();
            }

            BuildUi();

            if (missionManager != null)
            {
                missionManager.StateChanged += Refresh;
            }
            else
            {
                SetStatus("Add a MissionManager to the scene.");
            }

            Refresh();
        }

        private void OnDestroy()
        {
            if (missionManager != null)
            {
                missionManager.StateChanged -= Refresh;
            }
        }

        private void BuildUi()
        {
            var canvas = MobileUiFactory.EnsureCanvas();

            MobileUiFactory.CreateButton(
                canvas.transform,
                "Mission Board Toggle",
                "MISSIONS",
                new Vector2(190f, 66f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-34f, -112f),
                TogglePanel,
                22);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Mission Board",
                new Vector2(590f, 550f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.025f, 0.045f, 0.06f, 0.97f));

            MobileUiFactory.CreateText(
                panel,
                "Mission Board Heading",
                "MISSION BOARD",
                30,
                TextAnchor.MiddleCenter,
                new Vector2(540f, 54f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -18f),
                Color.white);

            missionSummary = MobileUiFactory.CreateText(
                panel,
                "Mission Summary",
                "No mission selected.",
                20,
                TextAnchor.UpperLeft,
                new Vector2(530f, 74f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -82f),
                new Color(0.78f, 0.86f, 0.91f));

            objectiveText = MobileUiFactory.CreateText(
                panel,
                "Mission Objective",
                "Choose a mission below.",
                22,
                TextAnchor.UpperLeft,
                new Vector2(530f, 82f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -158f),
                Color.white);

            statusText = MobileUiFactory.CreateText(
                panel,
                "Mission Status",
                string.Empty,
                15,
                TextAnchor.MiddleLeft,
                new Vector2(380f, 34f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(24f, 18f),
                new Color(0.55f, 0.82f, 0.72f));

            cancelButton = MobileUiFactory.CreateButton(
                panel,
                "Cancel Active Mission",
                "CANCEL",
                new Vector2(142f, 42f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -230f),
                CancelMission,
                16);

            BuildMissionButtons();
            panel.gameObject.SetActive(false);
        }

        private void BuildMissionButtons()
        {
            if (missionManager == null || missionManager.Missions == null)
            {
                return;
            }

            var missions = missionManager.Missions;
            var buttonCount = Mathf.Min(missions.Length, 4);
            missionButtons = new Button[buttonCount];

            for (var i = 0; i < buttonCount; i++)
            {
                var mission = missions[i];
                if (mission == null || string.IsNullOrWhiteSpace(mission.missionId))
                {
                    continue;
                }

                var capturedId = mission.missionId;
                var label = string.IsNullOrWhiteSpace(mission.title)
                    ? capturedId
                    : mission.title;

                missionButtons[i] = MobileUiFactory.CreateButton(
                    panel,
                    "Mission Select " + capturedId,
                    label,
                    new Vector2(510f, 58f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -290f - (i * 66f)),
                    () => SelectMission(capturedId),
                    20);
            }

            if (missions.Length > buttonCount)
            {
                SetStatus("Showing the first four missions. Keep the starter board to four or fewer.");
            }
        }

        private void SelectMission(string missionId)
        {
            if (missionManager == null)
            {
                SetStatus("Mission system is not configured.");
                return;
            }

            if (missionManager.TryStartMission(missionId))
            {
                SetStatus(missionManager.IsServerBacked
                    ? "Mission request sent. Waiting for server confirmation..."
                    : "Mission selected. Follow the active objective.");
            }
            else
            {
                SetStatus("This mission cannot be started right now.");
            }

            Refresh();
        }

        private void CancelMission()
        {
            if (missionManager == null || !missionManager.TryCancelMission())
            {
                SetStatus("There is no cancellable active mission.");
                return;
            }

            SetStatus("Mission cancellation requested.");
            Refresh();
        }

        private void TogglePanel()
        {
            isOpen = !isOpen;
            if (panel != null)
            {
                panel.gameObject.SetActive(isOpen);
            }
        }

        private void Refresh()
        {
            if (missionManager == null)
            {
                if (missionSummary != null)
                {
                    missionSummary.text = "Mission board is not configured.";
                }

                if (objectiveText != null)
                {
                    objectiveText.text = "Add MissionManager and configure mission objectives.";
                }

                return;
            }

            var active = missionManager.ActiveMission;
            if (missionSummary != null)
            {
                missionSummary.text = active == null
                    ? "No mission selected"
                    : (active.title ?? active.missionId) + "\n" +
                      (active.description ?? string.Empty);
            }

            if (objectiveText != null)
            {
                objectiveText.text = missionManager.GetCurrentObjectiveText() +
                    "\n\n" + missionManager.GetProgressText();
            }

            if (!string.IsNullOrWhiteSpace(missionManager.LastServerNotice))
            {
                var rewardText = missionManager.LastRewardPaid > 0
                    ? "  ·  +" + missionManager.LastRewardPaid + " IR Credits"
                    : string.Empty;
                SetStatus(missionManager.LastServerNotice + rewardText);
            }

            if (cancelButton != null)
            {
                cancelButton.interactable =
                    missionManager.HasActiveMission && !missionManager.RequestPending;
            }

            if (missionButtons != null)
            {
                for (var i = 0; i < missionButtons.Length; i++)
                {
                    if (missionButtons[i] == null)
                    {
                        continue;
                    }

                    var mission = missionManager.Missions[i];
                    missionButtons[i].interactable =
                        !missionManager.RequestPending &&
                        mission != null &&
                        !missionManager.IsMissionCompleted(mission.missionId) &&
                        (!missionManager.HasActiveMission ||
                         string.Equals(
                             missionManager.ActiveMission.missionId,
                             mission.missionId,
                             System.StringComparison.OrdinalIgnoreCase));
                }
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
