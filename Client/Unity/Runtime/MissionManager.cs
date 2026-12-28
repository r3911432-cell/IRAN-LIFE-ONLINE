using System;
using System.Collections.Generic;
using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    [Serializable]
    public sealed class MissionObjectiveDefinition
    {
        [Tooltip("Stable ID used by the matching MissionObjectiveTrigger.")]
        public string objectiveId;

        [TextArea(2, 4)]
        public string description;
    }

    [Serializable]
    public sealed class MissionDefinition
    {
        [Tooltip("Stable mission ID. Do not reuse it for another mission.")]
        public string missionId;

        public string title;

        [TextArea(2, 5)]
        public string description;

        public MissionObjectiveDefinition[] objectives;
    }

    /// <summary>
    /// Local prototype mission state. Mission definitions are configured in the Inspector.
    /// Progress is currently local to this running client and is not server-persisted.
    /// </summary>
    public sealed class MissionManager : MonoBehaviour
    {
        [SerializeField] private MissionDefinition[] missions;

        public static MissionManager Instance { get; private set; }

        public event Action StateChanged;

        public MissionDefinition[] Missions => missions ?? Array.Empty<MissionDefinition>();
        public bool HasActiveMission => activeMissionIndex >= 0;
        public bool IsActiveMissionCompleted =>
            HasActiveMission &&
            completedObjectives != null &&
            completedObjectives.Length > 0 &&
            CompletedObjectiveCount == completedObjectives.Length;

        public MissionDefinition ActiveMission =>
            HasActiveMission && activeMissionIndex < Missions.Length
                ? Missions[activeMissionIndex]
                : null;

        public int CompletedObjectiveCount
        {
            get
            {
                if (completedObjectives == null)
                {
                    return 0;
                }

                var count = 0;
                for (var i = 0; i < completedObjectives.Length; i++)
                {
                    if (completedObjectives[i])
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int ObjectiveCount
        {
            get
            {
                var mission = ActiveMission;
                return mission != null && mission.objectives != null
                    ? mission.objectives.Length
                    : 0;
            }
        }

        private int activeMissionIndex = -1;
        private bool[] completedObjectives;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError(
                    "Only one MissionManager may be active in a scene.",
                    this);
                enabled = false;
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public bool TryStartMission(string missionId)
        {
            if (string.IsNullOrWhiteSpace(missionId))
            {
                return false;
            }

            var index = FindMissionIndex(missionId);
            if (index < 0)
            {
                return false;
            }

            if (activeMissionIndex == index)
            {
                return true;
            }

            // Do not silently discard unfinished progress when switching missions.
            if (HasActiveMission && !IsActiveMissionCompleted)
            {
                return false;
            }

            var definition = missions[index];
            if (!HasValidObjectives(definition))
            {
                Debug.LogWarning(
                    "Mission '" + definition.missionId +
                    "' needs at least one objective with a unique, non-empty objectiveId.",
                    this);
                return false;
            }

            activeMissionIndex = index;
            completedObjectives = new bool[definition.objectives.Length];
            StateChanged?.Invoke();
            return true;
        }

        public bool TryCompleteObjective(string missionId, string objectiveId)
        {
            var mission = ActiveMission;
            if (mission == null ||
                !string.Equals(mission.missionId, missionId, StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(objectiveId) ||
                completedObjectives == null)
            {
                return false;
            }

            // Objectives are intentionally sequential. A later checkpoint cannot
            // skip an earlier objective in the mission.
            for (var i = 0; i < mission.objectives.Length; i++)
            {
                if (completedObjectives[i])
                {
                    continue;
                }

                if (!string.Equals(
                        mission.objectives[i].objectiveId,
                        objectiveId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                completedObjectives[i] = true;
                StateChanged?.Invoke();
                return true;
            }

            return false;
        }

        public string GetCurrentObjectiveText()
        {
            var mission = ActiveMission;
            if (mission == null)
            {
                return "Choose a mission to get started.";
            }

            if (IsActiveMissionCompleted)
            {
                return "Mission completed!";
            }

            for (var i = 0; i < mission.objectives.Length; i++)
            {
                if (!completedObjectives[i])
                {
                    return mission.objectives[i].description ?? "Complete the next objective.";
                }
            }

            return "Mission completed!";
        }

        public string GetProgressText()
        {
            if (ActiveMission == null)
            {
                return "NO ACTIVE MISSION";
            }

            return IsActiveMissionCompleted
                ? "COMPLETED"
                : CompletedObjectiveCount + " / " + ObjectiveCount + " OBJECTIVES";
        }

        private bool HasValidObjectives(MissionDefinition definition)
        {
            if (definition == null ||
                definition.objectives == null ||
                definition.objectives.Length == 0)
            {
                return false;
            }

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var objective in definition.objectives)
            {
                if (objective == null ||
                    string.IsNullOrWhiteSpace(objective.objectiveId) ||
                    !ids.Add(objective.objectiveId.Trim()))
                {
                    return false;
                }
            }

            return true;
        }

        private int FindMissionIndex(string missionId)
        {
            for (var i = 0; i < Missions.Length; i++)
            {
                var mission = Missions[i];
                if (mission != null &&
                    string.Equals(mission.missionId, missionId, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}