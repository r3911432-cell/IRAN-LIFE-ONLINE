# Daily server window: 09:00–21:00

GitHub stores the source and runs builds. The dedicated multiplayer server must run on a separate cloud VM or dedicated host. GitHub-hosted Actions jobs are limited to six hours, and scheduled workflow runs can be delayed; they are not a persistent game-server host.

This repository includes systemd units that start the Docker Compose game server at 09:00 and stop it at 21:00 using the host's local timezone. The example uses **Asia/Tehran**.

## Host requirements

- A Linux cloud VM with systemd and Docker Engine + Compose plugin.
- A domain whose DNS A/AAAA record points to that VM.
- Persistent disk for the Docker `server-data` volume.
- The repository checked out at `/opt/iran-life-online`.
- A real `deploy/cloud/.env` file with the domain and server settings. Do not commit this file or any voice-service secret.

The configured cap is 30 simultaneous accounts. The CI test opens 30 WebSocket clients and verifies that the 31st is rejected. This is a connection-capacity integration test, **not** a sustained 30-player performance benchmark for a production VM. Run a longer load test and monitor CPU, memory, network and database I/O before inviting a public group.

## Install

1. Set the VM timezone to Tehran time, or change it to the timezone you actually want:

   ```bash
   sudo timedatectl set-timezone Asia/Tehran
   timedatectl
   ```

2. Check out the repository at `/opt/iran-life-online` and create `deploy/cloud/.env` from `.env.example`. Set `DOMAIN` to your real domain and keep `GAME_SERVER_MAX_PLAYERS=30`.

3. Validate the Compose file and persistent volume before enabling the timers:

   ```bash
   cd /opt/iran-life-online
   docker compose --env-file deploy/cloud/.env --file deploy/cloud/compose.yaml config
   docker compose --env-file deploy/cloud/.env --file deploy/cloud/compose.yaml up -d
   curl --fail https://YOUR_DOMAIN/health
   ```

4. Install and enable the four timer units:

   ```bash
   sudo cp deploy/cloud/systemd/iran-life-online-*.service /etc/systemd/system/
   sudo cp deploy/cloud/systemd/iran-life-online-*.timer /etc/systemd/system/
   sudo systemctl daemon-reload
   sudo systemctl enable --now iran-life-online-start.timer iran-life-online-stop.timer
   systemctl list-timers 'iran-life-online-*'
   ```

5. Confirm the storage volume is persistent. The stop unit uses `docker compose stop`, not `down -v`; it does not delete the named volumes.

To disable the daily window:

```bash
sudo systemctl disable --now iran-life-online-start.timer iran-life-online-stop.timer
```

## Important

- These timers control a host you rent or administer. They do not make GitHub itself host the game server.
- systemd uses the host's local timezone. Set it before enabling the timers.
- `Persistent=true` runs a missed timer when the host comes back online. Check the actual start/stop status with `systemctl status`.
- No cloud provider, VM, DNS domain, production database or real server has been selected or deployed in this repository yet.
- The server currently uses single-instance JSON storage. Do not run multiple server replicas against the same JSON files. Migrate to PostgreSQL/object storage before public scale.
