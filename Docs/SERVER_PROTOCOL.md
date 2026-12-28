# Game Server Protocol v1 (Prototype)

Transport: WebSocket text frames with JSON payloads. Endpoint: `/ws`.

This protocol is a development foundation, not a released public API. The server is authoritative for assigned player IDs and the accepted world/interior values. The first prototype still accepts client-reported positions; this is not sufficient anti-cheat protection for a public game.

## Client to server

### Join

```json
{"type":"join","accessToken":"<private-test-token>","displayName":"TestPlayer"}
```

### Move

```json
{"type":"move","x":1.0,"y":0.0,"z":2.0,"heading":90.0,"worldId":"main","interiorId":"outdoor"}
```

### Emote

```json
{"type":"emote","emoteId":"sit"}
```

Prototype emotes: `sit`, `stand`, `wave`, `greet`.

### Keepalive

```json
{"type":"ping"}
```

## Server to client

- `welcome`: server-issued player ID and initial player state.
- `worldSnapshot`: players already connected.
- `playerJoined`: a player entered the session.
- `playerLeft`: a player disconnected.
- `playerMoved`: an accepted position update.
- `playerEmote`: a nearby player started/stopped an emote.
- `pong`: keepalive response.
- `error`: a protocol, validation, authentication, or rate-limit error.

## Limits

- Maximum JSON message size: 8 KiB.
- Maximum position update rate: 20 per second per connection.
- Default player cap: 5.
- Configurable player cap is clamped to 1–50, but 50-player performance has not been tested or guaranteed.
- Emotes are sent only within 80 world units and the same world/interior.

## Planned protocol extensions

- Authenticated account sessions with short-lived server-issued access tokens.
- Server-authoritative movement, vehicle ownership, and vehicle physics validation.
- Spatial interest management for player and vehicle state.
- Proximity voice through a separate voice service, driven by trusted server position/area updates.
- Moderation events: mute, block, report, and server-side enforcement.
