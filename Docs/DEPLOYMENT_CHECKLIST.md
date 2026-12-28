# Server deployment checklist

This is a checklist for a later private test deployment. No cloud account, service, or paid hosting has been selected or created.

## Container build

Build from the repository root:

```bash
docker build -f Server/Dockerfile -t iran-life-online-server .
```

For local testing, mount a persistent data directory:

```powershell
New-Item -ItemType Directory -Force server-data | Out-Null
docker run --rm -p 8080:8080 -v "${PWD}/server-data:/app/data" -e GameServer__DataDirectory=/app/data iran-life-online-server
```

Check `http://localhost:8080/health` and `http://localhost:8080/status`. Use HTTPS for authentication and WSS for remote game connections.

## Stored data

The prototype stores account profiles/password hashes in `accounts.json`, player careers/wallet/items/jobs in `player-careers.json`, driver licenses in `player-driver-licenses.json`, fictional SIM assignments in `player-phone-numbers.json`, moderation report metadata in `moderation-reports.json`, Finstagram metadata in `finstagram.json` and JPEGs in `finstagram-media/`. Mount the configured data directory to persistent storage. Active login sessions, phone calls, current player positions, spawned-world vehicle state and cooperative group state are in memory and reset on server restart.

This JSON store is for one small server instance only. Before public release or multiple server instances, migrate accounts and world data to a managed database such as PostgreSQL and test backup restoration.

## 30-player configuration and daily schedule

The Compose example defaults to `GAME_SERVER_MAX_PLAYERS=30`. CI connects 30 authenticated clients and verifies that the 31st is rejected. This is a connection integration test, not a long-duration CPU/memory/network benchmark or a guarantee that every VM can sustain 30 players.

For a daily 09:00–21:00 window, follow [the systemd host timer guide](../deploy/cloud/SCHEDULE_9_TO_21.md). The timers run on a separate Linux VM and use that host's local timezone. They do not run the game server on GitHub Actions. No VM, provider, domain or live server has been provisioned yet.

## Before selecting a host

Choose a provider only after comparing:
- WebSocket support and stable TCP connections.
- Location/latency for the intended player community.
- Persistent disk or managed database support.
- Secret/environment-variable management.
- Logs, monitoring, restart policy, backups, and access controls.
- Monthly cost and the ability to cancel without losing project data.

GitHub stores the source and runs CI. It is not the always-on game host.

## Before any public test

Do not expose the current prototype publicly. The following are still required:

- HTTPS/WSS, TLS termination, and trusted-proxy configuration.
- Email verification, password recovery, account deletion, and appropriate privacy controls.
- Server-authoritative movement and vehicle validation.
- Production database, backups, and tested restore procedures.
- Abuse controls, moderation, mute/block/report workflows, and account bans.
- Proximity voice implemented as a separate service, opt-in and push-to-talk by default, with no voice recording by default.
- Sustained load tests on the chosen VM before opening the server to a group of 30.
- A production moderation plan and review workflow before enabling public phone/social features.

The current game-world positions and active players are in memory. Restarting the process disconnects players and resets their live positions. Persistent account records survive only when the configured data directory is on persistent storage.
