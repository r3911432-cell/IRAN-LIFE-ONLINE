# City economy, ownership and cooperative jobs

This document describes the dealership, garage, property ownership, player-to-player credit transfers, and cooperative job prototype.

## Currency and persistence

All prices use **IR Credits**, an in-game prototype currency with no real-money value, purchase, or cash-out support. New career records start with 250 credits. Wallet balance, owned vehicle IDs, the selected vehicle, owned property IDs, the selected home, and individual job progress are saved together in `player-careers.json`.

Purchases and two-player transfers update the same career store under one file lock. A failed file save restores the previous balances and ownership records. The JSON file is for one small server instance; use a transactional database before public release or multiple server replicas.

## Ten Isfahan job routes

The individual work board now exposes ten server-priced, server-owned routes:

| Job ID | Role | Typical task |
| --- | --- | --- |
| `courier` | Courier Driver | Parcel pickup and three deliveries |
| `taxi` | Taxi Driver | Passenger pickup and three drop-offs |
| `bus_driver` | City Bus Driver | Serve three public bus stops |
| `mechanic` | Roadside Mechanic | Visit three roadside service calls |
| `tour_guide` | Historic City Guide | Visit three heritage-viewing points |
| `city_cleaner` | City Cleaner | Service three public-space cleanup points |
| `postal_worker` | Postal Worker | Deliver three registered letters |
| `farm_worker` | Farm Worker | Collect and deliver produce crates |
| `warehouse_worker` | Warehouse Worker | Confirm three warehouse loading bays |
| `airport_ground_crew` | Airport Ground Crew | Complete three airport apron service checks |

Each route has a unique depot and three unique ordered objectives in `JobCatalog`. The client work board presents all ten options. Each checkpoint is checked against the server's objective order, location radius and minimum elapsed time. The airport is a ground-service district only: the prototype does not implement flights or travel to other cities.

The current route coordinates are for the small Isfahan gameplay blockout. They must be resurveyed and moved when the full district map and road network are assembled.

## Driving license

New accounts do not receive a driving license automatically. The player walks to the Isfahan driving school at `(-60, 0, 45)`, starts the test from the LICENSE panel, then enters the three checkpoint trigger volumes in order. The server verifies the order and minimum time for every checkpoint, persists the issued license in `player-driver-licenses.json`, and gates owned-car collection, Scooter Beroz recovery and vehicle movement. A license is a fictional game credential, not a real-world permit.

## Vehicle dealership and garage

The dealership is at world position `(5, 0, 7)` in `main/outdoor`. Purchase requests are accepted only within 18 world units of the dealership.

| Vehicle ID | Display name | Price |
| --- | --- | ---: |
| `compact_sedan` | Compact Sedan | 900 CR |
| `family_sedan` | Family Sedan | 1,800 CR |
| `utility_pickup` | Utility Pickup | 2,500 CR |
| `city_taxi` | City Taxi | 3,200 CR |
| `executive_sedan` | Executive Sedan | 5,500 CR |

A successful purchase deducts the price and permanently adds the vehicle ID to the player's garage. The player can set any owned vehicle as the active vehicle. The dealership's garage collection request is accepted only near the dealership and only for a vehicle the account owns and has selected.

The server authorizes a vehicle ID, creates a shared-world network vehicle record, and broadcasts its spawn position. `OwnedVehicleSpawner` then looks up the corresponding `OwnedVehiclePrefabEntry` assigned in the Unity Inspector. Every entry must point to a complete, original or properly licensed 3D vehicle prefab with `PrototypeVehicleController`. **No vehicle art/model is bundled by this feature.** Missing prefab assignments result in a warning and no spawn; the client does not substitute cubes or primitive cars.

The owner drives the full local vehicle. `OwnedVehicleNetworkSync` sends its transform to the server at a capped rate; the server applies basic speed, bounds and displacement checks, then relays updates to everyone else. Other players see a smooth visual-only car through `RemoteOwnedVehicleView`; remote copies have no active vehicle physics or colliders and cannot be entered. A car is left in the shared world when its owner disconnects, is restored to connected clients through `vehicleSnapshot`, and can be stored again at the dealership. Spawned-world state is held in memory and is lost on server restart, while vehicle ownership remains persistent.

This is still client-reported movement, not server-authoritative vehicle simulation. It is not cheat-proof and does not provide authoritative collision, traffic, fuel, damage, or vehicle persistence across server restarts.

## Property office and owned homes

The estate office is at `(-5, 0, -7)` in `main/outdoor`. Purchase requests are accepted within 18 world units.

| Property ID | Display name | Price |
| --- | --- | ---: |
| `studio_apartment` | Studio Apartment | 4,000 CR |
| `family_house` | Family House | 9,000 CR |
| `garden_villa` | Garden Villa | 18,000 CR |

A purchased property remains in `ownedPropertyIds`; one owned property can be selected as the player's active home. The current map entrance points are:

| Property ID | Front entrance | Radius |
| --- | --- | ---: |
| `studio_apartment` | (-45, 0, 20) | 8 |
| `family_house` | (-65, 0, 20) | 8 |
| `garden_villa` | (-85, 0, 20) | 8 |

**For the current city build, homes are purchase-only.** Players can buy and select a property, but `enterProperty` is deliberately rejected with `home_entry_disabled`; house interiors are not open. The old interior loader and private-storage backend remain in source for a later update, but they are not accessible in this build. Furniture, rent, property sharing and multiple rooms are not included.

## Item store, bag and private home storage

The general store is located at `(20, 0, 20)` in `main/outdoor`; purchase requests are accepted within 18 world units. The server applies these prices and stack limits:

| Item ID | Display name | Price | Maximum stack |
| --- | --- | ---: | ---: |
| `bottled_water` | Bottled Water | 10 CR | 50 |
| `snack_pack` | Snack Pack | 15 CR | 50 |
| `flashlight` | Flashlight | 45 CR | 10 |
| `first_aid_kit` | First Aid Kit | 60 CR | 10 |
| `repair_kit` | Vehicle Repair Kit | 90 CR | 10 |
| `toolbox` | Mechanic Toolbox | 120 CR | 5 |

Each purchase request is limited to 1–20 units. Item prices and stack limits come from `InventoryCatalog`; the client cannot set them. The server debits the wallet and updates the bag in one persistent career-store operation.

Every owned home has a dormant private storage record with a capacity of 60 item units. Home entry is disabled in this build, so players cannot access those records through the game UI; the legacy deposit/withdraw backend is reserved for a later home-interior release. Bag stacks and stored home-storage records remain in `player-careers.json`.

`MobileInventoryPanel` builds the BAG interface for store purchases and PUT/TAKE actions. Items remain inventory records in this increment: using/consuming items, equipment slots, item durability, furnishing, rent and player-to-player item trading are not implemented.
## Player-to-player transfers

A transfer requires both players to be online in the same world/interior and within 12 world units. The sender enters the recipient's exact, unique display name and a whole-number amount from 1 to 100,000 credits. Ambiguous duplicate display names are rejected. Self-transfers, insufficient funds, negative values, and recipient wallet overflow are rejected.

The server determines both account IDs from authenticated live sessions. The client cannot nominate an arbitrary account ID or change either wallet balance. Both balances are written to the same career file transactionally before either player is told the transfer succeeded.

## Cooperative Courier and Taxi jobs

Teams support up to four online players. The leader creates a Courier or Taxi group at that job's depot, then invites nearby players by exact unique display name. Invitations expire after 60 seconds. The invited player must accept while within 20 world units of the leader. The team leader can start when at least two members are together within 30 units at the correct depot.

The team follows the same ordered route checkpoints and travel-time restrictions as the individual job. Any team member may submit the active checkpoint, but the server checks the submitting player's latest reported position, the expected objective ID and minimum travel time. The checkpoint reward is divided as evenly as possible among members; any remainder credits go to the first members in the team's order. The server persists all member wallet updates in one save operation. Each member's completed-job count increases when the last checkpoint is completed.

Members can leave. The leader may cancel the team route. On disconnect, the member is removed and a remaining member is promoted if necessary. Group membership and route progress are held in memory and are lost when the server restarts; any rewards already paid remain in each player's persistent wallet.

## Unity scene setup

Add the following runtime components once to the scene:

- `MobileCityServicesPanel`: builds the CITY panel, dealership, estate office, garage actions and credit-transfer form.
- `MobileInventoryPanel`: builds the BAG panel, general-store catalogue and current owned home's private storage.
- `OwnedVehicleSpawner`: assign the same `IranLifeOnlineClient` and add one `OwnedVehiclePrefabEntry` per vehicle ID. Assign a complete original/properly licensed 3D prefab for each ID. The component adds `OwnedVehicleNetworkSync` to the locally owned car and creates remote visual copies automatically.
- `OwnedPropertyInteriorLoader`: assign the shared client, local player root and `LocalPlayerNetworkSync`, then add a `PropertyInteriorPrefabEntry` for each property ID. Each entry must point to a complete original or properly licensed 3D interior prefab built around local origin.
- `MobileGroupJobPanel`: builds the TEAM JOB panel for creating teams, inviting/accepting players, starting routes and managing team membership.

Add `GroupJobCheckpointTrigger` to each group route checkpoint. Give every trigger its objective ID and a SphereCollider. Use the same coordinates and radii as the individual routes:

| Objective ID | Position | Radius |
| --- | --- | ---: |
| `courier_north` | (0, 0, 35) | 9 |
| `courier_east` | (35, 0, 0) | 9 |
| `courier_south` | (0, 0, -35) | 9 |
| `taxi_market` | (-35, 0, 0) | 9 |
| `taxi_station` | (0, 0, 35) | 9 |
| `taxi_square` | (0, 0, 0) | 10 |

The trigger detects the local player controller or a locally driven vehicle. The server remains the authority for which objective is next, distance, travel-time eligibility and rewards, subject to the client-position limitation below.

The `enterProperty` action is currently rejected with `home_entry_disabled`. Players may buy and select a home, but cannot enter it in this build.

## Protocol overview

Client requests use the authenticated WebSocket connection:

```json
{"type":"economy","action":"buyVehicle","vehicleId":"compact_sedan"}
{"type":"economy","action":"selectVehicle","vehicleId":"compact_sedan"}
{"type":"economy","action":"buyProperty","propertyId":"studio_apartment"}
{"type":"economy","action":"selectProperty","propertyId":"studio_apartment"}
{"type":"economy","action":"enterProperty"}
{"type":"economy","action":"exitProperty"}
{"type":"economy","action":"spawnVehicle"}
{"type":"economy","action":"storeVehicle"}
{"type":"vehiclemove","vehicleNetworkId":"<server-issued-id>","x":26,"y":0,"z":7,"heading":90,"speedKph":24}
{"type":"economy","action":"transfer","recipientDisplayName":"Player Two","amount":100}
```

Cooperative-job actions:

```json
{"type":"groupjob","action":"create","jobId":"courier"}
{"type":"groupjob","action":"invite","targetDisplayName":"Player Two"}
{"type":"groupjob","action":"accept","groupId":"<group-id-from-invite>"}
{"type":"groupjob","action":"decline"}
{"type":"groupjob","action":"start"}
{"type":"groupjob","action":"complete","objectiveId":"courier_north"}
{"type":"groupjob","action":"leave"}
{"type":"groupjob","action":"cancel"}
```

The server sends `economyState` after join and after ownership or transfer changes, `vehicleSnapshot` to new joiners, `vehicleSpawned` / `vehicleMoved` / `vehicleDespawned` for shared cars, `vehicleStored` to the owner, `creditTransferReceived` to the recipient, `groupInvite` for invitations, and `groupJobState` / `groupNotice` for team status.

## Prototype safety and scaling limits

The server receives client-reported positions but bounds on-foot displacement by elapsed time and configured speed limits, validates seated-player position against the server-tracked owned vehicle, and corrects rejected movement to the last accepted server position. Character physics and vehicle physics are still client-side, so dealership proximity, transfers and checkpoint checks are not fully protected by authoritative simulation. Do not expose this economy as a public competitive service or treat IR Credits as real money.

The current data store is a single-instance JSON file. The group roster itself is in-memory only. Vehicle transforms are relayed to other clients as visual-only remote cars, but vehicle physics and collision are not server-authoritative; spawned-world car state is in memory only. Property area transitions and prefab loading are implemented in source, but actual interior art prefabs still need to be supplied and assigned. No Unity scene, art assets, production cloud service or Android APK are included in this increment.
