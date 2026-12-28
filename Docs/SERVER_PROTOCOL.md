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
- `pong`: keepalive response.
- `error`: a protocol, validation, authentication, or rate-limit error.

## Limits

- Maximum JSON message size: 8 KiB.
- Maximum position update rate: 20 per second per connection.
- Default player cap: 5.
- Configurable player cap is clamped to 1–50, but 50-player performance has not been tested or guaranteed.
- Emotes are sent only within 80 world units and the same world/interior.
- Text chat is sent only within 60 world units and the same world/interior; each player is limited to one message every 1.2 seconds.
- Authentication endpoints are limited to 8 requests per minute per observed client IP.
- One active WebSocket session per account.
- Server sends have a two-second deadline per recipient. A socket that cannot accept a message is removed so it cannot hold up broadcasts to other players.

## Service health

- `GET /health` is a liveness check.
- `GET /ready` performs a small write probe in the configured account data directory and returns HTTP 503 when that storage is not writable.

## Security and persistence notes

- Account passwords are stored as PBKDF2-HMAC-SHA256 hashes with individual random salts.
- Only a hash of each live session token is held in server memory.
- Each connected player stores only that session fingerprint. After logout or expiry, subsequent client commands are rejected; an outbound broadcast also detects and removes an inactive session.
- Account profiles are persisted to `accounts.json`; player appearance choices are persisted separately to `player-skins.json`. Both files must live on persistent storage. Active sessions are invalidated when the server restarts.
- Position is still client-reported. This is not sufficient anti-cheat protection for a public game.
- The JSON account file is only suitable for a single small prototype instance. Move to a real database before scaling.

## Planned protocol extensions

- Account recovery and stronger account lifecycle controls.
- Server-authoritative movement, vehicle ownership, and vehicle physics validation.
- Spatial interest management for player and vehicle state.
- Proximity voice through a separate voice service, driven by trusted server position/area updates.
- Moderation events: mute, block, report, and server-side enforcement.
