# IRAN-LIFE-ONLINE — Godot client pilot

This folder is the first Godot/GDScript client pilot. It is intentionally additive: the existing Unity project and the .NET server remain unchanged on this branch.

## Current pilot scope

Implemented in GDScript:
- Godot 4.8 project and Android export preset using application ID com.iranlife.online.
- HTTP account login and registration using the existing /api/auth/login and /api/auth/register endpoints.
- WebSocket /ws connection and authenticated join message.
- Third-person CharacterBody3D movement, touch joystick, right-side camera-look input and desktop WASD.
- Controlled player-position updates and server positionCorrected handling.
- Initial remote-player snapshot/join/move/leave display within the current world and 140-unit range.
- Always-visible health, hunger and thirst HUD driven by server inventoryState.
- Six existing server-supported skin IDs and account-persisted skin selection.

## Important limits

This is **not a full port of every Unity system** and is not yet a release-ready game. The following Unity client systems still need to be ported and tested: inventory actions/store, jobs and checkpoints, driving/vehicles, missions, city services and law, nearby chat moderation controls, proximity voice/LiveKit, phone/calls, Finstagram, property interactions, emotes/animations, and polished player/avatar models and city art.

The scene currently uses temporary capsule/ground greybox geometry only to prove the client, not as final art. Replace it with original or properly licensed assets while preserving the project's San Andreas-era visual target and mobile performance budget.

No Android APK has been confirmed yet. The workflow is configured to create a **debug/test APK** artifact; it must pass a real GitHub Actions run and the APK must be installed and tested on physical Android devices. The first online test also needs a reachable HTTPS/WSS game server. The server is not deployed by this workflow.

## Build from GitHub Actions

1. Open the repository Actions tab.
2. Select **Godot Android APK**.
3. Choose **Run workflow** on branch godot-client-pilot, or push a change under Client/Godot/.
4. Download the IRAN-LIFE-ONLINE-Godot-Android-APK artifact after a successful run.

The workflow uses the official Godot 4.8 stable editor and matching export templates, Android SDK setup, and Godot's headless export pipeline. The project is GDScript-only; it does not use Godot .NET/Mono.

## Server URL

The first-run login screen accepts the HTTPS server origin. It stores that non-secret URL in the app's local user://settings.cfg. HTTP is accepted only for localhost development. Do not put account passwords, session tokens, service credentials, or signing secrets in Git.

## Version and signing

The APK workflow exports a debug build for private testing. It is not a Play Store/release-signed package. For a later release build, use a unique release keystore stored only in GitHub Actions secrets and configure its path/password/user at workflow runtime. Never commit the keystore or its password.

## Migration method

The Godot client reimplements the existing server protocol rather than trying to mechanically convert C# syntax. The original C# Unity client remains the reference implementation until each feature is ported and verified. Keep main as the stable Unity/server baseline during this pilot.


The CI runner configures Git's SHA-256 object format before checkout to match the repository.
