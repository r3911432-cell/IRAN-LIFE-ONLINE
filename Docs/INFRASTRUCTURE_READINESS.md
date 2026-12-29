# Infrastructure readiness and deployment gates

Status: deployment is not configured. This checklist prevents a local Docker smoke test from being mistaken for a live cloud game server.

## Current foundation
- ASP.NET Core WebSocket server project targeting .NET 10.
- Docker image definition.
- Cloud Docker Compose template with a private-only game-server port, persistent data volume, resource limits, and Caddy HTTPS/WSS reverse proxy.
- Forwarded client IP/protocol headers are trusted only from the fixed private reverse-proxy Docker subnet.
- GitHub Actions build and smoke-test workflow.
- Separate liveness and storage-write readiness endpoints covering account, career, city-law, and moderation-report persistence.
- Docker WebSocket integration checks for 30 simultaneous authenticated players, rejection of player 31, movement/emote delivery, normal disconnect cleanup, slot release, and reconnect with the same valid session; concurrent duplicate-registration checks.
- Bounded per-recipient WebSocket sends so a slow client cannot indefinitely stall a broadcast.
- Account prototype with salted password hashes and file-backed persistence.
- Authentication and two-client WebSocket integration tests in the CI workflow.
- Configurable player cap, clamped to 1–50. This is a configuration bound, not a capacity benchmark.

## Required before remote private testing
- [x] Prepare a provider-neutral Docker Compose/Caddy deployment template.
- [ ] Select a cloud host with a region suitable for the intended testers.
- [ ] Confirm parent/guardian approval for any account creation or recurring cost.
- [ ] Configure a persistent volume or managed PostgreSQL database.
- [ ] Configure HTTPS and WSS with valid certificates.
- [ ] Configure firewall rules to expose only required ports.
- [ ] Store secrets outside Git and rotate any development credentials.
- [ ] Set resource limits and restart policy.
- [ ] Add structured logs without passwords, session tokens, or voice content.
- [ ] Add basic CPU, memory, connection, and latency monitoring.
- [ ] Test restart, backup, restore, and reconnect behavior.
- [ ] Keep registration private and allow-list the small test group.

## Required before public launch
- [ ] Replace the JSON account store with PostgreSQL.
- [ ] Add account recovery, deletion, privacy controls, and moderation/report handling.
- [ ] Add server-authoritative movement and vehicle simulation.
- [ ] Add abuse detection and per-account limits.
- [ ] Add automated backup retention and restore drills.
- [ ] Add load tests and publish measured limits.
- [ ] Review data protection, age-appropriate safety, and voice provider settings.
- [ ] Complete Android security review and secure token storage.
- [ ] Add release signing and a reproducible Android build pipeline.

## Cost and ownership
The hosting provider, region, database provider, and monthly budget have not been selected. Do not deploy paid resources or create a recurring bill without explicit family approval. GitHub Actions builds source; it is not the always-on multiplayer host.

## Acceptance gate for the first cloud test
A private deployment is ready only when:
1. two to five allow-listed Android clients can connect from separate networks;
2. account authentication and WSS work end-to-end;
3. a restart does not lose account records;
4. `/health` and `/ready` report the expected service and storage state, and logs are observable without exposing credentials;
5. the service can be stopped and its persistent data backed up and restored.
