using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Builds the left-side touch joystick at runtime and wires it to local movement.
    /// Add this to a scene bootstrap object and assign the local player controller.
    /// </summary>
    public sealed class MobileTouchHud : MonoBehaviour
    {
        [SerializeField] private MobileThirdPersonController localPlayerController;
        [SerializeField] private float joystickSize = 270f;

        private void Start()
        {
            if (localPlayerController == null)
            {
                localPlayerController = FindObjectOfType<MobileThirdPersonController>();
            }

            var canvas = MobileUiFactory.EnsureCanvas();
            var root = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Movement Joystick",
                new Vector2(joystickSize, joystickSize),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(64f, 64f),
                new Color(0.06f, 0.09f, 0.12f, 0.35f));

            var handleObject = new GameObject(
                "Joystick Handle",
                typeof(RectTransform),
                typeof(Image));
            handleObject.transform.SetParent(root, false);

            var handleRect = handleObject.GetComponent<RectTransform>();
            handleRect.anchorMin = new Vector2(0.5f, 0.5f);
            handleRect.anchorMax = new Vector2(0.5f, 0.5f);
            handleRect.pivot = new Vector2(0.5f, 0.5f);
            handleRect.sizeDelta = new Vector2(joystickSize * 0.34f, joystickSize * 0.34f);
            handleObject.GetComponent<Image>().color = new Color(0.84f, 0.9f, 0.94f, 0.72f);

            var joystick = root.gameObject.AddComponent<VirtualJoystick>();
            joystick.SetHandle(handleRect);

            if (localPlayerController != null)
            {
                localPlayerController.SetJoystick(joystick);
            }
            else
            {
                Debug.LogWarning(
                    "MobileTouchHud: assign the local MobileThirdPersonController.",
                    this);
            }
        }
    }
}