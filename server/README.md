# Multiplayer server

This folder is reserved for the authoritative online service.

## Planned prototype services
- Room creation and joining (2–5 players initially).
- Player presence and movement-state relay.
- Validated emote events.
- Proximity groups for voice routing.
- Heartbeats, disconnect cleanup and basic rate limits.

## Important hosting note
GitHub Actions is for builds, tests and scheduled automation. Its runners are temporary and are not a persistent game server. Do not use a scheduled Actions job as the live 9 AM–9 PM server. Deploy the server process to a dedicated game-server host when the first server implementation is ready.

No credentials belong in this directory or in Git history.
