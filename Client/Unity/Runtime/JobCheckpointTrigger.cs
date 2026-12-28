using System;
using System.Threading.Tasks;
using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// A route checkpoint that asks the server to complete the currently expected job objective.
    /// Place it at the matching objective coordinates documented in MISSIONS_AND_OBJECTIVES/JOBS docs.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class JobCheckpointTrigger : MonoBehaviour
    {
        [SerializeField] private string jobId;
        [SerializeField] private string objectiveId;
        [SerializeField, Min(1f)] private float triggerRadius = 9f;
        [SerializeField] private IranLifeOnlineClient client;

        private bool requestPending;
        private bool completedForCurrentRun;
        private string observedActiveJobId;
        private float nextAttemptAt;

        public void Configure(
            IranLifeOnlineClient networkClient,
            string routeId,
            string checkpointId,
            float radius)
        {
            client = networkClient;
            jobId = routeId;
            objectiveId = checkpointId;
            triggerRadius = Mathf.Max(1f, radius);
            var sphere = GetComponent<SphereCollider>();
            if (sphere != null)
            {
                sphere.isTrigger = true;
                sphere.radius = triggerRadius;
            }
        }

        private void Awake()
        {
            var trigger = GetComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = triggerRadius;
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
            TrySubmitCheckpoint(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TrySubmitCheckpoint(other);
        }

        private void TrySubmitCheckpoint(Collider other)
        {
            if (requestPending || completedForCurrentRun ||
                other == null || Time.unscaledTime < nextAttemptAt)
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

            if (client == null || !client.IsConnected ||
                client.CurrentCareer == null ||
                !string.Equals(
                    client.CurrentCareer.activeJobId,
                    jobId,
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(
                    client.CurrentCareer.nextObjectiveId,
                    objectiveId,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            nextAttemptAt = Time.unscaledTime + 0.75f;
            _ = SubmitCheckpointAsync();
        }

        private async Task SubmitCheckpointAsync()
        {
            requestPending = true;
            try
            {
                await client.CompleteJobObjectiveAsync(objectiveId);
            }
            catch (Exception exception)
            {
                requestPending = false;
                Debug.LogWarning(
                    "Could not submit job checkpoint: " + exception.Message,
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
                // A failed checkpoint must not lock this marker forever. OnTriggerStay
                // retries after a short cooldown while the player remains nearby.
                requestPending = false;
                nextAttemptAt = Time.unscaledTime + 0.75f;
                Debug.LogWarning(
                    "Job checkpoint was not accepted: " + message.message,
                    this);
                return;
            }

            if (message.type != "careerState" || message.career == null)
            {
                return;
            }

            var activeJobId = message.career.activeJobId;
            if (!string.Equals(
                    observedActiveJobId,
                    activeJobId,
                    StringComparison.OrdinalIgnoreCase))
            {
                observedActiveJobId = activeJobId;
                if (!requestPending)
                {
                    completedForCurrentRun = false;
                }
            }

            // Other checkpoint objects also receive careerState messages. They
            // must not mark themselves complete merely because another checkpoint
            // is currently expected by the server.
            if (!requestPending)
            {
                return;
            }

            requestPending = false;
            completedForCurrentRun =
                message.jobCompleted ||
                (string.Equals(activeJobId, jobId, StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(
                     message.career.nextObjectiveId,
                     objectiveId,
                     StringComparison.OrdinalIgnoreCase));
        }
    }
}