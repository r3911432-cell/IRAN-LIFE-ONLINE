using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Smoothly displays a vehicle owned and driven by another online player.
    /// Remote instances are visual-only; they do not simulate driving physics.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RemoteOwnedVehicleView : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float positionSharpness = 12f;
        [SerializeField, Min(1f)] private float rotationSharpness = 14f;

        private Vector3 targetPosition;
        private Quaternion targetRotation;
        private float targetSpeedKph;

        public float TargetSpeedKph => targetSpeedKph;

        public void Initialize(VehicleStateDto state)
        {
            ApplyState(state, true);
        }

        public void ApplyState(VehicleStateDto state, bool snap = false)
        {
            if (state == null)
            {
                return;
            }

            targetPosition = new Vector3(state.x, state.y, state.z);
            targetRotation = Quaternion.Euler(0f, state.heading, 0f);
            targetSpeedKph = Mathf.Max(0f, state.speedKph);

            if (snap)
            {
                transform.SetPositionAndRotation(targetPosition, targetRotation);
            }
        }

        private void Update()
        {
            var positionFactor = 1f - Mathf.Exp(-positionSharpness * Time.unscaledDeltaTime);
            var rotationFactor = 1f - Mathf.Exp(-rotationSharpness * Time.unscaledDeltaTime);

            transform.position = Vector3.Lerp(
                transform.position,
                targetPosition,
                positionFactor);

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                rotationFactor);
        }
    }
}
