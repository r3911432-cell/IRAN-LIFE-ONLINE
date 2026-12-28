using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Completes one configured objective when the local player reaches this trigger volume.
    /// Attach to a checkpoint/interact volume, not to the mission HUD.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class MissionObjectiveTrigger : MonoBehaviour
    {
        [SerializeField] private string missionId;
        [SerializeField] private string objectiveId;

        private Collider triggerCollider;
        private float nextAttemptAt;

        public void Configure(string configuredMissionId, string configuredObjectiveId, float radius)
        {
            missionId = configuredMissionId;
            objectiveId = configuredObjectiveId;
            var sphere = GetComponent<SphereCollider>();
            if (sphere != null)
            {
                sphere.isTrigger = true;
                sphere.radius = Mathf.Max(1f, radius);
            }
        }

        private void Awake()
        {
            triggerCollider = GetComponent<Collider>();
            if (triggerCollider != null && !triggerCollider.isTrigger)
            {
                triggerCollider.isTrigger = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TrySubmitObjective(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TrySubmitObjective(other);
        }

        private void TrySubmitObjective(Collider other)
        {
            if (other == null || Time.unscaledTime < nextAttemptAt)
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

            var manager = MissionManager.Instance;
            if (manager == null || !manager.IsCurrentObjective(missionId, objectiveId))
            {
                return;
            }

            nextAttemptAt = Time.unscaledTime + 1f;
            manager.TryCompleteObjective(missionId, objectiveId);
        }
    }
}