using System;
using System.Collections.Generic;
using System.Threading.Tasks;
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
        [Tooltip("Stable mission ID. It must match the server-owned mission catalogue.")]
        public string missionId;

        public string title;

        [TextArea(2, 5)]
        public string description;

        public MissionObjectiveDefinition[] objectives;
    }

    /// <summary>
    /// Mission board view. In a connected game the server owns mission acceptance,
    /// ordered objective progress, rewards and persistence. Inspector definitions
    /// provide matching local display labels and checkpoint triggers.
    /// </summary>
    public sealed class MissionManager : MonoBehaviour
    {
        [SerializeField] private MissionDefinition[] missions;
        [SerializeField] private IranLifeOnlineClient client;

        public static MissionManager Instance { get; private set; }

        public event Action StateChanged;

        public MissionDefinition[] Missions => missions ?? Array.Empty<MissionDefinition>();
        public bool IsServerBacked => client != null && client.IsConnected;
        public bool HasActiveMission => IsServerBacked && serverMission != null
            ? !string.IsNullOrWhiteSpace(serverMission.activeMissionId)
            : activeMissionIndex >= 0 && !IsActiveMissionCompleted;

        public bool IsActiveMissionCompleted =>
            completedObjectives != null &&
            completedObjectives.Length > 0 &&
            CompletedObjectiveCount == completedObjectives.Length;

        public MissionDefinition ActiveMission =>
            activeMissionIndex >= 0 && activeMissionIndex < Missions.Length
                ? Missions[activeMissionIndex]
                : null;

        public string LastServerNotice { get; private set; }
        public int LastRewardPaid { get; private set; }
        public bool RequestPending => serverRequestPending;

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
        private MissionStateDto serverMission;
        private bool serverRequestPending;

        public void Configure(IranLifeOnlineClient networkClient, MissionDefinition[] definitions)
        {
            client = networkClient;
            missions = definitions ?? Array.Empty<MissionDefinition>();
        }

        public bool IsCurrentObjective(string missionId, string objectiveId)
        {
            if (!HasActiveMission || RequestPending ||
                !string.Equals(
                    ActiveMission != null ? ActiveMission.missionId : null,
                    missionId,
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (IsServerBacked)
            {
                return serverMission != null &&
                    string.Equals(
                        serverMission.nextObjectiveId,
                        objectiveId,
                        StringComparison.OrdinalIgnoreCase);
            }

            if (ActiveMission == null || completedObjectives == null)
            {
                return false;
            }

            for (var i = 0; i < ActiveMission.objectives.Length; i++)
            {
                if (!completedObjectives[i])
                {
                    return string.Equals(
                        ActiveMission.objectives[i].objectiveId,
                        objectiveId,
                        StringComparison.OrdinalIgnoreCase);
                }
            }

            return false;
        }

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

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            if (client != null)
            {
                client.ServerMessageReceived += HandleServerMessage;
                client.Error += HandleClientError;

                if (client.CurrentMission != null)
                {
                    serverMission = client.CurrentMission;
                    ApplyServerMissionState();
                }
                else if (client.IsConnected)
                {
                    _ = client.SyncMissionStateAsync();
                }
            }

            StateChanged?.Invoke();
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
                client.Error -= HandleClientError;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null || message.type != "missionState" || message.mission == null)
            {
                return;
            }

            serverMission = message.mission;
            serverRequestPending = false;
            LastServerNotice = message.notice;
            LastRewardPaid = message.rewardPaid;
            ApplyServerMissionState();
            StateChanged?.Invoke();
        }

        private void HandleClientError(string error)
        {
            if (!serverRequestPending)
            {
                return;
            }

            serverRequestPending = false;
            LastServerNotice = string.IsNullOrWhiteSpace(error)
                ? "The mission request was rejected."
                : error;
            StateChanged?.Invoke();
        }

        private void ApplyServerMissionState()
        {
            var displayMissionId = !string.IsNullOrWhiteSpace(serverMission.activeMissionId)
                ? serverMission.activeMissionId
                : serverMission.lastCompletedMissionId;

            activeMissionIndex = FindMissionIndex(displayMissionId);
            if (activeMissionIndex < 0 ||
                !HasValidObjectives(Missions[activeMissionIndex]))
            {
                activeMissionIndex = -1;
                completedObjectives = null;
                return;
            }

            var definition = Missions[activeMissionIndex];
            completedObjectives = new bool[definition.objectives.Length];
            var completedCount = string.IsNullOrWhiteSpace(serverMission.activeMissionId)
                ? definition.objectives.Length
                : Mathf.Clamp(serverMission.nextObjectiveIndex, 0, definition.objectives.Length);

            for (var i = 0; i < completedCount; i++)
            {
                completedObjectives[i] = true;
            }
        }

        public bool IsMissionCompleted(string missionId)
        {
            if (serverMission != null && serverMission.completedMissionIds != null)
            {
                foreach (var completedId in serverMission.completedMissionIds)
                {
                    if (string.Equals(completedId, missionId, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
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

            var definition = Missions[index];
            if (!HasValidObjectives(definition))
            {
                Debug.LogWarning(
                    "Mission '" + definition.missionId +
                    "' needs at least one objective with a unique, non-empty objectiveId.",
                    this);
                return false;
            }

            if (IsServerBacked)
            {
                if (serverRequestPending || IsMissionCompleted(missionId))
                {
                    return false;
                }

                if (HasActiveMission &&
                    !string.Equals(
                        serverMission.activeMissionId,
                        missionId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                serverRequestPending = true;
                LastServerNotice = "Sending mission request to the game server...";
                _ = SendMissionRequestAsync(client.StartMissionAsync(missionId));
                StateChanged?.Invoke();
                return true;
            }

            if (activeMissionIndex == index)
            {
                return true;
            }

            // Do not silently discard unfinished offline prototype progress.
            if (HasActiveMission && !IsActiveMissionCompleted)
            {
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

            if (IsServerBacked)
            {
                if (serverRequestPending ||
                    !string.Equals(
                        serverMission.activeMissionId,
                        missionId,
                        StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(
                        serverMission.nextObjectiveId,
                        objectiveId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                serverRequestPending = true;
                LastServerNotice = "Checkpoint reached. Verifying with the game server...";
                _ = SendMissionRequestAsync(client.CompleteMissionObjectiveAsync(objectiveId));
                StateChanged?.Invoke();
                return true;
            }

            // Offline fallback is useful for editor scene layout work. Online state
            // always waits for the server response before advancing the HUD.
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

        public bool TryCancelMission()
        {
            if (IsServerBacked)
            {
                if (serverRequestPending || !HasActiveMission)
                {
                    return false;
                }

                serverRequestPending = true;
                LastServerNotice = "Cancelling mission...";
                _ = SendMissionRequestAsync(client.CancelActiveMissionAsync());
                StateChanged?.Invoke();
                return true;
            }

            if (!HasActiveMission || IsActiveMissionCompleted)
            {
                return false;
            }

            activeMissionIndex = -1;
            completedObjectives = null;
            StateChanged?.Invoke();
            return true;
        }

        private async Task SendMissionRequestAsync(Task request)
        {
            try
            {
                await request;
            }
            catch (Exception exception)
            {
                serverRequestPending = false;
                LastServerNotice = exception.Message;
                StateChanged?.Invoke();
            }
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
