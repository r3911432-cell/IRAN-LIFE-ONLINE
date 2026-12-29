# IRAN-LIFE-ONLINE — Godot Android client port

This branch is the active Godot/GDScript migration workspace. The Unity client remains in the repository as a reference implementation, and the existing .NET dedicated-server code is unchanged.

## Current implementation

The Godot 4.8 GDScript client currently contains:
- Account registration/login over the existing HTTP API and authenticated WebSocket join.
- Third-person CharacterBody3D movement, touch joystick, right-side camera-look input and desktop WASD.
- Client position synchronization and server position-correction handling.
- Initial remote-player snapshot/join/move/leave display with a 140-unit visibility range.
- Always-visible health, hunger and thirst HUD sourced from server inventory snapshots.
- Six server-supported character appearance IDs and account-persisted skin selection.
- Protocol adapters for inventory purchases/uses, individual jobs, story missions, economy, group-job requests, phone signalling, game driving-license requests, voice-session token requests and player reports.
- A mobile service menu for bag actions, Courier/Taxi jobs, the starter story mission, selected-vehicle requests, phone SIM activation, license sync and basic emotes.
- Nearby text chat, local mute preferences and fixed-category player reporting.

## Parity still incomplete

This is **not a complete one-to-one port of the Unity client** and is not release-ready. The following systems still require full UI, gameplay integration and device validation:
- Cooperative group-job creation/invites/acceptance and shared checkpoint interface.
- Complete vehicle ownership, 3D vehicle spawning, driving physics, enter/exit controls, remote vehicle visuals and dealership/property purchase interfaces.
- Ordered game driving-license test checkpoints and full result UI.
- City-law / traffic citation interactions.
- Full phone call lifecycle UI; the server currently provides signalling only, not call audio.
- Proximity voice audio. A voice-token request adapter exists, but an Android-compatible LiveKit transport/plugin is not integrated or tested.
- Finstagram profile/feed/photo capture/upload and social interactions.
- Full animation playback for all emotes and final player/avatar models.
- Final Isfahan city art, original/licensed building and vehicle assets, Persian RTL font shaping and final mobile safe-area polish.

The city/character geometry currently in the Godot pilot is temporary greybox only. Do not treat capsules, planes, or primitive shapes as final assets. Keep the requested San Andreas-era visual style and profile LOD/occlusion/texture and memory decisions on actual Android devices before claiming performance targets.

## Android build

The `.github/workflows/godot-android.yml` workflow exports a **debug/test APK** through Godot's headless export process and uploads it as:
`IRAN-LIFE-ONLINE-Godot-Android-APK`.

It runs on pushes to `godot-client-port` and `godot-client-pilot`, matching pull requests to `main`, and manual `workflow_dispatch`. Download the artifact from the successful Actions run. A successful export is not proof of correct online gameplay; install and test on Android 9 and Android 14 devices and connect to a reachable HTTPS/WSS server.

The debug APK is intended for private testing, not store release. For a release package, create a release signing keystore and pass its values through GitHub Actions secrets; never commit signing keys/passwords into the repository. No server URL or account secret is embedded by this workflow.

## Build locally

Use Godot 4.8 stable with matching export templates, Java 17 and Android SDK/NDK. The project is GDScript-only and does not require the Godot .NET edition. The CI runner installs the needed build tools and exports via the Android preset in `export_presets.cfg`.

## Migration method

Port features by preserving the server protocol rather than mechanically translating C# syntax. Keep each server action/reward/ownership check authoritative on the .NET server. Keep `main` as the stable Unity/server baseline until the Godot project has passed parser/import checks, successful APK export, live server tests, multi-device tests, and low-end device profiling.
