# IRAN-LIFE-ONLINE Dedicated Server

This is a private-development server prototype for the Android multiplayer project. It is not a public production service yet.

## Implemented in this branch

- Liveness (`/health`), storage-aware readiness (`/ready`), and player status (`/status`) endpoints.
- Account registration and login with per-account credentials.
- Passwords are stored as PBKDF2-HMAC-SHA256 hashes with individual random salts, never as plaintext.
- Random 12-hour bearer sessions; only a hash of each active token is kept in server memory.
- Account profiles are stored in an atomic JSON file outside the web root.
- Authentication endpoints are rate-limited per remote IP.
- WebSocket player presence, position messages with basic validation/rate limits, nearby synchronized emote events, persistent player-skin updates, and nearby text chat (`sit`, `stand`, `wave`, `greet`, `clap`, `cheer`, `dance`, `point`).
- Broadcast failures from disconnected clients are isolated so one stale socket does not abort unrelated player events; incomplete join handshakes release their reserved player slot.
- The current prototype accepts only the server-enabled `main/outdoor` area; clients cannot invent arbitrary world/interior IDs.
- One active game connection per account.
- Connected players retain only a SHA-256 session fingerprint; after logout or expiry, the next client command is rejected and the next outbound broadcast removes the inactive player.
- A two-second per-client send deadline; clients with stale or blocked WebSocket sends are removed without stalling unrelated broadcasts.
- Docker packaging and automated account-persistence smoke tests.

The server is designed to run on a separate host. Android devices connect as clients and do not host the shared world.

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
- `GET /ready` — checks that the account data directory can accept writes; returns HTTP 503 when storage is unavailable.
- `GET /status` — current connected-player count and prototype feature list.
- `POST /api/auth/register` — create an account.
- `POST /api/auth/login` — create a new 12-hour session.
- `GET /api/me` — get the signed-in account profile.
- `POST /api/auth/logout` — revoke the current session.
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

## Player appearance

Send `{"type":"skin","skinId":"forest"}` to save one of the six supported colour variants. The server validates the ID, stores it for the authenticated account in `player-skins.json`, and broadcasts `playerSkinChanged` to other connected players. The saved appearance is included in future join snapshots.

## Keepalive

Send `{"type":"ping"}`; the server replies with `{"type":"pong", ...}`.

## Persistence and limitations

The current account store writes `accounts.json` using an atomic replace. Mount persistent storage at `/app/data` when running the Docker image. Account records survive a restart, but active bearer sessions are held only in memory and must be renewed by logging in after a restart.

This single-file JSON store is for a small prototype on one server instance. It is not a multi-server database and does not yet store money, vehicle ownership, houses, garages, or other game-world state. Before public launch or horizontal scaling, migrate to a managed database such as PostgreSQL with backups and tested restore procedures.

## Not implemented yet

This is **not a production-ready public server**. It does not yet include:

- Email verification, password recovery, account deletion, or parental/privacy settings.
- A persistent database for economy, vehicles, houses, garages, or gangs.
- Complete authoritative movement and vehicle simulation.
- Proximity voice transport (still disabled; see [the voice-chat design](../Docs/PROXIMITY_VOICE_CHAT_DESIGN.md)). A `voice` message currently returns `voice_not_ready`.
- Production moderation, reporting workflow, account bans, and anti-abuse review.
- Horizontal scaling, matchmaking, monitoring/alerts, and load-test results.

Voice chat is planned as a separate real-time service. It must be optional, use push-to-talk initially, and provide mute/block/report controls. Do not record voice by default. Keep tests private and limited to people you know.

See [the server protocol](../Docs/SERVER_PROTOCOL.md), [account authentication](../Docs/ACCOUNT_AUTHENTICATION.md), [online hosting architecture](../Docs/ONLINE_HOSTING_ARCHITECTURE.md), and [deployment checklist](../Docs/DEPLOYMENT_CHECKLIST.md).
