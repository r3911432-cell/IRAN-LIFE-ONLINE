# IRAN-LIFE-ONLINE Unity Android client package

This folder is a Unity Package Manager package containing the Android-first multiplayer client runtime. It is not a complete playable world or an APK yet: the scene, character assets, Animator Controller, camera target and world content still need to be assembled in Unity.

## Install into Unity

1. Create a 3D Unity project in Unity 2022.3 LTS or a compatible Unity 6 LTS release.
2. In Unity Package Manager, choose **Add package from disk** and select this folder's \`package.json\`.
3. Let Package Manager resolve NativeWebSocket from its official UPM v2 branch. The client also depends on Unity UI (uGUI).
4. Create an empty scene object called \`NetworkClient\`. Add \`IranLifeOnlineClient\` and set \`apiBaseUrl\` to the HTTPS domain of the deployed server.
5. Add \`MobileAccountPanel\` to a scene bootstrap object and assign the \`IranLifeOnlineClient\` reference.
6. Create the local player using an original or properly licensed character model. Add a \`CharacterController\`, \`Animator\`, \`MobileThirdPersonController\`, and \`LocalPlayerNetworkSync\`.
7. Add a camera, then add \`MobileCameraOrbit\` to it and assign the local player root as its target.
8. Add \`MobileTouchHud\` and assign the local \`MobileThirdPersonController\`.
9. Add \`MobileEmotePanel\`, assign the network client and the local player's \`RemotePlayerView\`.
10. Add \`NetworkPlayerRoster\` to a scene object. Assign the network client, a remote-player prefab, and an optional parent for remote players. The remote prefab must contain an \`Animator\` and \`RemotePlayerView\`.
11. Add \`MobileNearbyChatPanel\` to a scene bootstrap object and assign the same network client. It builds its CHAT button and message panel at runtime.
12. Add `MobileProximityVoiceController` to a scene bootstrap object and assign the same network client. It builds the VOICE panel and HOLD TO TALK control at runtime. The LiveKit Unity SDK is included as a package dependency.

The account screen and mobile controls are generated at runtime. The left joystick moves the local player. Dragging the right side of the screen rotates the third-person camera. The emote menu sends gesture events to the server and plays the local animation; nearby clients receive the same event through \`NetworkPlayerRoster\`. The nearby-chat panel sends short text messages to players within 60 world units in the same world and interior. The protocol preserves Unicode and Persian zero-width non-joiner characters; the current built-in Unity font does not guarantee correct Persian/Arabic shaping or right-to-left layout, so a supported RTL font/rendering package is still needed for polished Persian chat display. The optional voice panel connects to LiveKit using a short-lived token from the game server. HOLD TO TALK requests microphone permission only after a press, opens capture only while held, and unpublishes the microphone track when released. Remote voice uses 3D Unity audio positioned from the latest game-player coordinates, with a 35-unit maximum audio distance. MUTE LAST affects only this device. REPORT LAST submits a fixed category; it does not attach or record audio.

## Animator contract

The character Animator Controller should expose:

- Bool: \`IsSitting\` for the persistent sit/stand pose.
- Triggers: \`Wave\`, \`Greet\`, \`Clap\`, \`Cheer\`, \`Dance\`, and \`Point\`.
- Optional local movement parameters: Float \`MoveSpeed\` and Bool \`IsGrounded\`.

Create animation clips from original or properly licensed assets and connect these parameters to the desired states/transitions. Missing Animator parameters are ignored safely. The code does not include third-party character models or animation clips.

## Android build settings

- Install Android Build Support, Android SDK/NDK tools, and OpenJDK through Unity Hub.
- Use landscape orientation.
- For a Unity 6 target, set Minimum API Level to 26 (Android 8.0) or higher. Android 9 and Android 14 meet this minimum.
- Set Internet Access to **Require**.
- Build an APK for private device testing first. Keep signing keys outside Git and never commit them.
- Use HTTPS/WSS for remote hosts. Plain HTTP is permitted by the client only for loopback development.
- The prototype keeps the login token in memory only. Users sign in again after restarting the app; do not put session secrets in ordinary PlayerPrefs.

## Included runtime systems

- HTTP registration, login and logout.
- Authenticated WebSocket join and server-message handling.
- Local player position synchronization at a capped rate.
- Remote player spawn, interpolation, emote events, persistent appearance sync and disconnect cleanup.
- Touch joystick and CharacterController-based third-person movement.
- Right-side touch-drag third-person camera orbit with UI-touch filtering.
- Runtime account screen and eight-button mobile emote menu.
- Nearby synchronized emotes: sit, stand, wave, greet, clap, cheer, dance and point.
- Nearby text chat with a runtime mobile panel and server-side distance, area, length and rate checks.
- Optional LiveKit voice, explicit push-to-talk, local per-speaker mute and fixed-category player reports.

## What still needs a Unity/device validation pass

This repository does not yet contain a ready-made world scene, local/remote player models, Animator Controller assets, camera prefab, or an Android APK. The LiveKit SDK still requires a configured external LiveKit service and server credentials. Import the package into the actual Unity project and connect those assets in the Inspector. Then test on two Android devices using separate networks. Automated CI validates server code, package metadata and repository wiring; it does not compile Unity or certify Android device performance.

The server still accepts client-reported movement positions. This network layer is suitable only for private prototype tests, not a public release or a cheat-resistant game.

## Login and character skin selection

Add `MobileSkinSelectionPanel` to a scene bootstrap object and assign the same `IranLifeOnlineClient` used by `MobileAccountPanel`. After a successful login and WebSocket join, the skin picker appears with six prototype color variants. Optionally assign the local character Renderer components so the selected color is applied to the placeholder character. A confirmed selection is sent to the server, stored in the persistent `player-skins.json` file, restored on the next login, and broadcast to other connected players. The remote-player prefab can optionally assign its `appearanceRenderers`; when left empty, `RemotePlayerView` searches its child renderers. These six choices are still colour variants, not finished clothing or character models. See [LOGIN_AND_SKIN_SELECTION.md](../../Docs/LOGIN_AND_SKIN_SELECTION.md).
