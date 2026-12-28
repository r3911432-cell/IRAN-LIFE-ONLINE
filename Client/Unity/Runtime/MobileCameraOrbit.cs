using UnityEngine;
using UnityEngine.EventSystems;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Third-person follow camera. Drag the right side of the Android screen to look around.
    /// Touches over UI controls are ignored so buttons and the movement joystick still work.
    /// </summary>
    public sealed class MobileCameraOrbit : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Min(0.1f)] private float distance = 5.2f;
        [SerializeField, Min(0f)] private float targetHeight = 1.55f;
        [SerializeField, Range(-20f, 20f)] private float pitch = 8f;
        [SerializeField] private float minPitch = -25f;
        [SerializeField] private float maxPitch = 65f;
        [SerializeField, Min(0.01f)] private float touchSensitivity = 0.16f;
        [SerializeField, Min(0.1f)] private float followSharpness = 16f;
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField, Min(0.05f)] private float collisionRadius = 0.2f;

        private int activeFingerId = -1;
        private float yaw;

        private void Start()
        {
            if (target != null)
            {
                yaw = target.eulerAngles.y;
            }
        }

        public void SetTarget(Transform value)
        {
            target = value;
            if (target != null)
            {
                yaw = target.eulerAngles.y;
            }
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            ReadLookInput();

            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            var focus = target.position + Vector3.up * targetHeight;
            var desiredPosition = focus - (rotation * Vector3.forward * distance);

            var direction = desiredPosition - focus;
            if (Physics.SphereCast(
                    focus,
                    collisionRadius,
                    direction.normalized,
                    out var hit,
                    direction.magnitude,
                    collisionMask,
                    QueryTriggerInteraction.Ignore))
            {
                desiredPosition = focus + direction.normalized *
                    Mathf.Max(0.25f, hit.distance - collisionRadius);
            }

            var blend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPosition, blend);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, blend);
        }

        private void ReadLookInput()
        {
            for (var i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);

                if (touch.phase == TouchPhase.Began)
                {
                    if (touch.position.x >= Screen.width * 0.42f &&
                        !IsPointerOverUi(touch.fingerId))
                    {
                        activeFingerId = touch.fingerId;
                    }
                }
                else if (touch.fingerId == activeFingerId)
                {
                    if (touch.phase == TouchPhase.Moved)
                    {
                        ApplyLookDelta(touch.deltaPosition);
                    }
                    else if (touch.phase == TouchPhase.Ended ||
                             touch.phase == TouchPhase.Canceled)
                    {
                        activeFingerId = -1;
                    }
                }
            }

#if UNITY_EDITOR || UNITY_STANDALONE
            if (Input.GetMouseButtonDown(0) && !IsPointerOverUi(-1))
            {
                activeFingerId = -2;
            }
            else if (activeFingerId == -2 && Input.GetMouseButton(0))
            {
                ApplyLookDelta(new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 20f);
            }
            else if (activeFingerId == -2 && Input.GetMouseButtonUp(0))
            {
                activeFingerId = -1;
            }
#endif
        }

        private void ApplyLookDelta(Vector2 delta)
        {
            yaw += delta.x * touchSensitivity;
            pitch = Mathf.Clamp(
                pitch - (delta.y * touchSensitivity),
                minPitch,
                maxPitch);
        }

        private static bool IsPointerOverUi(int fingerId)
        {
            return EventSystem.current != null &&
                   EventSystem.current.IsPointerOverGameObject(fingerId);
        }
    }
}