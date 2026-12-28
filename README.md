# IRAN-LIFE-ONLINE

An Android-first Iranian online open-world project.

## Current status

**Early prototype — server foundation in progress.** This repository is not a playable game yet. The dedicated server has a working prototype for account registration/login, online player presence, position messages, and nearby emote events. Automated checks are being expanded before the code is treated as stable.

## Engine baseline

We are evaluating [SanAndreasUnity](https://github.com/in0finite/SanAndreasUnity) as a possible code base for player movement, vehicles, and multiplayer. The source project is licensed under MIT; retain its copyright and license notice if we use or modify its code. Its nested dependencies have separate licenses that must be checked before redistribution.

The upstream project has **not** been copied into this repository yet. See [Engine setup](Engine/README.md) for the safe, pinned submodule setup.

### Important limitation

The upstream project currently requires a separately owned GTA San Andreas installation and its game data. Its README says PC-version game data must be copied to the target device for Android. This repository does **not** include GTA San Andreas game files, maps, models, vehicles, audio, or other proprietary assets.

The long-term goal is to replace that dependency with original or properly licensed Iranian-world assets and data. Linking this engine does not make the game independent of GTA data yet.

## Online server model

The intended game uses a **dedicated cloud-hosted server**, not a server running on a player's phone, laptop, or home internet connection. Android devices connect over the internet as clients; they do not host the shared world. Players should be able to meet and play remotely without being on the same Wi-Fi network.

The server prototype is in `Server/`. It now includes per-account registration/login, salted password hashes, temporary session tokens, basic multiplayer presence, position updates, and nearby emote synchronization. Account profiles are stored in a persistent JSON file for the single-instance prototype. Live player positions and active sessions are still in memory; economy, vehicles, houses, garages, and gangs are not persisted yet.

See [server setup](Server/README.md), [account authentication](Docs/ACCOUNT_AUTHENTICATION.md), and [online hosting architecture](Docs/ONLINE_HOSTING_ARCHITECTURE.md).

## Social interaction

- **Proximity voice chat:** players should hear other players only when they are within the configured in-game voice radius. Voice volume should fade as distance increases. Wall/indoor muffling can be added after the basic feature works.
- **Voice transport:** use a dedicated real-time voice service (for example, WebRTC-based voice infrastructure) rather than routing raw audio through the authoritative game simulation server. The game server supplies trusted player positions/areas so the voice layer can determine who is allowed to hear whom. Voice transport is not implemented yet.
- **Player controls:** include push-to-talk as an initial option, plus mute and report controls. Voice chat should be optional and have clear microphone permissions/settings.
- **Synchronized emotes:** the prototype supports `sit`, `stand`, `wave`, and `greet` events. A finished Unity client must play matching animations locally.

## Initial prototype goals

1. Build and launch an Android test build.
2. Connect an Android client to the dedicated server.
3. Test a small scene, third-person player controls, and one vehicle.
4. Connect 2–5 real players over the internet to a remotely hosted test server (not a player-hosted session).
5. Test synchronized emotes and proximity voice with a small group.
6. Replace GTA-specific data and assets with original Iranian content.
7. Add persistent player-owned vehicles, houses, garages, and economy after the network prototype is stable.

The planned server size of 50 simultaneous players is a target to test, not a confirmed capability. No production cloud host has been selected or deployed.
