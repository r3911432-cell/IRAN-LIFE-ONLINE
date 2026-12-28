# IRAN-LIFE-ONLINE

An Android-first Iranian online open-world project.

## Current status

**Prototype setup — engine evaluation.** This repository is not a playable game yet.

## Engine baseline

We are evaluating [SanAndreasUnity](https://github.com/in0finite/SanAndreasUnity) as a possible code base for player movement, vehicles, and multiplayer. The source project is licensed under MIT; retain its copyright and license notice if we use or modify its code. Its nested dependencies have separate licenses that must be checked before redistribution.

The upstream project has **not** been copied into this repository yet. See [Engine setup](Engine/README.md) for the safe, pinned submodule setup.

### Important limitation

The upstream project currently requires a separately owned GTA San Andreas installation and its game data. Its README says PC-version game data must be copied to the target device for Android. This repository does **not** include GTA San Andreas game files, maps, models, vehicles, audio, or other proprietary assets.

The long-term goal is to replace that dependency with original or properly licensed Iranian-world assets and data. Linking this engine does not make the game independent of GTA data yet.

## Online server model

The game is planned to use a **dedicated cloud-hosted server**, not a server running on the developer's phone, laptop, or home internet connection. Android devices will connect as clients; they will not be responsible for hosting the shared world.

Persistent player, vehicle, and property data will be stored separately from the game-server process so a restart does not erase the world. The hosting provider and database service have not been selected yet. Hosting will have recurring costs, and the final provider must be selected after a small multiplayer prototype is tested.

See [Online hosting architecture](Docs/ONLINE_HOSTING_ARCHITECTURE.md) for the intended design.

## Initial prototype goals

1. Build and launch an Android test build.
2. Test a small scene, third-person player controls, and one vehicle.
3. Connect 2–5 real players to a remotely hosted test server (not a player-hosted session).
4. Replace GTA-specific data and assets with original Iranian content.
5. Add persistent player-owned vehicles, houses, garages, and economy only after the network prototype is stable.

The planned server size of 50 players is a target to test, not a confirmed capability.
