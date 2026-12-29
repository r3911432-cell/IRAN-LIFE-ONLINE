# Four-part playable prototype checklist

Status: the four prototype areas have substantial source implementations, but the project is still an early technical prototype. The Unity scene is a greybox; there is no verified Android APK, real-device test, or deployed public server.

## 1. Small test environment

**Implemented in source:** the complete Unity project shell includes a launch scene, runtime bootstrap, an Isfahan landmark catalogue, and a technical greybox environment. Runtime support also includes distance-impostor rendering and a static aircraft display hook.

**Still required:** build the connected Isfahan streets, terrain, landmark architecture and interiors with original or properly licensed 3D assets. Replace every temporary capsule, block and placeholder vehicle before the visual milestone. The final city must not use primitive shapes as finished character, vehicle or building models.

## 2. Android touch player

**Implemented in source:** virtual joystick, touch HUD, always-visible health/hunger/thirst HUD, third-person controller, camera orbit, remote-player roster, movement synchronization, account registration/login panel, six-choice prototype skin picker, synchronized emotes, nearby chat, and mobile panels for jobs, missions, inventory, phone, city services, radio, Finstagram and driving school.

**Still required:** configure the Unity build license secrets, produce a signed APK, resolve/import all Unity package dependencies in the target editor, assemble and validate the final scene, and test input, performance and storage on actual Android devices. Repository structure checks are not a Unity Editor build or device test.

## 3. Drivable vehicle

**Implemented in source:** driving-test/license checks, owned-vehicle purchase and selection, dealership spawn/store flows, vehicle recovery request, server ownership checks, transform relay to other clients, server-measured speed validation, and cleanup when an owner disconnects. The server ignores the client-reported speed field.

**Still required:** vehicle physics and collision are not server-authoritative; they remain client-side. Spawned vehicle world transforms are not persisted across server restarts, the recovery request is not an autonomous road-aware delivery, and final original/licensed vehicle models and handling need integration and device profiling.

## 4. Multiplayer and social interaction

**Implemented in source and CI:** authenticated WebSocket sessions, player presence and movement, world snapshots, synchronized emotes, nearby text chat, server-side player/session cleanup, and a configurable 30-player cap. The dedicated-server Docker integration test connects 30 authenticated players, rejects player 31, verifies that a normal disconnect notifies the other clients and frees a slot, then reconnects the same account with the same still-valid session and verifies the slot is reclaimed.

**Still required:** the 30-player CI scenario is a connection integration test, not a sustained performance benchmark and not a test of 30 Android devices over the internet. Proximity voice has a LiveKit adapter, short-lived room tokens, server-owned distance rules and disconnect cleanup, but a real LiveKit Cloud project, credentials and two-device audio verification are still required.

## Acceptance gates before a private playable test

1. Configure Unity licensing in GitHub Actions and produce the Android APK.
2. Assemble the Unity scene with original/properly licensed character, vehicle and city assets.
3. Select and provision a private cloud host with persistent storage, HTTPS/WSS, monitoring and backups; family approval is required before creating any paid resource.
4. Test two to five Android devices from separate networks, including login, skin selection, movement, vehicles, chat, emotes and voice.
5. Migrate the single-instance JSON stores to PostgreSQL before multiple server instances or public testing.
6. Run sustained load tests on the selected host before claiming a production player capacity.

GitHub Actions runs source checks and Docker tests. GitHub Actions is not the always-on game host.
