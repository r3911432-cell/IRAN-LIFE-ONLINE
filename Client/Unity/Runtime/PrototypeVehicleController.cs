using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Simple arcade Rigidbody vehicle controller for the greybox prototype.
    /// Input is local-only for now; network vehicle ownership/synchronization is a later step.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PrototypeVehicleController : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float acceleration = 18f;
        [SerializeField, Min(1f)] private float reverseAcceleration = 10f;
        [SerializeField, Min(1f)] private float maxSpeed = 16f;
        [SerializeField, Min(1f)] private float turnSpeed = 85f;
        [SerializeField, Range(0f, 1f)] private float steeringAtLowSpeed = 0.35f;

        private Rigidbody body;
        private float throttle;
        private float steering;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.centerOfMass = new Vector3(0f, -0.35f, 0f);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezeRotationX |
                              RigidbodyConstraints.FreezeRotationZ;
        }

        private void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            throttle = Input.GetAxisRaw("Vertical");
            steering = Input.GetAxisRaw("Horizontal");
#else
            throttle = 0f;
            steering = 0f;
#endif
        }

        private void FixedUpdate()
        {
            var forwardSpeed = Vector3.Dot(body.velocity, transform.forward);
            if (throttle > 0f && forwardSpeed < maxSpeed)
                body.AddForce(transform.forward * throttle * acceleration, ForceMode.Acceleration);
            else if (throttle < 0f && forwardSpeed > -maxSpeed * 0.45f)
                body.AddForce(transform.forward * throttle * reverseAcceleration, ForceMode.Acceleration);

            var speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 4f);
            var direction = forwardSpeed >= 0f ? 1f : -1f;
            var yaw = steering * turnSpeed * Mathf.Lerp(steeringAtLowSpeed, 1f, speedFactor)
                      * direction * Time.fixedDeltaTime;
            body.MoveRotation(body.rotation * Quaternion.Euler(0f, yaw, 0f));

            var lateral = Vector3.Project(body.velocity, transform.right);
            body.AddForce(-lateral * 2.2f, ForceMode.Acceleration);
        }
    }
}