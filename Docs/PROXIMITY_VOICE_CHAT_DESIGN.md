# Proximity voice chat: LiveKit prototype

## Current implementation state

The repository contains a LiveKit server adapter and a Unity runtime controller. This is an integration implementation, not a live/verified service: a LiveKit endpoint and server credentials still need to be configured, and no Unity build or device test has been performed.

The game-state WebSocket does not carry audio. It remains responsible for authenticated game presence, position updates and emotes. Audio is delivered by LiveKit WebRTC.

## Architecture

Each connected account receives a short-lived token for a private LiveKit room named from the account GUID. The GUID is used as the participant identity; display names, email addresses, account tokens and other personal data are not embedded in room names or participant metadata.

The server checks current game-server positions every two seconds. It only forwards a published microphone track from a player into the private room of another player when both players are in the same world/interior and within 35 game-world units. When the players move out of range, the server removes the forwarded participant. The client cannot choose a room, target listener or forwarding list. On disconnect, the server also removes the player's forwarded participant from affected destination rooms and deletes the player's private room, preventing stale voice entries from surviving the game session.

The token is valid for two minutes and grants room join, microphone publishing and receiving only inside the player's own private room. It does not grant room administration or data publishing. LiveKit API keys and secrets remain server-side.

## Unity client behavior

`MobileProximityVoiceController` builds the voice UI at runtime:

- **JOIN VOICE** requests an authenticated short-lived token and joins the player's private LiveKit room.
- **HOLD TO TALK** requests Android microphone permission only after a press. It captures and publishes audio only while the control is held. Releasing it unpublishes the microphone track.
- Remote audio is played through 3D Unity audio sources positioned from the current game-player state. The local audio source has a maximum distance of 35 world units.
- **MUTE LAST** mutes the currently active/last speaker locally on that device.
- **REPORT LAST** submits one of four fixed categories to the authenticated game server.

The Android plugin manifest declares microphone and audio-setting permissions. Microphone capture does not start when the voice panel opens or when joining a room.

## Server configuration

Set the following environment variables on the game server:

- `LIVEKIT_URL`: LiveKit secure WebSocket URL (`wss://...`).
- `LIVEKIT_API_KEY`: server-side API key.
- `LIVEKIT_API_SECRET`: matching secret; at least 32 UTF-8 bytes.

The deployment template passes these values into the game-server container, but it does not deploy LiveKit itself. This prototype uses LiveKit's `ForwardParticipant` API, which is a LiveKit Cloud feature. A standard self-hosted LiveKit OSS server does not support this forwarding path. Configure a LiveKit Cloud project. Do not put the API secret in Unity, Android, Git, screenshots, or player-visible configuration.

The authenticated `GET /api/voice/session` endpoint issues a two-minute token only after the account has joined the game server. `/status` exposes a `voiceConfigured` flag; this indicates server credentials are present, not that the external media service is reachable.

## Reports, safety and privacy

Reports are stored in `moderation-reports.json` with reporter ID, target ID, a fixed category, source type and creation time. The server accepts a report only when the target is online, in the same world/interior, and within the applicable voice (35 units) or chat (60 units) range. A reporter is limited to one report every 15 seconds.

The report store does not collect audio, chat text or attachments. This prototype does not have a moderator dashboard, reviewer workflow, account sanctions or staffed abuse response. Keep voice testing private with known participants; do not enable public voice until moderation, privacy and parental controls are ready.

Voice remains optional. There is no background microphone capture and no recording by default. Provide a clear way to leave voice and mute a player locally. The current report controls are a starting point, not a complete moderation system.

## Outstanding work

1. Configure a real LiveKit service and keep its API secret in the server's environment.
2. Add moderator review tools, mute/block persistence, account restrictions and a documented abuse-response process before public testing.
3. Validate two Android devices on separate networks, check Android microphone permission behavior, audio quality, proximity transitions, reconnects and battery/network impact.
4. Tune the 35-unit radius to the final world scale and measure latency before increasing player capacity.
