# Online hosting architecture

## Requirement

The shared game world must run on a **dedicated server in a cloud/data-center environment**. It must not depend on the developer's Android phone, personal computer, or home internet connection being turned on.

Players install the Android client and connect to the server. A player's device is a client only; it does not host the public world or act as the authoritative source of shared game state.

## Planned layout

```text
Android phones
      |
      | authenticated game connection
      v
Cloud-hosted dedicated game server
      |
      +---- Persistent database
      |       players, balances, vehicles, houses, garages
      |
      +---- Monitoring, logs and backups
```

The dedicated game server should be authoritative for shared actions and state. Clients send requests; the server validates them and broadcasts accepted updates. This is important for preventing simple client-side cheating and inconsistent ownership records.

## Persistence

Store long-lived data outside the server process:
- player accounts and character data
- balances and transaction records
- vehicle ownership and garage contents
- house ownership and property state
- gang membership and other persistent world data

Use regular backups and test restoration before the public launch. Never rely on in-memory game-server state as the only copy of ownership or economy data.

## Hosting and deployment

The hosting provider has **not** been chosen. We should first prove a small 2–5-player prototype, then compare managed game-server hosting and a cloud virtual server based on latency for the intended players, Android/network requirements, cost, backups, security, and ability to run the selected server build.

The target of 50 simultaneous players is a performance goal, not a promise. It requires load testing and profiling before it can be advertised.

GitHub stores source code and can run build/deployment automation; GitHub itself is not the always-on game server. A future deployment pipeline may publish a tested server build to the selected host, but the live server must run independently of the developer's device.

## Operational note

A cloud-hosted server still needs an account, configuration, updates, monitoring, and recurring payment. It removes the need to run the server on a personal device; it does not make hosting free or maintenance-free. The provider and budget will be decided later, before any paid deployment.
