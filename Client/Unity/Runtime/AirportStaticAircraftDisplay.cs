using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Displays one parked aircraft as airport scenery. This is a static prop:
    /// no takeoff, flight controls, navigation or travel are enabled.
    /// Assign an original or properly licensed aircraft prefab in the Inspector.
    /// </summary>
    public sealed class AirportStaticAircraftDisplay : MonoBehaviour
    {
        [SerializeField] private GameObject aircraftPrefab;
        [SerializeField] private Transform parkingAnchor;
        [SerializeField] private Vector3 localOffset;
        [SerializeField] private Vector3 localEulerAngles;
        [SerializeField] private Vector3 localScale = Vector3.one;

        private GameObject spawnedAircraft;

        private void Start()
        {
            if (aircraftPrefab == null)
            {
                Debug.LogWarning(
                    "Airport aircraft display has no original/licensed prefab assigned.",
                    this);
                return;
            }

            var anchor = parkingAnchor != null ? parkingAnchor : transform;
            spawnedAircraft = Instantiate(
                aircraftPrefab,
                anchor.TransformPoint(localOffset),
                anchor.rotation * Quaternion.Euler(localEulerAngles),
                anchor);

            spawnedAircraft.name = "Airport_Static_Aircraft_Display";
            spawnedAircraft.transform.localScale = Vector3.Scale(
                spawnedAircraft.transform.localScale,
                localScale);

            // The display is scenery only. Freeze any physics components a
            // supplied prefab might contain so it cannot become a drivable/flying object.
            var bodies = spawnedAircraft.GetComponentsInChildren<Rigidbody>(true);
            foreach (var body in bodies)
            {
                body.isKinematic = true;
                body.useGravity = false;
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            var vehicleControllers =
                spawnedAircraft.GetComponentsInChildren<PrototypeVehicleController>(true);
            foreach (var controller in vehicleControllers)
            {
                controller.enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (spawnedAircraft != null)
            {
                Destroy(spawnedAircraft);
                spawnedAircraft = null;
            }
        }
    }
}
