using System;
using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Sends the configured group-job checkpoint when the local player or their
    /// locally driven vehicle enters this trigger. Place one trigger per route stop.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class GroupJobCheckpointTrigger : MonoBehaviour
    {
        [SerializeField] private string objectiveId;
        [SerializeField, Min(1f)] private float triggerRadius = 9f;
        [SerializeField] private IranLifeOnlineClient client;

        private bool requestPending;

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
        }

        private async void OnTriggerEnter(Collider other)
        {
            if (requestPending || string.IsNullOrWhiteSpace(objectiveId) ||
                client == null || !client.IsConnected)
            {
                return;
            }

            var localCharacter = other.GetComponentInParent<MobileThirdPersonController>();
            var vehicle = other.GetComponentInParent<PrototypeVehicleController>();
            var isLocalVehicle = vehicle != null && vehicle.HasDriver;
            if (localCharacter == null && !isLocalVehicle)
            {
                return;
            }

            requestPending = true;
            try
            {
                await client.CompleteGroupJobObjectiveAsync(objectiveId);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Group checkpoint request failed: " + exception.Message);
                requestPending = false;
            }
        }
    }
}
