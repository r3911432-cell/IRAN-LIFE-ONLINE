# System architecture v1

Status: approved technical direction for the prototype. This describes intended boundaries; it does not claim cloud hosting or production services are deployed.

## Product constraints
- Android is the only player client.
- The shared world runs on a dedicated cloud/data-center server, never on a player's phone, PC, or home connection.
- Initial validation target: 2–5 known testers on different networks. The long-term goal is 50 concurrent players, subject to profiling and load tests.
- Third-person camera, player-driven movement and vehicles, no NPCs and no AI traffic in the initial game design.
- Province-scale Iranian setting; the province and final map pipeline remain open decisions.
- Use original or properly licensed assets. Do not redistribute GTA San Andreas game files, map, models, textures, sounds, or other proprietary content.

## Service boundaries
1. Android game client (Unity): rendering, input, local animation playback, interpolation, UI, secure credential handling. It is not authoritative for money, ownership, inventory, or accepted world state.
2. Game session service: authenticated WebSocket connections, player presence, world/area routing, authoritative actions, rate limits, and event fan-out.
3. Account and persistent-data service: account identity, character profile, balances, transactions, owned assets, property, garages, and gangs. PostgreSQL is the planned production store.
4. Voice service: separate WebRTC/SFU or managed voice provider. The game server supplies trusted area/position eligibility; it does not relay raw microphone audio.
5. Operations layer: deployment, secrets, TLS, health checks, metrics, structured logs, backups, restore drills, and alerting.

## Authority and message flow
- Client messages are requests, never proof that an action succeeded.
- Server validates identity, message size, rate, current state, world/interior, distance, and ownership before broadcasting or committing.
- The server sends accepted state changes with stable IDs and server timestamps.
- Client-reported transforms are acceptable only for the early movement prototype. Production movement and vehicle state must be validated by server-side rules and bounded movement checks.
- Every state-changing economy operation uses a database transaction and an idempotency key. A balance must never be directly set by a client.

## World and session model
- A player has one authenticated account and one active character in the prototype.
- World, interior, and instance IDs are server-validated identifiers.
- Presence is ephemeral. Account and persistent game state survive restarts.
- A server restart invalidates in-memory sessions; clients must authenticate again.
- The first deployment is a single game-server instance. Multi-instance routing and shared session state are deferred until the single-instance prototype is measured.

## Reliability and scaling gates
Before a 50-player claim:
- run repeatable 5, 10, 25, and 50-client load tests;
- measure server CPU, memory, network egress, message rate, and p95/p99 latency;
- test slow/disconnected clients and reconnect storms;
- test server restart and persistent-state recovery;
- verify that one slow recipient cannot stall broadcasts to all other players;
- profile Android frame time and memory on supported low-end devices.

## Security and privacy baseline
- HTTPS/WSS only for remote connections.
- Passwords are salted and hashed; bearer tokens are secrets and must not be logged or committed.
- Production secrets come from the host secret manager/environment, not source control.
- Apply per-IP and per-account throttling, message-size limits, server-side validation, and abuse monitoring.
- Voice is opt-in and push-to-talk initially. Provide mute, block, and report controls. Do not record voice by default.
- Do not expose public account registration until recovery, deletion, moderation, privacy, and abuse workflows are designed and tested.

## Explicit non-goals for this increment
No public deployment, no production database, no vehicle simulation, no economy, no proximity voice, no matchmaking, no claim of 50-player capacity, and no final map/assets. Those are later milestones with separate acceptance tests.
