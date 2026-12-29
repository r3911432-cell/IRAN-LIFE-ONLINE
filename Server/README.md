# IRAN-LIFE-ONLINE Dedicated Server

This is a private-development server prototype for the Android multiplayer project. It is not a public production service yet.

## Implemented in this branch

- Liveness (`/health`), storage-aware readiness (`/ready`), and player status (`/status`) endpoints.
- Account registration and login with per-account credentials.
- Passwords are stored as PBKDF2-HMAC-SHA256 hashes with individual random salts, never as plaintext.
- Random 12-hour bearer sessions; only a hash of each active token is kept in server memory.
- Account profiles are stored in an atomic JSON file outside the web root.
- Authentication endpoints are rate-limited per remote IP.
- WebSocket player presence, position messages with server-side speed/displacement bounds and correction of rejected movement, eight synchronized emotes, persistent player-skin updates, nearby text chat, LiveKit proximity voice authorization/forwarding, player safety reports, a persistent wallet, ten server-owned individual Isfahan job routes plus cooperative Courier/Taxi jobs, persistent individual story missions, persistent vehicle/property ownership, server-owned driving-test/license gating, shared-world vehicle spawn/transform relay and garage storage, nearby player-to-player credit transfers, server-priced item purchases, persistent bag inventory and private per-home item storage.
- Broadcast failures from disconnected clients are isolated so one stale socket does not abort unrelated player events; incomplete join handshakes release their reserved player slot.
- The server's current public gameplay area is `main/outdoor`. The legacy `home_*` interior code remains dormant; the economy action `enterProperty` is explicitly rejected in this purchase-only-homes build.
- One active game connection per account.
- Connected players retain only a SHA-256 session fingerprint; after logout or expiry, the next client command is rejected and the next outbound broadcast removes the inactive player.
- A two-second per-client send deadline; clients with stale or blocked WebSocket sends are removed without stalling unrelated broadcasts.
- Persistent non-violent city-law records with server-measured traffic citations, voluntary police-station case processing, four timed detention tiers, and a one-time lawyer appeal.
- Docker packaging and automated account/city-law persistence smoke tests.

The server is designed to run on a separate host. The default configured capacity is 30 simultaneous players; CI connects 30 authenticated clients and verifies that the 31st is rejected. This is a connection integration test, not a sustained production load benchmark. Android devices connect as clients and do not host the shared world. New accounts spawn at the Isfahan central safe-arrival plaza.

## Requirements

- .NET 10 SDK, or Docker for a container build.

## Run locally with .NET

PowerShell:

```powershell
dotnet run --project Server/IRAN-LIFE-ONLINE.Server.csproj
```

By default, the account file is written to a `data` directory under the current working directory. You can override it with `GameServer:DataDirectory` or the `GAME_SERVER_DATA_DIR` environment variable.

## Build and run with Docker

Run from the repository root. Mount a persistent directory so account profiles survive container replacement:

```powershell
docker build -f Server/Dockerfile -t iran-life-online-server .
New-Item -ItemType Directory -Force server-data | Out-Null
docker run --rm -p 8080:8080 -v "${PWD}/server-data:/app/data" -e GameServer__DataDirectory=/app/data iran-life-online-server
```

For cloud deployment, use [the Caddy/Compose template](../deploy/cloud/README.md). Caddy terminates HTTPS/WSS and forwards to Kestrel over a private Docker network. The Kestrel port must not be published directly; only the configured private proxy subnet is trusted for forwarded client IP headers.

## HTTP endpoints

- `GET /` — service metadata.
- `GET /health` — health check.
- `GET /ready` — checks that the account, career and city-law data directories can accept writes; returns HTTP 503 when storage is unavailable.
- `GET /status` — current connected-player count, `voiceConfigured` flag, and prototype feature list. `voiceConfigured` means credentials are configured; it does not verify provider reachability.
- `POST /api/auth/register` — create an account.
- `POST /api/auth/login` — create a new 12-hour session.
- `GET /api/me` — get the signed-in account profile.
- `POST /api/auth/logout` — revoke the current session.
- `GET /api/voice/session` — issue a two-minute LiveKit token for the authenticated player (requires an active game connection and configured LiveKit service).
- `POST /api/moderation/report` — persist a fixed-category player report from the authenticated player.
- `WS /ws` — game protocol.

Registration JSON:

```json
{
  "userName": "player_01",
  "displayName": "Player One",
  "password": "a-long-private-password"
}
```

Usernames are 3–24 English letters, digits, or underscores. Display names are 2–20 characters. Passwords must be 12–128 characters.

Login JSON:

```json
{
  "userName": "player_01",
  "password": "a-long-private-password"
}
```

Registration and login return an `AuthSession` with `sessionToken`, `expiresAtUtc`, and `profile`. Send the session token in the HTTP header:

```text
Authorization: Bearer <sessionToken>
```

The session token is a secret. Do not write it to logs, commit it to Git, share it with another player, or bake it into a public Android build. Store it using the Android secure storage mechanism when the client is implemented. Use HTTPS/WSS for every remote connection.

## First WebSocket message

Every game connection must send a valid session token first:

```json
{
  "type": "join",
  "sessionToken": "<sessionToken returned by register or login>"
}
```

The server uses the account ID and display name from the authenticated profile; clients cannot choose or spoof their player ID or display name in the join message. A second active connection for the same account is rejected.

The server responds with `welcome` and `worldSnapshot` messages.

The server also sends a `lawState` after join. Send `{"type":"law","action":"sync"}` to refresh it. The allowed legal actions are `sync`, `surrender` (only at the marked police service centre), and `lawyer` (one appeal while detained). Server-measured traffic citations are created by accepted vehicle movement inside the central speed zone; the client cannot directly award citations or choose a sentence. See [the city-law design note](../Docs/CITY_LAW_SYSTEM.md).

## Position update

```json
{
  "type": "move",
  "x": 12.5,
  "y": 0.0,
  "z": 42.0,
  "heading": 90.0,
  "worldId": "main",
  "interiorId": "outdoor"
}
```

Position messages are limited to 20 per second and coordinates are bounded. This is basic validation, not full anti-cheat or authoritative physics.

## Emote

```json
{
  "type": "emote",
  "emoteId": "wave"
}
```

Allowed IDs in this version: `sit`, `stand`, `wave`, `greet`, `clap`, `cheer`, `dance`, and `point`. Emote events are sent only to players in the same world/interior and within the prototype radius.

## Nearby text chat

Send `{"type":"chat","text":"Hello nearby players"}` over the authenticated WebSocket. The server trims and sanitizes the text, rejects empty or over-180-character messages, and limits each player to one message every 1.2 seconds. Messages are delivered only to the sender and connected players within 60 world units in the same world and interior. The radius is expressed in game-world units; its conversion to metres depends on the eventual map scale.

The client panel is `MobileNearbyChatPanel` in the Unity runtime package. The chat is text-only; it does not transmit microphone audio.

## In-game phone and Scooter Beroz

The fictional mobile-network shop is planned for Chaharbagh Avenue at prototype world position `(-30, 0, -690)`, with an 18-unit interaction radius. A player sends `{"type":"phone","action":"buySim"}` while outdoors at that point. The server assigns one persistent game-only number in the `ISF-xxx-xxxx` format and stores it in `player-phone-numbers.json`.

A connected player can call another online account by sending `{"type":"phone","action":"call","phoneNumber":"ISF-123-4567"}`. The server validates that both accounts have assigned SIMs, ensures neither is busy, and relays incoming-ring, accept, decline, hang-up and disconnect events. Pending calls expire after 30 seconds. Only the server-resolved account mapping is trusted; a client cannot claim another player's number.

**Phone-call audio is not connected yet.** These messages implement call signalling only. The existing LiveKit voice path is proximity-based; a separate private call-room/media flow is needed before phone calls transmit microphone audio.

Scooter Beroz is available through the economy request `{"type":"economy","action":"scooterBeroz"}`. The server uses the player's latest accepted position, requires the main outdoor world, verifies the active owned vehicle and replaces any prior spawned copy so the account cannot duplicate cars. The current prototype places the car a short distance ahead of the player. It is not yet a road-aware autonomous driver or animated delivery.



## Finstagram photo app

Authenticated endpoints:
- `POST /api/finstagram/profile` with JSON `{"handle":"isfahan_player","bio":"Exploring Isfahan"}` creates or updates the account's unique handle.
- `GET /api/finstagram/feed` returns the signed-in profile and the latest 30 posts.
- `POST /api/finstagram/posts?caption=...` uploads raw `image/jpeg` bytes captured from the in-game camera. The hard server limit is 512 KiB per photo; each account is limited to 10 posts in a rolling 24-hour window.
- `GET /api/finstagram/media/{postId}` serves a stored photo to an authenticated game account.

Profile and post metadata are kept in `finstagram.json`; image files use server-generated IDs under `finstagram-media/`. The Unity panel renders the game camera to a small temporary texture and does not read the phone's photo gallery. It posts the resulting JPEG only when the player presses the publish button.

This is an early social prototype. Handle uniqueness, basic JPEG marker/size checks and storage are implemented; likes, follows, comments, post deletion, block controls, content moderation/review, image re-encoding/thumbnailing and a production object-storage/CDN are not implemented. Do not treat the prototype feed as a public social service.

## Driving test and vehicle permission

Every new account starts without a game driving license. The server persists the license and ordered driving-test progress in `player-driver-licenses.json`. The client requests `{"type":"license","action":"start"}` near the driving school, then submits each expected objective with `{"type":"license","action":"complete","objectiveId":"driving_test_gate"}`. The server validates the current checkpoint, player position and minimum time between steps. An issued license is required for owned-car collection, Scooter Beroz vehicle recovery, vehicle movement and vehicle-seat position updates.

## Proximity voice

The optional voice transport uses LiveKit. Configure `LIVEKIT_URL`, `LIVEKIT_API_KEY`, and `LIVEKIT_API_SECRET` as server-only environment variables. The API secret must be at least 32 UTF-8 bytes and must never be embedded in the Unity package. `GET /api/voice/session` validates the bearer session and current game presence before issuing a two-minute participant token.

Each account receives a private LiveKit room token. The server checks its latest accepted game positions every two seconds and forwards a published microphone track only into the private rooms of players within 35 game-world units and the same world/interior. A client cannot select a room or listener list. On game disconnect, the server deletes that player's private voice room. The `voice` WebSocket message is not an audio transport; audio flows directly through LiveKit WebRTC. This uses `ForwardParticipant`, which is supported by LiveKit Cloud only; a standard self-hosted LiveKit OSS server is not compatible with this specific forwarding design.

The Unity controller uses explicit push-to-talk: it asks for microphone permission only when the talk control is pressed, publishes only while held, and unpublishes when released. Mute is local to the device. Voice is not recorded by this prototype.

## Player appearance

Send `{"type":"skin","skinId":"forest"}` to save one of the six supported colour variants. The server validates the ID, stores it for the authenticated account in `player-skins.json`, and broadcasts `playerSkinChanged` to other connected players. The saved appearance is included in future join snapshots.

## Jobs and wallet

Each new career profile starts with **250 IR Credits**. The server persists wallet balance, active job ID, next objective index, and completed-job count in `player-careers.json`. This file must be kept on the same persistent data volume as the account and appearance files.

Two starter jobs are available:

- `courier` — three parcel deliveries. Rewards: 60, 75, and 95 IR Credits.
- `taxi` — three passenger drop-offs. Rewards: 70, 85, and 105 IR Credits.

A player must be near the relevant depot to start a job. The server accepts only the expected next objective, checks the player's latest reported position against the configured checkpoint radius, enforces a minimum travel interval between legs, and calculates the reward itself. The client cannot choose a reward amount or directly change the wallet balance. The current server also provides a vehicle dealership, persistent garage ownership, property purchase/active-home selection, nearby credit transfers, and cooperative Courier/Taxi jobs for teams of up to four players. See [ECONOMY_AND_GROUP_JOBS.md](../Docs/ECONOMY_AND_GROUP_JOBS.md) for catalog prices, locations, protocol, and scene setup.

After login/join and after each job action, the server sends a `careerState` message containing the wallet balance and current job progress. Job progress survives reconnects and server restarts because it is stored with the career record.

Important prototype boundary: movement positions are still reported by the client. Checkpoint distance validation is useful for private prototype flows but is **not cheat-resistant authoritative movement**. Do not treat job payouts as secure public-economy transactions until movement validation and a transactional database are implemented. IR Credits can also be spent on the catalogued vehicles and properties or transferred to another nearby online player. These are prototype credits only; they have no real-money value.

Supported WebSocket requests:

```json
{"type":"job","action":"start","jobId":"courier"}
{"type":"job","action":"complete","objectiveId":"courier_north"}
{"type":"job","action":"cancel"}
```

Canceling a job discards its unfinished route progress and pays no additional reward.

## Keepalive

Send `{"type":"ping"}`; the server replies with `{"type":"pong", ...}`.

## Persistence and limitations

The server stores account credentials in `accounts.json`, player appearances in `player-skins.json`, career/wallet/job progress, owned vehicles/properties, bag item stacks and each property's private storage in `player-careers.json`, and fixed-category player reports in `moderation-reports.json`, and fictional SIM assignments in `player-phone-numbers.json`, game driving licences in `player-driver-licenses.json`, and Finstagram profile/post metadata in `finstagram.json` with JPEGs under `finstagram-media/`, all under the configured data directory. These files use atomic replacement and the Docker deployment must mount persistent storage at `/app/data`. Active bearer sessions and player positions are held only in memory and must be renewed/rebuilt after a server restart.

These JSON stores are for a small prototype on one server instance. They are not a multi-server database. Wallet credits, purchases, vehicle/property ownership, item stacks, individual job/mission progress, SIM numbers, Finstagram posts and issued game driving licenses are persisted, but the cooperative group roster is in memory only. Player movement is checked against elapsed time and bounded speed envelopes, and rejected teleports are corrected to the last accepted server position; character collision and full physics remain client-side. Vehicle transforms are relayed to remote clients as visual-only objects; collision and physics remain client-side, and spawned-world car state is in memory only. Homes are purchase-only in this build; no interior entry is available. Server-authoritative health, hunger, hydration and energy are persisted in the career record. Hunger, hydration and energy decay in five-minute elapsed-time buckets; health decreases slowly only after hunger or hydration has remained at zero. Bottled water restores hydration, snacks restore hunger and energy, first-aid kits restore health, and the reusable flashlight remains available through the bag. Before public launch or horizontal scaling, migrate to a managed database such as PostgreSQL with backups and tested restore procedures.

## Not implemented yet

- A production cloud host is not selected or deployed. Use [the 09:00–21:00 host timer guide](../deploy/cloud/SCHEDULE_9_TO_21.md) on a separate Linux VM; GitHub Actions is CI, not a long-running game host.

This is **not a production-ready public server**. It does not yet include:

- Email verification, password recovery, account deletion, or parental/privacy settings.
- A production database, full clothing/equipment slots, first-aid and vehicle-repair item effects, home furnishing/rent/sharing, gangs, and a multi-server economy.
- Complete authoritative movement and vehicle physics/collision; current vehicle transform relay is client-reported and only performs basic speed/displacement checks.
- LiveKit credentials, a hosted LiveKit media server, and Unity/device verification have not been supplied; without them, real voice sessions cannot connect.
- Production moderation, moderator dashboard, account bans, and staffed abuse review. Reports are stored as account IDs and fixed categories only; there is no reviewer workflow or moderation service yet.
- Horizontal scaling, matchmaking, monitoring/alerts, and load-test results.

Voice is optional and should remain private during the prototype. Push-to-talk is the default, local mute and a fixed-category report action are available, and voice is not recorded. Do not enable public voice until a real moderation/review process and privacy controls exist.

See [the server protocol](../Docs/SERVER_PROTOCOL.md), [account authentication](../Docs/ACCOUNT_AUTHENTICATION.md), [online hosting architecture](../Docs/ONLINE_HOSTING_ARCHITECTURE.md), and [deployment checklist](../Docs/DEPLOYMENT_CHECKLIST.md).
