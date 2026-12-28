using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Smoothly presents a remote player from authoritative server snapshots.
    /// The visual model and Animator Controller are supplied by the Unity scene.
    /// </summary>
    public sealed class RemotePlayerView : MonoBehaviour
    {
        [Header("Visuals")]
        [SerializeField] private Animator animator;
        [SerializeField] private Text displayNameLabel;

        [Header("Remote interpolation")]
        [SerializeField, Min(0.1f)] private float positionSharpness = 12f;
        [SerializeField, Min(0.1f)] private float rotationSharpness = 14f;

        [Header("Animator parameter names")]
        [SerializeField] private string sittingBool = "IsSitting";
        [SerializeField] private string wavingTrigger = "Wave";
        [SerializeField] private string greetingTrigger = "Greet";

        public string PlayerId { get; private set; }

        private Vector3 targetPosition;
        private Quaternion targetRotation = Quaternion.identity;
        private bool initialized;

        public void Initialize(PlayerStateDto state)
        {
            if (state == null || string.IsNullOrWhiteSpace(state.playerId))
            {
                throw new System.ArgumentException(
                    "A valid player state is required.", nameof(state));
            }

            PlayerId = state.playerId;
            targetPosition = new Vector3(state.x, state.y, state.z);
            targetRotation = Quaternion.Euler(0f, state.heading, 0f);

            transform.SetPositionAndRotation(targetPosition, targetRotation);
            initialized = true;

            if (displayNameLabel != null)
            {
                displayNameLabel.text = state.displayName ?? string.Empty;
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            ApplyEmote(state.activeEmote);
        }

        public void ApplyMovement(PlayerStateDto state)
        {
            if (state == null || state.playerId != PlayerId)
            {
                return;
            }

            targetPosition = new Vector3(state.x, state.y, state.z);
            targetRotation = Quaternion.Euler(0f, state.heading, 0f);

            if (!string.IsNullOrEmpty(state.activeEmote))
            {
                ApplyEmote(state.activeEmote);
            }
            else
            {
                ApplyEmote("stand");
            }
        }

        public void ApplyEmote(string emoteId)
        {
            if (animator == null || string.IsNullOrEmpty(emoteId))
            {
                return;
            }

            switch (emoteId.ToLowerInvariant())
            {
                case "sit":
                    if (!string.IsNullOrEmpty(sittingBool))
                        animator.SetBool(sittingBool, true);
                    break;

                case "stand":
                    if (!string.IsNullOrEmpty(sittingBool))
                        animator.SetBool(sittingBool, false);
                    break;

                case "wave":
                    if (!string.IsNullOrEmpty(sittingBool))
                        animator.SetBool(sittingBool, false);
                    if (!string.IsNullOrEmpty(wavingTrigger))
                        animator.SetTrigger(wavingTrigger);
                    break;

                case "greet":
                    if (!string.IsNullOrEmpty(sittingBool))
                        animator.SetBool(sittingBool, false);
                    if (!string.IsNullOrEmpty(greetingTrigger))
                        animator.SetTrigger(greetingTrigger);
                    break;
            }
        }

        private void Update()
        {
            if (!initialized)
            {
                return;
            }

            var positionBlend = 1f - Mathf.Exp(-positionSharpness * Time.deltaTime);
            var rotationBlend = 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime);

            transform.position = Vector3.Lerp(
                transform.position,
                targetPosition,
                positionBlend);

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                rotationBlend);
        }
    }
}
