using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Lightweight CharacterController movement driven by the Android virtual joystick.
    /// Attach only to the local player, never to remote player prefabs.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class MobileThirdPersonController : MonoBehaviour
    {
        [SerializeField] private VirtualJoystick joystick;
        [SerializeField] private Transform cameraTransform;
        [SerializeField, Min(0.5f)] private float moveSpeed = 4.2f;
        [SerializeField, Min(1f)] private float rotationSharpness = 14f;
        [SerializeField] private float gravity = -22f;
        [SerializeField] private Animator animator;
        [SerializeField] private string speedParameter = "MoveSpeed";
        [SerializeField] private string groundedParameter = "IsGrounded";

        private CharacterController characterController;
        private float verticalSpeed;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }

        public void SetJoystick(VirtualJoystick value)
        {
            joystick = value;
        }

        public void SetCamera(Transform value)
        {
            cameraTransform = value;
        }

        private void Update()
        {
            var input = joystick != null ? joystick.Value : Vector2.zero;

#if UNITY_EDITOR || UNITY_STANDALONE
            input = Vector2.ClampMagnitude(
                input + new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")),
                1f);
#endif

            var forward = cameraTransform != null
                ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized
                : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

            var right = cameraTransform != null
                ? Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized
                : Vector3.Cross(Vector3.up, forward).normalized;

            var moveDirection = (forward * input.y) + (right * input.x);
            if (moveDirection.sqrMagnitude > 1f)
            {
                moveDirection.Normalize();
            }

            if (moveDirection.sqrMagnitude > 0.0025f)
            {
                var targetRotation = Quaternion.LookRotation(moveDirection, Vector3.up);
                var blend = 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    blend);
            }

            if (characterController.isGrounded && verticalSpeed < 0f)
            {
                verticalSpeed = -2f;
            }
            else
            {
                verticalSpeed += gravity * Time.deltaTime;
            }

            var velocity = moveDirection * moveSpeed;
            velocity.y = verticalSpeed;
            characterController.Move(velocity * Time.deltaTime);

            UpdateAnimator(moveDirection.magnitude);
        }

        private void UpdateAnimator(float horizontalSpeed)
        {
            if (animator == null)
            {
                return;
            }

            if (HasParameter(speedParameter, AnimatorControllerParameterType.Float))
            {
                animator.SetFloat(speedParameter, horizontalSpeed, 0.12f, Time.deltaTime);
            }

            if (HasParameter(groundedParameter, AnimatorControllerParameterType.Bool))
            {
                animator.SetBool(groundedParameter, characterController.isGrounded);
            }
        }

        private bool HasParameter(string parameterName, AnimatorControllerParameterType type)
        {
            if (string.IsNullOrEmpty(parameterName))
            {
                return false;
            }

            foreach (var parameter in animator.parameters)
            {
                if (parameter.name == parameterName && parameter.type == type)
                {
                    return true;
                }
            }

            return false;
        }
    }
}