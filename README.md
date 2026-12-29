# IRAN-LIFE-ONLINE

An Android-first Iranian online open-world project.

The planned home city is an original, mobile-optimized interpretation of **Isfahan**, with Naqsh-e Jahan, the historic bazaar, Chaharbagh, the Zayandeh-Rud bridges, Jolfa and Sofeh as district references.

## Current status

**Early playable-prototype foundation — server, Unity bootstrap and multiplayer systems.** This repository is not a finished or release-ready game; the included scene is a technical greybox.

The current feature branch includes:
- A .NET 10 dedicated-server prototype with account registration/login, session tokens, WebSocket presence, position sync, nearby emotes, and nearby text chat.
- Persistent account, appearance, wallet, ten individual job routes, story-mission progress, driving-test licenses, vehicle/property ownership, bag item stacks, fictional SIM numbers and Finstagram photo records for one prototype instance.
- A Unity Android client package with touch movement, third-person camera, emotes, chat, ten job routes, driving-school checkpoint flow, prototype vehicle interaction, city services, garage ownership, purchase-only homes, player credit transfers, bag items, phone apps, Finstagram camera posting, ten-slot radio and distance impostor rendering.
- A persistent fictional SIM-number registry, phone call signalling, and a first Scooter Beroz vehicle-recovery request.
- Persistent non-violent city-law gameplay: server-measured traffic citations, police-station case processing, timed detention and one-time lawyer appeals.
- An Isfahan landmark/district catalogue and mobile-world performance design. Finstagram has an early profile/feed/photo flow with in-game camera capture. A minimal nearby voice and chat report flow is available with fixed categories, a per-account cooldown and privacy-minimal persistent records; a full moderation review dashboard and broader community controls remain pending.
- Docker packaging and automated repository/server checks.

The Unity project now has a launchable greybox scene and a GitHub Actions Android build workflow. No APK has yet been produced because the Unity Personal license secrets are not configured; no public game server has been deployed.

## Start here

- [Mobile gameplay, survival HUD and performance specification](Docs/MOBILE_GAMEPLAY_AND_PERFORMANCE_SPEC.md)

- [Dedicated server source](Server/)
- [Server setup and local private tests](Server/README.md)
- [Unity Android client adapter](Client/Unity/README.md)
- [Complete Unity project shell](Client/UnityProject/)
- [ساخت APK اندروید با GitHub Actions](Docs/ANDROID_CI_BUILD_FA.md)
- [Account authentication design](Docs/ACCOUNT_AUTHENTICATION.md)
- [WebSocket game protocol](Docs/SERVER_PROTOCOL.md)
- [City economy, vehicle ownership, properties and group jobs](Docs/ECONOMY_AND_GROUP_JOBS.md)
- [City-law system: citations, detention and lawyer appeals](Docs/CITY_LAW_SYSTEM.md)
- [Online hosting architecture](Docs/ONLINE_HOSTING_ARCHITECTURE.md)
- [Isfahan world and in-game mobile apps](Docs/ISFAHAN_WORLD_AND_MOBILE_APPS.md)
- [Daily 09:00–21:00 cloud host timers](deploy/cloud/SCHEDULE_9_TO_21.md)
- [راهنمای فارسی بازی و نصب](Docs/TUTORIAL_FA.txt)
- [Deployment checklist](Docs/DEPLOYMENT_CHECKLIST.md)

## Important server limitations

The intended game uses a **dedicated cloud-hosted server**, not a server running on a player's phone, laptop, or home internet connection. No production cloud provider has been selected or deployed yet.

Account profiles, player appearances, wallet credits, ten-job progress, story mission progress, vehicle ownership, property ownership, bag items, SIM numbers, Finstagram posts and issued game driving licenses currently persist in JSON files for one prototype instance. Per-home storage records remain dormant while homes cannot be entered. Active sessions, live player positions and cooperative group membership/progress are in memory. The prototype includes a vehicle dealership/garage, ten individual job routes, a three-checkpoint driving test, property purchase and active-home selection, nearby credit transfers and four-player cooperative Courier/Taxi jobs. Homes are purchase-only in this build and cannot be entered. Police pursuits are not included; non-violent traffic citations, police-station case processing, timed detention and a one-time lawyer appeal are implemented as prototype systems. Flight travel, full clothing, furnishing, rent and authoritative vehicle physics are not included. Server-persisted health, hunger, hydration and energy are included, with an always-visible mobile vitals HUD, water/snack effects, first-aid recovery and a local flashlight toggle. Use persistent storage for all data files and migrate to PostgreSQL before public deployment or multiple server instances.

The server bounds client-reported walking displacement by elapsed time and speed, checks seated-player position against the server-tracked owned vehicle, corrects rejected movement to the last accepted state, and validates individual story mission checkpoints and rewards server-side. Character collision and vehicle physics are still client-side, so this is not a complete anti-cheat system. Spawned car transforms are relayed to other clients as visual-only vehicles; accepted vehicle speed is derived from server-observed displacement and elapsed server time; the client speed field is ignored entirely, but physics/collisions remain client-side and spawned cars disappear on server restart; group progress also resets on server restart. Do not expose it as a public service. The WebSocket/HTTP APIs still need fully server-authoritative movement/vehicle checks, replicated vehicle transforms, moderation review tooling, monitoring, backups, broader privacy controls, and load tests.

## Social interaction

- **Proximity voice chat:** source adapters for LiveKit and push-to-talk are present, but cloud credentials, a hosted service and device verification are still required.
- **Synchronized emotes:** the server relays eight prototype gestures. Actual character models and Animator Controllers must be supplied by the game scene.
- **Player controls:** the initial Unity launch scene and runtime bootstrap now connect touch movement, camera orbit, jobs, story mission, vehicle controls and mobile panels. The scene is still a greybox and has not been compiled or validated on an Android device.
- **In-game phone:** fictional SIM assignment and call signalling are implemented; live phone-call audio still needs a dedicated voice-room integration.
- **Scooter Beroz:** a server-validated request can recover the selected owned vehicle near an outdoor player position; road-aware AI delivery is not implemented.
- **Finstagram:** game-only profiles, unique handles, a small authenticated photo feed and in-game camera JPEG upload are implemented in source; likes, comments and follow/unfollow relationships are implemented with per-account persistent records; post deletion and a full moderation review dashboard remain future work. Report actions are available from the proximity-voice panel for the last active nearby speaker and from nearby chat for the last sender. Nearby chat also supports a local mute toggle for the last sender; this hides their future chat messages on that client only and does not mute voice. it stores only account references, a fixed category, source and timestamp, not chat text or audio. Reports are not yet exposed in a moderator review dashboard.

## Engine baseline

We are evaluating [SanAndreasUnity](https://github.com/in0finite/SanAndreasUnity) as a possible code base for player movement, vehicles, and multiplayer. Its source project is licensed under MIT; retain its copyright and license notice if we use or modify its code. Its nested dependencies have separate licenses that must be checked before redistribution.

The upstream project has **not** been copied into this repository yet. See [Engine setup](Engine/README.md) for the safe, pinned submodule setup.

The upstream project currently requires a separately owned GTA San Andreas installation and its game data. This repository does **not** include GTA San Andreas game files, maps, models, vehicles, audio, or other proprietary assets. The long-term goal is to replace that dependency with original or properly licensed Iranian-world assets.

## Prototype milestones

1. Connect the Unity Android client to a privately hosted test server.
2. Test 2–5 real players over separate internet connections.
3. Build a small test map, a local movement controller, and one vehicle.
4. Implement a separate opt-in proximity-voice service with push-to-talk, mute, and report controls.
5. Replace the temporary JSON account store with a proper database before increasing server scale.
6. Load-test before treating 50 simultaneous players as achievable.

The server default is 30 simultaneous players. CI connects 30 accounts at once, verifies that player 31 is rejected, confirms that a normal disconnect frees a slot, and reconnects the same account to reclaim it. This is not a sustained performance benchmark or a test of 30 Android devices over the internet. Fifty remains a later target to test.
