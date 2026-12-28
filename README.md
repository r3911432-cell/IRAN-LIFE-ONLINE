# IRAN-LIFE-ONLINE

An Android-first Iranian online open-world project.

## Current status

**Early prototype — server and Unity networking foundations.** This repository is not a playable game yet.

The current feature branch includes:
- A .NET 10 dedicated-server prototype with account registration/login, session tokens, WebSocket presence, position sync, and nearby emote events.
- An account file store for a single small prototype instance.
- Docker packaging and automated checks.
- A Unity-facing Android networking adapter, local-player position sender, and remote-player/emote presentation scripts.

The server and Unity pieces are source prototypes; no Android APK or public server has been released.

## Start here

- [Dedicated server source](Server/)
- [Server setup and local private tests](Server/README.md)
- [Unity Android client adapter](Client/Unity/README.md)
- [Account authentication design](Docs/ACCOUNT_AUTHENTICATION.md)
- [WebSocket game protocol](Docs/SERVER_PROTOCOL.md)
- [Online hosting architecture](Docs/ONLINE_HOSTING_ARCHITECTURE.md)
- [Deployment checklist](Docs/DEPLOYMENT_CHECKLIST.md)

## Important server limitations

The intended game uses a **dedicated cloud-hosted server**, not a server running on a player's phone, laptop, or home internet connection. No production cloud provider has been selected or deployed yet.

Account profiles currently persist in a JSON file for one prototype instance. Active sessions and live player positions are in memory. Economy, vehicle ownership, houses, garages, and gangs are not persisted yet. Use a persistent volume for the account file; migrate to PostgreSQL before public deployment or multiple server instances.

The prototype accepts client-reported positions and is not public-game anti-cheat protection. Do not expose it as a public service. The WebSocket/HTTP APIs need HTTPS/WSS, more complete authentication lifecycle, server-authoritative movement/vehicle checks, moderation, monitoring, backups, and load tests.

## Social interaction

- **Proximity voice chat:** intended to be spatial, with volume fading by distance and no audio between players in separate interiors. Voice transport has not been implemented yet.
- **Synchronized emotes:** the server prototype relays `sit`, `stand`, `wave`, and `greet` events. The Unity adapter includes a remote-player presentation hook; actual character models and Animator Controllers must be supplied by the game scene.
- **Player controls:** local movement and touch controls are not yet implemented.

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

The planned server size of 50 players is a target to test, not a confirmed capability.
