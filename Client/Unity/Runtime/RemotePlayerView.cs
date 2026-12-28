using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Smoothly presents a remote player and maps network emote IDs to Animator parameters.
    /// The player prefab must contain an Animator Controller with the documented parameters.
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
        [SerializeField] private string clappingTrigger = "Clap";
        [SerializeField] private string cheeringTrigger = "Cheer";
        [SerializeField] private string dancingTrigger = "Dance";
        [SerializeField] private string pointingTrigger = "Point";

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

            ApplyEmote(state.activeEmote ?? "stand");
        }

        public void ApplyMovement(PlayerStateDto state)
        {
            if (state == null || state.playerId != PlayerId)
            {
                return;
            }

            targetPosition = new Vector3(state.x, state.y, state.z);
            targetRotation = Quaternion.Euler(0f, state.heading, 0f);

            // Only persistent poses (currently sitting) are part of player state.
            // One-shot gestures arrive separately as playerEmote events.
            ApplyEmote(state.activeEmote == "sit" ? "sit" : "stand");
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
                    SetSitting(true);
                    break;

                case "stand":
                    SetSitting(false);
                    break;

                case "wave":
                    SetSitting(false);
                    FireTrigger(wavingTrigger);
                    break;

                case "greet":
                    SetSitting(false);
                    FireTrigger(greetingTrigger);
                    break;

                case "clap":
                    SetSitting(false);
                    FireTrigger(clappingTrigger);
                    break;

                case "cheer":
                    SetSitting(false);
                    FireTrigger(cheeringTrigger);
                    break;

                case "dance":
                    SetSitting(false);
                    FireTrigger(dancingTrigger);
                    break;

                case "point":
                    SetSitting(false);
                    FireTrigger(pointingTrigger);
                    break;
            }
        }

        private void SetSitting(bool value)
        {
            if (HasParameter(sittingBool, AnimatorControllerParameterType.Bool))
            {
                animator.SetBool(sittingBool, value);
            }
        }

        private void FireTrigger(string parameterName)
        {
            if (HasParameter(parameterName, AnimatorControllerParameterType.Trigger))
            {
                animator.SetTrigger(parameterName);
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