using System;
using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Sends a cooperative-job checkpoint for the local character or their
    /// locally driven vehicle. The trigger re-arms after server rejection and
    /// locks itself once the team has moved past this objective.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class GroupJobCheckpointTrigger : MonoBehaviour
    {
        [SerializeField] private string jobId;
        [SerializeField] private string objectiveId;
        [SerializeField, Min(1f)] private float triggerRadius = 9f;
        [SerializeField] private IranLifeOnlineClient client;

        private bool requestPending;
        private bool completedForCurrentGroup;
        private string currentGroupId;

        private void Awake()
        {
            var sphere = GetComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = Mathf.Max(1f, triggerRadius);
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
            }
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (requestPending || completedForCurrentGroup ||
                other == null || string.IsNullOrWhiteSpace(objectiveId))
            {
                return;
            }

            var localCharacter =
                other.GetComponentInParent<MobileThirdPersonController>() != null;

            var vehicle = other.GetComponentInParent<PrototypeVehicleController>();
            var localDrivenVehicle = vehicle != null && vehicle.HasDriver;

            if (!localCharacter && !localDrivenVehicle)
            {
                return;
            }

            if (client == null || !client.IsConnected)
            {
                return;
            }

            _ = SubmitCheckpointAsync();
        }

        private async System.Threading.Tasks.Task SubmitCheckpointAsync()
        {
            requestPending = true;
            try
            {
                await client.CompleteGroupJobObjectiveAsync(objectiveId);
            }
            catch (Exception exception)
            {
                requestPending = false;
                Debug.LogWarning(
                    "Could not submit group checkpoint: " + exception.Message,
                    this);
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            if (message.type == "error" && requestPending)
            {
                requestPending = false;
                return;
            }

            if (message.type != "groupJobState" ||
                !string.Equals(message.jobId, jobId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!string.IsNullOrEmpty(message.groupId) &&
                !string.Equals(currentGroupId, message.groupId, StringComparison.OrdinalIgnoreCase))
            {
                currentGroupId = message.groupId;
                completedForCurrentGroup = false;
                requestPending = false;
            }

            if (message.completed)
            {
                completedForCurrentGroup = true;
                requestPending = false;
                return;
            }

            if (message.started &&
                !string.Equals(message.objectiveId, objectiveId, StringComparison.OrdinalIgnoreCase))
            {
                completedForCurrentGroup = true;
                requestPending = false;
            }
            else if (message.started &&
                     string.Equals(message.objectiveId, objectiveId, StringComparison.OrdinalIgnoreCase))
            {
                completedForCurrentGroup = false;
            }
        }
    }
}
