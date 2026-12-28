# IRAN LIFE ONLINE — Architecture

## Project direction
A small online prototype first, expanding toward the larger Iranian-life game. The initial target is 2–5 players in one small shared area. The longer-term design target is up to 50 players, subject to load testing and hosting capacity.

## Repository layout
- `game/`: Unity game client and gameplay code.
- `server/`: authoritative multiplayer server.
- `android/`: Android build configuration and touch-input integration.
- `assets/`: original or properly licensed game assets only.
- `docs/`: architecture, setup, protocol and release notes.
- `.github/workflows/`: automated checks and Android build jobs.

## Multiplayer responsibilities
The server owns room membership, player identity within a session, movement snapshots, emote events and proximity calculations. Clients render the world and send input; they must not be trusted to decide other players' authoritative state.

## Voice chat
Voice is proximity-based: a client may transmit while connected to a room, but the server forwards audio only to nearby players in that room. Voice transport should use WebRTC/UDP-capable infrastructure where available; GitHub Actions is not a voice or game-server host. The prototype must include a mute control and must not store voice recordings.

## Emotes
Emotes are small network events (for example: sit, wave, idle gesture), not continuous animation streams. The server validates the emote identifier and broadcasts it to players in the same room.

## Hosting and GitHub's role
GitHub stores source code, issues, releases and build workflows. GitHub Actions can run automated builds and tests, but hosted runners are temporary jobs and cannot serve as a reliable 9 AM–9 PM multiplayer server. A separate game-server host is required for live sessions. The scheduled workflow may build or publish a release at set times; it must not be presented as a running game server.

## First milestone
1. Establish clean project folders and build automation.
2. Import only the permitted SanAndreasUnity code/dependencies after reviewing its license and dependency list.
3. Keep all GTA/Rockstar proprietary assets out of this repository.
4. Implement a small test map, player movement and a drivable vehicle.
5. Add room-based multiplayer for 2–5 players.
6. Add emote replication, then proximity voice.
7. Test performance before raising the player target.

## Security and operations
- Never commit passwords, tokens, private keys or server credentials.
- Keep server secrets in the hosting provider's secret manager.
- Validate message sizes, rates, room membership and player actions server-side.
- Use TLS for public connections.
