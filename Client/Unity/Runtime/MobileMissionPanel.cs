using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Runtime mobile mission board and active-objective HUD.
    /// Configure MissionManager and checkpoint triggers in the Unity scene.
    /// </summary>
    public sealed class MobileMissionPanel : MonoBehaviour
    {
        [SerializeField] private MissionManager missionManager;

        private RectTransform panel;
        private Text missionSummary;
        private Text objectiveText;
        private Text statusText;
        private bool isOpen;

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
                new Vector2(590f, 490f),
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
                16,
                TextAnchor.MiddleLeft,
                new Vector2(530f, 30f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(28f, 24f),
                new Color(0.55f, 0.82f, 0.72f));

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

                MobileUiFactory.CreateButton(
                    panel,
                    "Mission Select " + capturedId,
                    label,
                    new Vector2(510f, 58f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -260f - (i * 66f)),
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
                SetStatus("Mission selected. Follow the active objective.");
            }
            else
            {
                SetStatus("Finish your current mission before starting another.");
            }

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
                    ? "No active mission"
                    : (active.title ?? active.missionId) + "\n" +
                      (active.description ?? string.Empty);
            }

            if (objectiveText != null)
            {
                objectiveText.text = missionManager.GetCurrentObjectiveText() +
                    "\n\n" + missionManager.GetProgressText();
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