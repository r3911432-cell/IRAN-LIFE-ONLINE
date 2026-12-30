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
- Server-backed bag actions, all ten individual job definitions, the starter story mission, city economy and group-job actions.
- Driving-school checkpoints, city-law status/actions and the persistent traffic-case system.
- Network vehicle snapshots/spawn/move/store and a collision-backed temporary arcade driving controller with remote interpolation.
- Server-gated owned-home entry/exit and separate indoor blockout layouts; home interiors are still greybox.
- In-game phone SIM and call signalling UI, Finstagram profile/feed/like/follow/comment and game-viewport JPEG publishing.
- Nearby chat, local mute preferences, fixed-category player reporting and the three-item fictional arcade-collectible shop.
- Account-persisted ownership and local cosmetic display of fictional, appearance-only collectibles.

## Parity still incomplete

This is **not a complete one-to-one port of the Unity client** and is not release-ready. The following systems still require full UI, gameplay integration and device validation:
- Vehicle and city assets are still greybox meshes/markers; final San Andreas-style vehicles/buildings and vehicle collision/physics are not implemented.
- Property interiors remain intentionally disabled by the server; homes can be purchased/selected only.
- Phone calls are signalling only; no live phone audio is implemented.
- Proximity voice audio is not implemented in Godot; a token request alone does not provide microphone/audio transport.
- Finstagram uses a temporary game-viewport screenshot and does not read the device gallery.
- Full animation playback for all emotes and final player/avatar models.
- Final Isfahan city art, original/licensed building and vehicle assets, Persian RTL font shaping and final mobile safe-area polish.

The city, character, vehicle and home interior geometry currently in the Godot pilot is temporary greybox only. The arcade-gear items are fictional cosmetic collectibles, not functional or realistic weapons. Do not treat capsules, planes, marker cylinders, or vehicle boxes as final assets. Keep the requested San Andreas-era visual style and profile LOD/occlusion/texture and memory decisions on actual Android devices before claiming performance targets.

## Android build

The `.github/workflows/godot-android.yml` workflow exports a **debug/test APK** through Godot's headless export process and uploads it as:
`IRAN-LIFE-ONLINE-Godot-Android-APK`.

It runs on pushes to `godot-client-port` and `godot-client-pilot`, matching pull requests to `main`, and manual `workflow_dispatch`. Download the artifact from the successful Actions run. A successful export is not proof of correct online gameplay; install and test on Android 9 and Android 14 devices and connect to a reachable HTTPS/WSS server.

The debug APK is intended for private testing, not store release. For a release package, create a release signing keystore and pass its values through GitHub Actions secrets; never commit signing keys/passwords into the repository. No server URL or account secret is embedded by this workflow.

## Build locally

Use Godot 4.8 stable with matching export templates, Java 17 and Android SDK/NDK. The project is GDScript-only and does not require the Godot .NET edition. The CI runner installs the needed build tools and exports via the Android preset in `export_presets.cfg`.

## Migration method

Port features by preserving the server protocol rather than mechanically translating C# syntax. Keep each server action/reward/ownership check authoritative on the .NET server. Keep `main` as the stable Unity/server baseline until the Godot project has passed parser/import checks, successful APK export, live server tests, multi-device tests, and low-end device profiling.
