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
            if (other == null)
            {
                return;
            }

            // A character checkpoint accepts the local third-person controller.
            // A driving checkpoint accepts the locally occupied prototype vehicle.
            var localCharacter =
                other.GetComponentInParent<MobileThirdPersonController>() != null;

            var vehicle = other.GetComponentInParent<PrototypeVehicleController>();
            var localDrivenVehicle = vehicle != null && vehicle.HasDriver;

            if (!localCharacter && !localDrivenVehicle)
            {
                return;
            }

            var manager = MissionManager.Instance;
            if (manager != null &&
                manager.TryCompleteObjective(missionId, objectiveId))
            {
                Debug.Log(
                    "Mission objective completed: " + missionId + "/" + objectiveId,
                    this);
            }
        }
    }
}