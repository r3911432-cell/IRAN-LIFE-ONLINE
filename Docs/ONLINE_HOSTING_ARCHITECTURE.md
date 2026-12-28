# Online hosting architecture

## Requirement

The shared game world must run on a **dedicated server in a cloud/data-center environment**. It must not depend on the developer's Android phone, personal computer, or home internet connection being turned on.

Players install the Android client and connect over the internet from different networks. A player's device is a client only; it does not host the public world or act as the authoritative source of shared game state. Players do not need to be on the same Wi-Fi network.

## Planned layout

```text
Android phones (players in different locations)
       |                         |
       | game-state connection   | real-time voice connection
       v                         v
Cloud-hosted dedicated       Voice service / SFU
game server                  (proximity audio routing)
       |                         ^
       | trusted positions       | voice streams only for
       | and player areas        | nearby permitted players
       +-------------------------+
       |
       +---- Persistent data service
       |       accounts, balances, vehicles, houses, garages
       |
       +---- Monitoring, logs and backups
```

The dedicated game server should be authoritative for shared actions and state. Clients send requests; the server validates them and broadcasts accepted updates. This is important for preventing simple client-side cheating and inconsistent ownership records.

## Current server prototype

The `Server/` project uses ASP.NET Core on .NET 10 and WebSockets.

Implemented in the current branch:
- HTTP health/status endpoints.
- Account registration and login endpoints.
- PBKDF2-HMAC-SHA256 password hashes with unique random salts. Plaintext passwords are never written to the account file.
- Random 12-hour bearer sessions. Only a token digest is stored in memory.
- A single-instance JSON account store with atomic file replacement.
- Authenticated WebSocket joins, connected-player presence, basic position validation/rate limits, nearby emote messages, persistent player appearances, server-routed nearby text chat (60 game-world units), LiveKit voice token issuance and server-controlled 35-unit audio forwarding, plus fixed-category report storage.

Important limits:
- Account profiles persist only when the container uses a persistent volume for its data directory.
- Active sessions and live player positions are currently in memory. Players must log in again after a restart.
- The JSON file store is for a small single-server prototype, not concurrent/multi-server production. A managed database such as PostgreSQL is needed before scaling.
- Movement is still client-reported and is not sufficient anti-cheat protection.
- A Unity Android runtime client adapter exists for account login, movement, emotes, player skins, and nearby text chat. A complete Unity scene, character assets, Android APK, and device validation are still pending.
- No live cloud host has been selected or deployed.

## Proximity voice chat

The current branch has a LiveKit integration adapter, a Unity push-to-talk controller, private per-player voice rooms, server-controlled track forwarding, local mute and fixed-category reports. This code still requires an external LiveKit endpoint and server-only API credentials; the Compose template passes through those settings but does not deploy the media server. No audio/device validation or live deployment has been completed.


The intended voice system is spatial/proximity-based, not one global voice room:

- Each player has a current authoritative position and world/interior/instance identifier.
- The voice layer receives trusted position/area updates and only forwards a player's voice to other players who are eligible to hear it.
- Voice volume fades as players move farther apart; an initial configurable voice radius is tuned during testing.
- Players in different interiors or isolated instances should not hear each other even if their map coordinates happen to be close.
- Wall/door occlusion or muffling is a later enhancement; first prove stable nearby-only voice.
- Start with push-to-talk, microphone permission/settings, per-player mute, and report controls. Voice chat should be optional.

LiveKit is the selected WebRTC transport for this prototype. The current private-room forwarding uses `ForwardParticipant`, which is available only on LiveKit Cloud or Private Cloud, not a standard self-hosted LiveKit OSS instance. The main game simulation server does not carry raw microphone audio; it issues short-lived private-room credentials and controls server-side audio forwarding based on game positions. Keep the game-state service and media service separate. Details and remaining work are documented in [PROXIMITY_VOICE_CHAT_DESIGN.md](PROXIMITY_VOICE_CHAT_DESIGN.md).

## Synchronized emotes

Players should be able to trigger non-verbal actions such as sitting, standing, waving, greeting, and other approved animations.

- The client requests an emote; the authoritative game server validates whether it is allowed in the player's current state.
- The server broadcasts the emote identifier, start time, and stop/cancel state to relevant nearby players.
- Clients play the matching animation locally so everyone sees a consistent action.
- Emotes should not require voice chat and should remain usable when a player has muted voice.

The server prototype currently relays `sit`, `stand`, `wave`, `greet`, `clap`, `cheer`, `dance`, and `point` event IDs. It does not contain the animations; those belong in the game client.

## Persistence plan

The first server increment persists account records (username, display name, salt, password hash, creation time) in `accounts.json`. Mount the configured data directory on persistent storage in a container. Active sessions are intentionally memory-only and are invalidated after restart.

Before public testing or multiple server instances:
- migrate account storage to PostgreSQL or another managed database;
- persist player character state, money, transaction history, vehicle ownership, house ownership, garage contents, and gang membership;
- add backups and test recovery;
- ensure economy/property updates are transactional and server-authoritative.

Never rely on in-memory game-server state as the only copy of ownership or economy data.

## Hosting and deployment

The hosting provider has **not** been chosen. We should first prove a small 2–5-player prototype, then compare managed game-server hosting and a cloud virtual server based on latency for the intended players, Android/network requirements, cost, backups, security, and ability to run the selected server build.

The target of 50 simultaneous players is a performance goal, not a promise. It requires load testing and profiling before it can be advertised.

GitHub stores source code and can run build/deployment automation; GitHub itself is not the always-on game server. A future deployment pipeline may publish a tested server build to the selected host, but the live server must run independently of the developer's device.

## Operational note

A cloud-hosted server still needs an account, configuration, updates, monitoring, and recurring payment. It removes the need to run the server on a personal device; it does not make hosting free or maintenance-free. The provider and budget will be decided later, before any paid deployment.
