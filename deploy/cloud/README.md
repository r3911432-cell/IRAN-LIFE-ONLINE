# Cloud deployment package

This is a deployment template, not a live server. It runs the ASP.NET Core game server on a private Docker network and puts Caddy in front of it for HTTPS and WSS.

## Before using it

- Get parent/guardian approval before creating a cloud account or paying for hosting.
- Choose a host in a region that is reachable by all intended testers.
- Point a DNS A record (and AAAA only if IPv6 is configured) for the chosen domain to the host.
- Allow inbound TCP 80/443 and UDP 443 in the cloud firewall.
- Install Docker Engine and the Docker Compose plugin on the host.
- Keep the repository private or restrict access to the deployment machine.
- Do not put credentials in Git, in the Android app, or in this folder's tracked files.

## First setup

1. Copy `.env.example` to `.env`.
2. Replace `DOMAIN` with the DNS name you control.
3. Keep `GAME_SERVER_MAX_PLAYERS=5` for the first private test.
4. From this directory, run:

```sh
docker compose config
docker compose up -d --build
docker compose ps
docker compose logs --tail=100
```

Caddy obtains and renews the HTTPS certificate when the public DNS and firewall are correct. Unity clients must use `https://your-domain`; the Unity adapter converts that endpoint to WSS for the game connection. The game server's port 8080 is not published to the public internet.

## Optional proximity voice service

The game server can issue short-lived LiveKit room tokens when all three settings are supplied in the untracked `.env` file:

- `LIVEKIT_URL`: the LiveKit WebSocket endpoint, beginning with `wss://`.
- `LIVEKIT_API_KEY`: the server-side LiveKit API key.
- `LIVEKIT_API_SECRET`: the matching server-side API secret (at least 32 UTF-8 bytes).

The repository Compose template does **not** deploy a LiveKit media server. This implementation uses LiveKit's `ForwardParticipant` API, which is available only on LiveKit Cloud or Private Cloud. A standard self-hosted LiveKit OSS server does not provide that forwarding feature. Use a configured LiveKit Cloud or Private Cloud project; do not assume a generic self-hosted instance will support this proximity-routing implementation. The game server only receives the LiveKit control-plane URL and signs two-minute participant tokens; never copy the API secret into Unity, Android, Git, screenshots, or chat messages.

The voice coordinator creates one private room per game account and forwards a microphone track only while the server's latest accepted positions place the two players within 35 game-world units in the same world/interior. Players cannot choose a room or listener list. When push-to-talk is released, the client unpublishes its microphone track. The voice system is optional; the game remains playable without these settings.

Keep the first voice group private. The report endpoint stores fixed report categories and account IDs only; this project still has no moderator dashboard or staffed review workflow, so it is not ready for public voice or public open registration.

## Persistence and backup

The `server-data` Docker volume stores `accounts.json`, `player-skins.json`, and `moderation-reports.json` for accounts, appearances and fixed-category player reports. The `caddy-data` volume stores TLS certificates and Caddy state. Back up these volumes regularly and test restoring them to a separate host before relying on them.

The current data store supports one server instance only. It is not PostgreSQL and does not provide multi-instance writes, automated account backups, or a full persistent game economy. Do not scale the server horizontally yet.

## Trusted reverse proxy

Caddy is assigned the fixed private address `172.30.0.2` on the isolated `172.30.0.0/24` Docker network. ASP.NET Core trusts forwarded client address/protocol headers only from that private network. Do not publish port 8080 or attach untrusted containers to this network.

## Operational limits

The Compose template limits the server container to 1 CPU and 512 MiB memory, starts it with a non-privileged identity from the image, drops Linux capabilities, and restarts it unless stopped. These are conservative prototype defaults, not performance guarantees. Measure CPU, memory, latency, reconnects, and database growth before increasing player capacity.

Stop the test with `docker compose down`. This does not delete persistent volumes. Removing volumes is destructive and must only be done after a verified backup.
