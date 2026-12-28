# Four-part playable prototype checklist

This branch now contains the first implementation layer for the four agreed prototype tasks.

## 1. Small test environment
Add an empty GameObject named `PrototypeWorld` and attach `PrototypeWorldBuilder`. Press Play to generate a simple original greybox ground, two crossing roads, block buildings, and a placeholder vehicle. These are development primitives, not final map art.

## 2. Android touch player
The package already includes `VirtualJoystick`, `MobileTouchHud`, `MobileThirdPersonController`, and `MobileCameraOrbit`. Add a player object with a CharacterController and Animator, then wire the references as described in the Unity package README. The joystick drives the player; right-side drag orbits the camera.

## 3. Drivable vehicle
The generated placeholder vehicle receives `PrototypeVehicleController`. In the Unity Editor, use WASD or arrow keys to test arcade movement. This first controller is keyboard-only and local-only; mobile vehicle buttons, enter/exit interaction, collision tuning, and network authority are still pending.

## 4. 2–5 player online connection
The server and Unity networking package already provide authenticated WebSocket sessions, player roster/spawn, movement snapshots, and synchronized emotes. Deploy the server and configure the client's HTTPS API base URL before connecting two or more devices. A live 2–5-device test has not yet been performed.

## Validation boundary
GitHub source changes do not mean the Unity scene or Android APK has been built. Open the package in the target Unity editor, resolve NativeWebSocket, wire the Inspector references, and run a two-device test before calling this prototype playable. Do not include proprietary GTA game files; use original or licensed models and textures.
