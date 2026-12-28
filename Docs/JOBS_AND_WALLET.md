# Jobs and wallet prototype

## Included features

The first career increment adds two starter jobs and a persistent in-game credit balance.

- **Courier Driver** (\`courier\`): complete three parcel deliveries. Payouts are 60, 75 and 95 IR Credits (230 total).
- **Taxi Driver** (\`taxi\`): complete three passenger drop-offs. Payouts are 70, 85 and 105 IR Credits (260 total).

A new career profile starts with 250 IR Credits. The wallet is an in-game prototype balance only; it is not real money and has no cash-out or transfer feature.

The server stores career records in \`player-careers.json\`. It includes wallet balance, active job ID, next objective index, last progress time and completed-job count. A persistent volume is required. The job and wallet state is restored after a reconnect or server restart.

## Scene setup

1. Add one \`MobileJobPanel\` component to a scene bootstrap object. It creates the JOBS board and the always-visible CASH indicator.
2. Create one GameObject for every objective listed below.
3. Add a \`JobCheckpointTrigger\` component to each objective object. It requires a SphereCollider and enables trigger mode automatically.
4. Set \`jobId\` and \`objectiveId\` exactly as listed in the route tables.
5. Keep the SphereCollider radius aligned with the server's objective radius: 9 Unity units by default, 10 for \`taxi_square\`.
6. Place the sphere center at the exact coordinates from the table. The game world and the server currently use the same prototype coordinate system.

A checkpoint accepts the local walking character or a locally driven vehicle. The trigger sends only the objective ID. The server checks whether the player has the matching active job, whether this is the next objective, whether enough time has passed, and whether the latest accepted position is inside the checkpoint radius.

## Job depots

| Job | Start ID | Depot position (X, Y, Z) | Start radius |
|---|---|---:|---:|
| Courier Driver | \`courier\` | (5, 0, 7) | 16 |
| Taxi Driver | \`taxi\` | (-5, 0, -7) | 16 |

Open the job board near the relevant depot and choose the matching job. The server rejects a start request when the player is too far from the depot or another job is already active.

## Courier Driver route

| Order | Objective ID | Checkpoint (X, Y, Z) | Reward |
|---:|---|---:|---:|
| 1 | \`courier_north\` | (0, 0, 35) | 60 CR |
| 2 | \`courier_east\` | (35, 0, 0) | 75 CR |
| 3 | \`courier_south\` | (0, 0, -35) | 95 CR |

Minimum elapsed time between job start/objectives: 6 seconds per leg.

## Taxi Driver route

| Order | Objective ID | Checkpoint (X, Y, Z) | Reward |
|---:|---|---:|---:|
| 1 | \`taxi_market\` | (-35, 0, 0) | 70 CR |
| 2 | \`taxi_station\` | (0, 0, 35) | 85 CR |
| 3 | \`taxi_square\` | (0, 0, 0) | 105 CR |

Minimum elapsed time between job start/objectives: 7 seconds per leg.

## WebSocket actions

Start:

\`\`\`json
{"type":"job","action":"start","jobId":"courier"}
\`\`\`

Complete the current checkpoint:

\`\`\`json
{"type":"job","action":"complete","objectiveId":"courier_north"}
\`\`\`

Cancel the active job:

\`\`\`json
{"type":"job","action":"cancel"}
\`\`\`

The client never supplies a payout or wallet balance. The server chooses the reward, updates the persistent record, and responds with \`careerState\`. The client reads the nested \`career\` object to update the wallet and job HUD. Each joined player receives a career snapshot after \`welcome\`.

## Important limitations

- The wallet supports starter credits and job payouts only. Shops, items, vehicle purchases, property and player-to-player transfers are not implemented.
- Job progress is one active route per player. Canceling a route discards unfinished progress; already paid checkpoint rewards remain in the wallet.
- Movement is still client-reported. The server checks reported positions against fixed checkpoints and adds a minimum travel interval, but this is not cheat-resistant movement or a secure public economy.
- The career store is a single-instance JSON prototype. Before public release or multiple server instances, migrate it to a transactional database with backups and restore procedures.
- No Unity scene, Android APK or device validation is included by adding these source files.
- Keep the prototype private while movement authority, database durability, moderation, and the rest of the public-game safety controls are unfinished.
