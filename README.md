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

The game is planned to use a **dedicated cloud-hosted server**, not a server running on the developer's phone, laptop, or home internet connection. Android devices connect over the internet as clients; they do not host the shared world. Players should be able to meet and play remotely without being on the same Wi-Fi network.

Persistent player, vehicle, and property data will be stored separately from the game-server process so a restart does not erase the world. The hosting provider and database service have not been selected yet. Hosting will have recurring costs.

## Social interaction

- **Proximity voice chat:** players should hear other players only when they are within the configured in-game voice radius. Voice volume should fade as distance increases. Wall/indoor muffling can be added after the basic feature works.
- **Voice transport:** use a dedicated real-time voice service (for example, WebRTC-based voice infrastructure) rather than routing raw audio through the authoritative game simulation server. The game server supplies trusted player positions/areas so the voice layer can determine who is allowed to hear whom.
- **Player controls:** include push-to-talk as an initial option, plus mute and report controls. Voice chat should be optional and have clear microphone permissions/settings.
- **Synchronized emotes:** players can trigger actions such as sit, stand, wave, greet, and other non-verbal animations. The game server validates and synchronizes the selected emote and its start/stop state so nearby players see the same action.

See [Online hosting architecture](Docs/ONLINE_HOSTING_ARCHITECTURE.md) for the intended design.

## Initial prototype goals

1. Build and launch an Android test build.
2. Test a small scene, third-person player controls, and one vehicle.
3. Connect 2–5 real players over the internet to a remotely hosted test server (not a player-hosted session).
4. Test synchronized emotes and proximity voice with a small group.
5. Replace GTA-specific data and assets with original Iranian content.
6. Add persistent player-owned vehicles, houses, garages, and economy after the network prototype is stable.

The planned server size of 50 simultaneous players is a target to test, not a confirmed capability.
