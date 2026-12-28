using System;
using System.Threading.Tasks;
using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Auto-submits one driving-school checkpoint when the local player walks
    /// into its trigger. Add one trigger for every server catalogue checkpoint.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class DrivingTestCheckpointTrigger : MonoBehaviour
    {
        [SerializeField] private string objectiveId;
        [SerializeField, Min(1f)] private float triggerRadius = 8f;
        [SerializeField] private IranLifeOnlineClient client;

        private bool requestPending;
        private bool completed;
        private float nextAttemptAt;

        public void Configure(IranLifeOnlineClient networkClient, string checkpointId, float radius)
        {
            client = networkClient;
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
            TrySubmit(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TrySubmit(other);
        }

        private void TrySubmit(Collider other)
        {
            if (requestPending || completed || other == null ||
                Time.unscaledTime < nextAttemptAt ||
                other.GetComponentInParent<MobileThirdPersonController>() == null ||
                client == null || !client.IsConnected ||
                string.IsNullOrWhiteSpace(objectiveId))
            {
                return;
            }

            var license = client.CurrentDriverLicense;
            if (license == null || !license.testInProgress ||
                !string.Equals(
                    license.nextObjectiveId,
                    objectiveId,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            nextAttemptAt = Time.unscaledTime + 0.8f;
            _ = SubmitAsync();
        }

        private async Task SubmitAsync()
        {
            requestPending = true;
            try
            {
                await client.SendLicenseActionAsync("complete", objectiveId);
            }
            catch (Exception exception)
            {
                requestPending = false;
                nextAttemptAt = Time.unscaledTime + 0.8f;
                Debug.LogWarning("Driving-test checkpoint was not submitted: " + exception.Message, this);
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            if (message.type == "licenseState" && message.driverLicense != null && requestPending)
            {
                requestPending = false;
                completed = message.driverLicense.hasDriverLicense ||
                    !string.Equals(
                        message.driverLicense.nextObjectiveId,
                        objectiveId,
                        StringComparison.OrdinalIgnoreCase);
            }
            else if (message.type == "error" && requestPending)
            {
                requestPending = false;
                nextAttemptAt = Time.unscaledTime + 0.8f;
            }
        }
    }
}
