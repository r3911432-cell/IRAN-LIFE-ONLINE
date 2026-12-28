using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Adds nearby enter/exit interaction, hold-to-drive controls and owned-car driving.
    /// The player avatar is attached to the vehicle's DriverSeat anchor while seated.
    /// Owned vehicle transforms are relayed through the prototype server; physics remain client-reported.
    /// </summary>
    public sealed class MobileVehicleInteraction : MonoBehaviour
    {
        [Header("Player references")]
        [SerializeField] private Transform playerRoot;
        [SerializeField] private MobileThirdPersonController playerMovement;
        [SerializeField] private MobileCameraOrbit cameraOrbit;

        [Header("Interaction")]
        [SerializeField, Min(1f)] private float enterRange = 4f;
        [SerializeField, Min(0.1f)] private float scanInterval = 0.4f;

        private IranLifeOnlineClient client;
        private CharacterController characterController;
        private PrototypeVehicleController nearbyVehicle;
        private PrototypeVehicleController currentVehicle;
        private Transform originalParent;
        private bool movementWasEnabled;
        private bool characterControllerWasEnabled;
        private float nextScanTime;

        private bool gasHeld;
        private bool brakeHeld;
        private bool leftHeld;
        private bool rightHeld;

        private Button enterExitButton;
        private Text enterExitLabel;
        private Text speedReadout;
        private Text gearReadout;
        private Text dashboardHint;
        private RectTransform dashboardRoot;
        private MobileHoldButton gasButton;
        private MobileHoldButton brakeButton;
        private MobileHoldButton leftButton;
        private MobileHoldButton rightButton;

        public bool IsDriving => currentVehicle != null;
        private bool HasDriverLicense =>
            client != null && client.CurrentDriverLicense != null &&
            client.CurrentDriverLicense.hasDriverLicense;

        public void Configure(
            Transform localPlayerRoot,
            MobileThirdPersonController movementController,
            MobileCameraOrbit followCamera)
        {
            playerRoot = localPlayerRoot;
            playerMovement = movementController;
            cameraOrbit = followCamera;
        }

        private void Start()
        {
            if (playerRoot == null)
            {
                playerRoot = transform;
            }

            if (playerMovement == null)
            {
                playerMovement = playerRoot.GetComponent<MobileThirdPersonController>();
            }

            characterController = playerRoot.GetComponent<CharacterController>();
            client = FindObjectOfType<IranLifeOnlineClient>();

            if (cameraOrbit == null && Camera.main != null)
            {
                cameraOrbit = Camera.main.GetComponent<MobileCameraOrbit>();
            }

            BuildControls();
            RefreshActionButton();
        }

        private void Update()
        {
            if (IsDriving)
            {
                UpdateDashboard();
                return;
            }

            if (Time.unscaledTime < nextScanTime)
            {
                return;
            }

            nextScanTime = Time.unscaledTime + scanInterval;
            FindNearestVehicle();
            RefreshActionButton();
        }

        private void OnDisable()
        {
            if (currentVehicle != null)
            {
                ExitVehicle();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                ClearDrivingInput();
            }
        }

        private void BuildControls()
        {
            var canvas = MobileUiFactory.EnsureCanvas();

            enterExitButton = MobileUiFactory.CreateButton(
                canvas.transform,
                "Vehicle Enter Exit",
                "ENTER VEHICLE",
                new Vector2(210f, 88f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-72f, 0f),
                ToggleVehicle,
                22);

            enterExitLabel = enterExitButton.GetComponentInChildren<Text>();

            gasButton = CreateHoldButton(
                canvas.transform, "Vehicle Gas", "GAS",
                new Vector2(128f, 94f), new Vector2(-150f, 190f), SetGasHeld);

            brakeButton = CreateHoldButton(
                canvas.transform, "Vehicle Brake", "BRAKE",
                new Vector2(128f, 94f), new Vector2(-150f, 82f), SetBrakeHeld);

            leftButton = CreateHoldButton(
                canvas.transform, "Vehicle Steer Left", "LEFT",
                new Vector2(112f, 94f), new Vector2(-410f, 82f), SetLeftHeld);

            rightButton = CreateHoldButton(
                canvas.transform, "Vehicle Steer Right", "RIGHT",
                new Vector2(112f, 94f), new Vector2(-282f, 82f), SetRightHeld);

            BuildDashboard(canvas.transform);
            SetDrivingControlsVisible(false);
        }

        private void BuildDashboard(Transform parent)
        {
            dashboardRoot = MobileUiFactory.CreatePanel(
                parent,
                "Vehicle Dashboard",
                new Vector2(280f, 148f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-34f, -34f),
                new Color(0.025f, 0.04f, 0.055f, 0.88f));

            MobileUiFactory.CreateText(
                dashboardRoot,
                "Dashboard Title",
                "VEHICLE STATUS",
                16,
                TextAnchor.MiddleCenter,
                new Vector2(244f, 26f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -8f),
                new Color(0.65f, 0.78f, 0.86f, 1f));

            speedReadout = MobileUiFactory.CreateText(
                dashboardRoot,
                "Speed Readout",
                "000 km/h",
                38,
                TextAnchor.MiddleCenter,
                new Vector2(250f, 54f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f),
                Color.white);

            gearReadout = MobileUiFactory.CreateText(
                dashboardRoot,
                "Gear Readout",
                "N  NEUTRAL",
                20,
                TextAnchor.MiddleCenter,
                new Vector2(244f, 30f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 8f),
                new Color(0.48f, 0.88f, 0.72f, 1f));

            dashboardHint = MobileUiFactory.CreateText(
                dashboardRoot,
                "Dashboard Hint",
                "HOLD GAS TO DRIVE",
                12,
                TextAnchor.MiddleCenter,
                new Vector2(244f, 18f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, -10f),
                new Color(0.72f, 0.77f, 0.82f, 0.9f));

            dashboardRoot.gameObject.SetActive(false);
        }

        private void UpdateDashboard()
        {
            if (currentVehicle == null)
            {
                return;
            }

            if (speedReadout != null)
            {
                speedReadout.text =
                    Mathf.RoundToInt(currentVehicle.SpeedKph).ToString("000") + " km/h";
            }

            if (gearReadout != null)
            {
                var gear = currentVehicle.GearLabel;
                var label = gear == "R" ? "REVERSE" : gear == "D" ? "DRIVE" : "NEUTRAL";
                gearReadout.text = gear + "  " + label;
            }

            if (dashboardHint != null)
            {
                dashboardHint.text = brakeHeld
                    ? "BRAKING"
                    : gasHeld
                        ? "ACCELERATING"
                        : "HOLD GAS TO DRIVE";
            }
        }

        private MobileHoldButton CreateHoldButton(
            Transform parent,
            string objectName,
            string label,
            Vector2 size,
            Vector2 offset,
            System.Action<bool> callback)
        {
            var button = MobileUiFactory.CreateButton(
                parent,
                objectName,
                label,
                size,
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                offset,
                null,
                20);

            var holdButton = button.gameObject.AddComponent<MobileHoldButton>();
            holdButton.Initialize(callback);
            button.gameObject.SetActive(false);
            return holdButton;
        }

        private void FindNearestVehicle()
        {
            nearbyVehicle = null;

            if (!HasDriverLicense || playerRoot == null)
            {
                return;
            }

            var vehicles = FindObjectsOfType<PrototypeVehicleController>();
            var bestDistanceSquared = enterRange * enterRange;

            foreach (var vehicle in vehicles)
            {
                if (vehicle == null || !vehicle.enabled || vehicle.HasDriver)
                {
                    continue;
                }

                var candidatePoint = vehicle.EntryPoint.position;
                var distanceSquared = (candidatePoint - playerRoot.position).sqrMagnitude;
                if (distanceSquared > bestDistanceSquared)
                {
                    continue;
                }

                bestDistanceSquared = distanceSquared;
                nearbyVehicle = vehicle;
            }
        }

        private void RefreshActionButton()
        {
            if (enterExitButton == null)
            {
                return;
            }

            var visible = IsDriving || nearbyVehicle != null;
            enterExitButton.gameObject.SetActive(visible);

            if (enterExitLabel != null)
            {
                enterExitLabel.text = IsDriving ? "EXIT VEHICLE" : "ENTER VEHICLE";
            }
        }

        private void ToggleVehicle()
        {
            if (IsDriving)
            {
                ExitVehicle();
            }
            else
            {
                EnterVehicle(nearbyVehicle);
            }
        }

        private void EnterVehicle(PrototypeVehicleController vehicle)
        {
            if (!HasDriverLicense)
            {
                return;
            }

            if (vehicle == null || playerRoot == null || !vehicle.TryClaimDriver())
            {
                return;
            }

            currentVehicle = vehicle;
            originalParent = playerRoot.parent;
            movementWasEnabled = playerMovement != null && playerMovement.enabled;
            characterControllerWasEnabled =
                characterController != null && characterController.enabled;

            ClearDrivingInput();

            if (playerMovement != null)
            {
                playerMovement.enabled = false;
            }

            if (characterController != null)
            {
                characterController.enabled = false;
            }

            // The assigned seat anchor defines the correct position/orientation
            // for the root of the supplied 3D character model.
            playerRoot.SetParent(vehicle.DriverSeat, false);
            playerRoot.localPosition = Vector3.zero;
            playerRoot.localRotation = Quaternion.identity;

            if (cameraOrbit != null)
            {
                cameraOrbit.SetTarget(vehicle.transform);
            }

            SetDrivingControlsVisible(true);
            RefreshActionButton();
            UpdateDashboard();
        }

        private void ExitVehicle()
        {
            var vehicle = currentVehicle;
            if (vehicle == null)
            {
                return;
            }

            var exitPosition = vehicle.ExitPosition;
            var exitRotation = vehicle.ExitRotation;

            playerRoot.SetParent(originalParent, true);
            playerRoot.SetPositionAndRotation(exitPosition, exitRotation);

            if (characterController != null)
            {
                characterController.enabled = characterControllerWasEnabled;
            }

            if (playerMovement != null)
            {
                playerMovement.enabled = movementWasEnabled;
            }

            vehicle.ReleaseDriver();
            currentVehicle = null;
            originalParent = null;
            ClearDrivingInput();

            if (cameraOrbit != null)
            {
                cameraOrbit.SetTarget(playerRoot);
            }

            SetDrivingControlsVisible(false);
            nearbyVehicle = null;
            nextScanTime = 0f;
            RefreshActionButton();
        }

        private void SetDrivingControlsVisible(bool visible)
        {
            SetButtonVisible(gasButton, visible);
            SetButtonVisible(brakeButton, visible);
            SetButtonVisible(leftButton, visible);
            SetButtonVisible(rightButton, visible);

            if (dashboardRoot != null)
            {
                dashboardRoot.gameObject.SetActive(visible);
            }
        }

        private static void SetButtonVisible(MobileHoldButton button, bool visible)
        {
            if (button != null)
            {
                button.gameObject.SetActive(visible);
            }
        }

        private void SetGasHeld(bool value)
        {
            gasHeld = value;
            UpdateVehicleInput();
        }

        private void SetBrakeHeld(bool value)
        {
            brakeHeld = value;
            UpdateVehicleInput();
        }

        private void SetLeftHeld(bool value)
        {
            leftHeld = value;
            UpdateVehicleInput();
        }

        private void SetRightHeld(bool value)
        {
            rightHeld = value;
            UpdateVehicleInput();
        }

        private void ClearDrivingInput()
        {
            gasHeld = false;
            brakeHeld = false;
            leftHeld = false;
            rightHeld = false;

            if (currentVehicle != null)
            {
                currentVehicle.SetMobileInput(0f, 0f, 0f);
            }
        }

        private void UpdateVehicleInput()
        {
            if (currentVehicle == null)
            {
                return;
            }

            var throttle = gasHeld ? 1f : 0f;
            var steering = (rightHeld ? 1f : 0f) - (leftHeld ? 1f : 0f);
            var brake = brakeHeld ? 1f : 0f;

            currentVehicle.SetMobileInput(throttle, steering, brake);
            UpdateDashboard();
        }
    }
}