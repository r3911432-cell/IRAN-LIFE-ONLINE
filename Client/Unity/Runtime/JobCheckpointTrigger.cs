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
            if (requestPending || completedForCurrentRun || other == null)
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

            if (message.type == "careerState" && message.career != null)
            {
                var submittedByThisCheckpoint = requestPending;
                requestPending = false;

                if (message.jobCompleted && submittedByThisCheckpoint)
                {
                    completedForCurrentRun = true;
                }
                else if (string.Equals(
                             message.career.activeJobId,
                             jobId,
                             StringComparison.OrdinalIgnoreCase))
                {
                    completedForCurrentRun = !string.Equals(
                        message.career.nextObjectiveId,
                        objectiveId,
                        StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    completedForCurrentRun = false;
                }
            }
            else if (message.type == "error" &&
                     (message.code == "job_travel_time" ||
                      message.code == "job_checkpoint_not_reached" ||
                      message.code == "wrong_job_objective" ||
                      message.code == "no_active_job"))
            {
                requestPending = false;
            }
        }
    }
}