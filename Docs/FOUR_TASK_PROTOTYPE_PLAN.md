# Four-part playable prototype checklist

This branch now contains the first implementation layer for the four agreed prototype tasks.

## 1. Small test environment
Add an empty GameObject named \`PrototypeWorld\` and attach \`PrototypeWorldBuilder\`. Press Play to generate a simple original greybox ground, two crossing roads, block buildings, and a placeholder vehicle. These are development primitives, not final map art. Replace them with original or properly licensed 3D environment and vehicle prefabs before the visual prototype milestone.

## 2. Android touch player
The package includes \`VirtualJoystick\`, \`MobileTouchHud\`, \`MobileThirdPersonController\`, and \`MobileCameraOrbit\`. Add a player object with a CharacterController and Animator, then wire the references as described in the Unity package README. The joystick drives the player; right-side drag orbits the camera.

## 3. Drivable vehicle
A vehicle prefab uses a Rigidbody, colliders and \`PrototypeVehicleController\`. Add \`MobileVehicleInteraction\` to the scene bootstrap and assign the local player, movement controller and camera. Each vehicle prefab should provide DriverEntryPoint, DriverSeatRoot and DriverExitPoint child anchors. The player can enter when close enough, is attached to the driver-seat anchor, and receives mobile hold controls for gas, brake and steering. The Unity Editor can also use WASD/arrow keys while seated.

Vehicle driving is still local-only. Vehicle ownership, authoritative physics and transform replication to other players have not been implemented. The generated greybox car remains a temporary placeholder; use a complete original/licensed 3D vehicle model for the actual visual prototype.

## 4. 2–5 player online connection
The server and Unity networking package provide authenticated WebSocket sessions, player roster/spawn, movement snapshots, persistent skin selection and synchronized emotes. Deploy the server and configure the client's HTTPS API base URL before connecting two or more devices. A live 2–5-device test has not yet been performed.

## Validation boundary
GitHub source changes do not mean the Unity scene or Android APK has been built. Open the package in the target Unity editor, resolve NativeWebSocket and LiveKit dependencies, wire the Inspector references and run a two-device test before calling this prototype playable. Do not include proprietary GTA game files; use original or licensed models and textures.
