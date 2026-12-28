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

## Persistence and backup

The `server-data` Docker volume stores the current JSON account file. The `caddy-data` volume stores TLS certificates and Caddy state. Back up these volumes regularly and test restoring them to a separate host before relying on them.

The current data store supports one server instance only. It is not PostgreSQL and does not provide multi-instance writes, automated account backups, or a full persistent game economy. Do not scale the server horizontally yet.

## Trusted reverse proxy

Caddy is assigned the fixed private address `172.30.0.2` on the isolated `172.30.0.0/24` Docker network. ASP.NET Core trusts forwarded client address/protocol headers only from that private network. Do not publish port 8080 or attach untrusted containers to this network.

## Operational limits

The Compose template limits the server container to 1 CPU and 512 MiB memory, starts it with a non-privileged identity from the image, drops Linux capabilities, and restarts it unless stopped. These are conservative prototype defaults, not performance guarantees. Measure CPU, memory, latency, reconnects, and database growth before increasing player capacity.

Stop the test with `docker compose down`. This does not delete persistent volumes. Removing volumes is destructive and must only be done after a verified backup.
