# Game Server Protocol v1 (Prototype)

Transport: WebSocket text frames with JSON payloads. Endpoint: `/ws`.

The server is a private development prototype, not a released public API. Accounts are authenticated over HTTP first. The server assigns player IDs and display names from the account profile.

## Authentication

### Register

`POST /api/auth/register`

```json
{"userName":"player_01","displayName":"Player One","password":"a-long-private-password"}
```

### Login

`POST /api/auth/login`

```json
{"userName":"player_01","password":"a-long-private-password"}
```

Both return `sessionToken`, `expiresAtUtc`, and `profile`. Send `Authorization: Bearer <sessionToken>` to `GET /api/me` and `POST /api/auth/logout`.

Sessions last 12 hours and are currently held in memory. A server restart invalidates sessions; the account profile remains in the persistent account file.

## HTTP voice session

After the authenticated player has joined the game over `/ws`, request a short-lived LiveKit token:

```http
GET /api/voice/session
Authorization: Bearer <sessionToken>
```

The response contains `serverUrl`, `participantToken`, `roomName`, `expiresAtUtc`, `proximityRadius`, and `autoSubscribe`. Tokens expire after two minutes and grant access only to the requesting account's private voice room. A voice token is not the game account token and must not be stored in Git or printed in logs.

## Player report

Send a fixed-category report to `POST /api/moderation/report` with the game bearer token:

```json
{"targetPlayerId":"<online-player-guid>","category":"harassment","source":"voice"}
```

Allowed categories are `harassment`, `privacy`, `spam`, and `other`; source is `voice` or `chat`. The target must be online, in the same world/interior, and within 35 units for voice reports or 60 units for chat reports. A reporter may submit one report every 15 seconds. Reports store account IDs and fixed categories only; no message or audio content is attached.

## Client to server

### Join

Send the session token from register/login. Do not send a player ID or display name; the server obtains both from the account.

```json
{"type":"join","sessionToken":"<session-token>"}
```

### Move

```json
{"type":"move","x":1.0,"y":0.0,"z":2.0,"heading":90.0,"worldId":"main","interiorId":"outdoor"}
```

The current prototype enables only `main/outdoor`. The server rejects invented world or interior IDs with `area_not_available`; future area transitions must be authorized by server-side world logic, not selected freely by the client.

### Emote

```json
{"type":"emote","emoteId":"sit"}
```

Prototype emotes: `sit`, `stand`, `wave`, `greet`, `clap`, `cheer`, `dance`, and `point`.

### Nearby text chat

Send a short plain-text message. The server uses the authenticated player's current position and area; the client cannot choose a recipient or radius.

```json
{"type":"chat","text":"Hello nearby players"}
```

Messages are limited to 180 characters and one per 1.2 seconds per player. The server removes control and bidirectional override characters while preserving ordinary Unicode text (including Persian zero-width non-joiner). A chatMessage event is echoed to the sender and sent to other connected players within 60 world units in the same world/interior.

### Choose a player skin

Only the six built-in prototype IDs are accepted. The server stores the choice for the authenticated account and sends the update to other connected players.

```json
{"type":"skin","skinId":"forest"}
```

Allowed IDs: `urban_blue`, `urban_red`, `forest`, `sand`, `graphite`, and `violet`. Skin changes are limited to one per second. A successful sender receives `skinUpdated`; other players receive `playerSkinChanged` with the updated player state.

### Jobs and wallet

Every joined player receives a `careerState` message after `welcome`. The nested `career` object includes `walletBalance`, `activeJobId`, `activeJobTitle`, `nextObjectiveIndex`, `objectiveCount`, `nextObjectiveId`, `nextObjectiveDescription`, checkpoint coordinates/radius, the next objective availability time, and `completedJobs`.

Start one of the available jobs near its depot:

```json
{"type":"job","action":"start","jobId":"courier"}
```

The other starter job is `taxi`. Only one job may be active at a time.

Complete the current route checkpoint:

```json
{"type":"job","action":"complete","objectiveId":"courier_north"}
```

The server accepts only the expected next objective, verifies that the latest reported player position is within its configured radius, and enforces a minimum travel interval. It computes the reward on the server and returns an updated `careerState` with `rewardPaid`. Clients must never send a reward amount or a wallet balance.

Cancel the active route:

```json
{"type":"job","action":"cancel"}
```

The first career record receives 250 IR Credits. Courier pays 60/75/95 Credits across three checkpoints; Taxi pays 70/85/105. Active progress and wallet balance are stored in `player-careers.json`.

Prototype limitation: the current server still trusts client-reported movement coordinates. Distance checks and delays do not make this a secure competitive economy. Do not treat credits as real money or enable public rewards until movement is server-authoritative and the economy is backed by a transactional database.

### Keepalive

```json
{"type":"ping"}
```

## Server to client

- `welcome`: server-issued account/player ID and initial player state.
- `worldSnapshot`: players already connected.
- `playerJoined`: a player entered the session.
- `playerLeft`: a player disconnected.
- `playerMoved`: an accepted position update.
- `playerEmote`: a nearby player started/stopped an emote.
- `playerSkinChanged`: a player changed their saved appearance.
- `skinUpdated`: the server saved the current player's selected appearance.
- `chatMessage`: a nearby text message, containing the sender's server-issued player ID/display name and sanitized text.
- `careerState`: current server-persisted wallet and job progress; includes `rewardPaid`, `jobCompleted`, and an optional `notice` after job actions.
- `pong`: keepalive response.
- `error`: a protocol, validation, authentication, or rate-limit error.

## Limits

- Maximum JSON message size: 8 KiB.
- Maximum position update rate: 20 per second per connection.
- Default player cap: 5.
- Configurable player cap is clamped to 1–50, but 50-player performance has not been tested or guaranteed.
- Emotes are sent only within 80 world units and the same world/interior.
- Text chat is sent only within 60 world units and the same world/interior; each player is limited to one message every 1.2 seconds.
- Voice uses one private LiveKit room per player; the server forwards microphone tracks only to players within 35 world units and the same world/interior.
- Voice join tokens expire after two minutes and require an active game connection.
- Player reports are rate-limited to one per 15 seconds per reporter and are accepted only for nearby players in the matching game area.
- Job actions are rate-limited per player; only the next objective ID can be completed and each route leg has a minimum elapsed time.
- Authentication endpoints are limited to 8 requests per minute per observed client IP.
- One active WebSocket session per account.
- Server sends have a two-second deadline per recipient. A socket that cannot accept a message is removed so it cannot hold up broadcasts to other players.

## Voice deployment

The LiveKit server is external to this repository's Compose stack. Set `LIVEKIT_URL`, `LIVEKIT_API_KEY`, and `LIVEKIT_API_SECRET` on the game server. The API secret stays server-side; the Android client receives only a short-lived participant token for its private room.

## Service health

- `GET /health` is a liveness check.
- `GET /ready` performs a small write probe in the configured account data directory and returns HTTP 503 when that storage is not writable.

## Security and persistence notes

- Account passwords are stored as PBKDF2-HMAC-SHA256 hashes with individual random salts.
- Only a hash of each live session token is held in server memory.
- Each connected player stores only that session fingerprint. After logout or expiry, subsequent client commands are rejected; an outbound broadcast also detects and removes an inactive session.
- Account profiles are persisted to `accounts.json`; player appearance choices are persisted separately to `player-skins.json`; wallet and job progress are persisted to `player-careers.json`. All files must live on persistent storage. Active sessions are invalidated when the server restarts.
- Position is still client-reported. This is not sufficient anti-cheat protection for a public game.
- The JSON account file is only suitable for a single small prototype instance. Move to a real database before scaling.

## Remaining protocol work

- Account recovery and stronger account lifecycle controls.
- Server-authoritative movement, vehicle ownership, and vehicle physics validation.
- Spatial interest management for player and vehicle state.
- Proximity voice through a separate voice service, driven by trusted server position/area updates.
- Moderation events: mute, block, report, and server-side enforcement.
