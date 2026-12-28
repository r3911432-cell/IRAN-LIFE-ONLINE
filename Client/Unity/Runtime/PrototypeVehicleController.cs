using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Local arcade Rigidbody vehicle controller. A driver must claim the vehicle before input is accepted.
    /// Use a complete original or properly licensed 3D vehicle prefab with colliders and seat anchors.
    /// Vehicle movement is synchronized for the prototype, but is still client-reported and not server-authoritative.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PrototypeVehicleController : MonoBehaviour
    {
        [Header("Vehicle identity")]
        [SerializeField] private string networkVehicleId = "vehicle_01";

        [Header("Vehicle anchors")]
        [SerializeField] private Transform entryPoint;
        [SerializeField] private Transform driverSeat;
        [SerializeField] private Transform exitPoint;

        [Header("Driving")]
        [SerializeField, Min(1f)] private float acceleration = 18f;
        [SerializeField, Min(1f)] private float reverseAcceleration = 10f;
        [SerializeField, Min(1f)] private float maxSpeed = 16f;
        [SerializeField, Min(1f)] private float turnSpeed = 85f;
        [SerializeField, Range(0f, 1f)] private float steeringAtLowSpeed = 0.35f;
        [SerializeField, Min(0f)] private float brakingAcceleration = 7.5f;
        [SerializeField, Min(0f)] private float lateralGrip = 2.2f;

        private Rigidbody body;
        private bool hasDriver;
        private float mobileThrottle;
        private float mobileSteering;
        private float mobileBrake;
        private float throttle;
        private float steering;
        private float brake;

        public bool HasDriver => hasDriver;
        public string NetworkVehicleId => networkVehicleId;

        public void SetNetworkIdentity(string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                networkVehicleId = value;
            }
        }

        public void ConfigureAnchors(
            Transform entry,
            Transform seat,
            Transform exit)
        {
            entryPoint = entry;
            driverSeat = seat;
            exitPoint = exit;
        }
        public float SpeedKph => body != null ? body.velocity.magnitude * 3.6f : 0f;
        public float ForwardSpeed => body != null
            ? Vector3.Dot(body.velocity, transform.forward)
            : 0f;
        public string GearLabel
        {
            get
            {
                if (ForwardSpeed < -0.5f || throttle < -0.1f)
                    return "R";
                if (Mathf.Abs(ForwardSpeed) < 0.5f && throttle < 0.1f)
                    return "N";
                return "D";
            }
        }

        public Transform EntryPoint => entryPoint != null ? entryPoint : transform;
        public Transform DriverSeat => driverSeat != null ? driverSeat : transform;
        public Vector3 ExitPosition => exitPoint != null
            ? exitPoint.position
            : transform.position + transform.right * 2.5f + Vector3.up * 0.15f;
        public Quaternion ExitRotation => exitPoint != null
            ? exitPoint.rotation
            : Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.centerOfMass = new Vector3(0f, -0.35f, 0f);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints |= RigidbodyConstraints.FreezeRotationX |
                                RigidbodyConstraints.FreezeRotationZ;

            if (string.IsNullOrWhiteSpace(networkVehicleId))
            {
                networkVehicleId = "vehicle_" + GetInstanceID();
                Debug.LogWarning(
                    "Vehicle has no stable Network Vehicle ID. Assign a unique ID in the prefab before multiplayer replication.",
                    this);
            }
        }

        public bool TryClaimDriver()
        {
            if (hasDriver)
            {
                return false;
            }

            hasDriver = true;
            SetMobileInput(0f, 0f, 0f);
            return true;
        }

        public void ReleaseDriver()
        {
            hasDriver = false;
            SetMobileInput(0f, 0f, 0f);
            throttle = 0f;
            steering = 0f;
            brake = 0f;
        }

        /// <summary>
        /// Supplies hold-button input from the Android vehicle HUD.
        /// Values are clamped so callers cannot request more than full input.
        /// </summary>
        public void SetMobileInput(float throttleValue, float steeringValue, float brakeValue)
        {
            if (!hasDriver)
            {
                return;
            }

            mobileThrottle = Mathf.Clamp(throttleValue, -1f, 1f);
            mobileSteering = Mathf.Clamp(steeringValue, -1f, 1f);
            mobileBrake = Mathf.Clamp01(brakeValue);
        }

        private void Update()
        {
            if (!hasDriver)
            {
                throttle = 0f;
                steering = 0f;
                brake = 0f;
                return;
            }

            var keyboardThrottle = 0f;
            var keyboardSteering = 0f;
#if UNITY_EDITOR || UNITY_STANDALONE
            keyboardThrottle = Input.GetAxisRaw("Vertical");
            keyboardSteering = Input.GetAxisRaw("Horizontal");
#endif
            throttle = Mathf.Clamp(mobileThrottle + keyboardThrottle, -1f, 1f);
            steering = Mathf.Clamp(mobileSteering + keyboardSteering, -1f, 1f);
            brake = mobileBrake;
        }

        private void FixedUpdate()
        {
            if (!hasDriver)
            {
                return;
            }

            var forwardSpeed = Vector3.Dot(body.velocity, transform.forward);

            if (throttle > 0f && forwardSpeed < maxSpeed)
            {
                body.AddForce(
                    transform.forward * throttle * acceleration,
                    ForceMode.Acceleration);
            }
            else if (throttle < 0f && forwardSpeed > -maxSpeed * 0.45f)
            {
                body.AddForce(
                    transform.forward * throttle * reverseAcceleration,
                    ForceMode.Acceleration);
            }

            if (brake > 0f)
            {
                body.AddForce(
                    -body.velocity * brakingAcceleration * brake,
                    ForceMode.Acceleration);
            }

            var speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 4f);
            var direction = forwardSpeed >= 0f ? 1f : -1f;
            var yaw = steering * turnSpeed *
                      Mathf.Lerp(steeringAtLowSpeed, 1f, speedFactor) *
                      direction * Time.fixedDeltaTime;

            body.MoveRotation(body.rotation * Quaternion.Euler(0f, yaw, 0f));

            var lateral = Vector3.Project(body.velocity, transform.right);
            body.AddForce(-lateral * lateralGrip, ForceMode.Acceleration);
        }
    }
}