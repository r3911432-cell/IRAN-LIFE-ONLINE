# Server deployment checklist

This is a checklist for a later private test deployment. No cloud account, service, or paid hosting has been selected or created.

## Container build

Build from the repository root:

```bash
docker build -f Server/Dockerfile -t iran-life-online-server .
```

Run a local container for a private smoke test:

```bash
docker run --rm \
  -e GAME_SERVER_ACCESS_TOKEN="replace-with-a-long-random-private-test-token" \
  -e GameServer__MaxPlayers=5 \
  -p 8080:8080 \
  iran-life-online-server
```

Check `http://localhost:8080/health` and `http://localhost:8080/status`. Use a WSS URL behind TLS for any remote test.

## Before selecting a host

Choose a provider only after comparing:
- WebSocket support and stable TCP connections.
- Location/latency for the intended player community.
- A persistent disk or managed database for future account and world data.
- Secret/environment-variable management.
- Logs, monitoring, restart policy, backups, and access controls.
- Monthly cost and the ability to cancel without losing project data.

GitHub stores the source and runs CI. It is not the always-on game host.

## Before any public test

Do not expose the current prototype publicly. The following are still required:

- Individual account authentication and session expiry.
- TLS/WSS and strict origin/network configuration where applicable.
- Server-authoritative movement and vehicle validation.
- Durable database and tested backups.
- Abuse controls, moderation, mute/block/report workflows, and account bans.
- Proximity voice implemented as a separate service, opt-in and push-to-talk by default, with no voice recording by default.
- Load tests before increasing the configured player cap beyond the small prototype group.

The current server keeps connected-player state only in memory. Restarting it disconnects players and clears the active session list. It does not yet save account, money, vehicle, or property ownership.
