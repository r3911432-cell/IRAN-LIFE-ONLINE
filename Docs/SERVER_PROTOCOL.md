# Game Server Protocol v1 (Prototype)

Transport: WebSocket text frames with JSON payloads. Endpoint: `/ws`.

The server is a private development prototype, not a released public API. Accounts are authenticated over HTTP first. The server assigns player IDs and display names from the account profile.

## Authentication

### Register

`POST /api/auth/register`

```json
{"userName":"player_01","displayName":"Player One","password":"a-long-private-password"}
```

### Login

`POST /api/auth/login`

```json
{"userName":"player_01","password":"a-long-private-password"}
```

Both return `sessionToken`, `expiresAtUtc`, and `profile`. Send `Authorization: Bearer <sessionToken>` to `GET /api/me` and `POST /api/auth/logout`.

Sessions last 12 hours and are currently held in memory. A server restart invalidates sessions; the account profile remains in the persistent account file.

## HTTP voice session

After the authenticated player has joined the game over `/ws`, request a short-lived LiveKit token:

```http
GET /api/voice/session
Authorization: Bearer <sessionToken>
```

The response contains `serverUrl`, `participantToken`, `roomName`, `expiresAtUtc`, `proximityRadius`, and `autoSubscribe`. Tokens expire after two minutes and grant access only to the requesting account's private voice room. A voice token is not the game account token and must not be stored in Git or printed in logs.

## Player report

Send a fixed-category report to `POST /api/moderation/report` with the game bearer token:

```json
{"targetPlayerId":"<online-player-guid>","category":"harassment","source":"voice"}
```

Allowed categories are `harassment`, `privacy`, `spam`, and `other`; source is `voice` or `chat`. The target must be online, in the same world/interior, and within 35 units for voice reports or 60 units for chat reports. A reporter may submit one report every 15 seconds. Reports store account IDs and fixed categories only; no message or audio content is attached.

## Client to server

### Join

Send the session token from register/login. Do not send a player ID or display name; the server obtains both from the account.

```json
{"type":"join","sessionToken":"<session-token>"}
```

### Move

```json
{"type":"move","x":1.0,"y":0.0,"z":2.0,"heading":90.0,"worldId":"main","interiorId":"outdoor"}
```

When the character is seated in a server-spawned owned vehicle, the client also includes its server-issued vehicle identity:

```json
{"type":"move","x":26.0,"y":0.5,"z":7.0,"heading":90.0,"worldId":"main","interiorId":"outdoor","vehicleNetworkId":"<server-issued-id>"}
```

The server limits on-foot horizontal movement to a prototype speed envelope, checks vertical displacement separately, and rejects oversized steps. A rejected step produces `positionCorrected` with the last accepted server position; the Unity client moves the local character back to that position. A seated character must stay close to the server-tracked vehicle it owns. The server still relays client-reported transforms rather than simulating full character physics.

The active gameplay area in this build is `main/outdoor`. Homes may be purchased and selected, but the `enterProperty` economy action is deliberately rejected with `home_entry_disabled`; private `home_*` interior support is dormant and not accessible to players. Movement packets must keep the server-authorized area and cannot select a different interior.

### Emote

```json
{"type":"emote","emoteId":"sit"}
```

Prototype emotes: `sit`, `stand`, `wave`, `greet`, `clap`, `cheer`, `dance`, and `point`.

### Nearby text chat

Send a short plain-text message. The server uses the authenticated player's current position and area; the client cannot choose a recipient or radius.

```json
{"type":"chat","text":"Hello nearby players"}
```

Messages are limited to 180 characters and one per 1.2 seconds per player. The server removes control and bidirectional override characters while preserving ordinary Unicode text (including Persian zero-width non-joiner). A chatMessage event is echoed to the sender and sent to other connected players within 60 world units in the same world/interior.

### Choose a player skin

Only the six built-in prototype IDs are accepted. The server stores the choice for the authenticated account and sends the update to other connected players.

```json
{"type":"skin","skinId":"forest"}
```

Allowed IDs: `urban_blue`, `urban_red`, `forest`, `sand`, `graphite`, and `violet`. Skin changes are limited to one per second. A successful sender receives `skinUpdated`; other players receive `playerSkinChanged` with the updated player state.

### Server-backed story mission

The starter story mission is `city_intro`. A new account may accept it at the central-square mission board near `(0,0,0)`. Progress and completed-mission IDs are saved in `player-careers.json`.

```json
{"type":"mission","action":"sync"}
{"type":"mission","action":"start","missionId":"city_intro"}
{"type":"mission","action":"complete","objectiveId":"reach_square"}
{"type":"mission","action":"cancel"}
```

The server catalogue defines three ordered checkpoints: `reach_square` at `(0,0,0)` (radius 8, 40 credits, minimum 2 seconds), `visit_garage` at `(5,0,7)` (radius 8, 60 credits, minimum 4 seconds), and `reach_market` at `(20,0,20)` (radius 10, 90 credits, minimum 6 seconds). The full route pays 190 IR Credits. The server checks the authenticated player's current area, expected objective, reported position and minimum time; it chooses and persists every reward. Completed missions cannot be replayed. An unfinished mission may be cancelled without reversing rewards already paid.

After join and each mission action the server sends `missionState`, containing active mission details, the next objective, the completed mission IDs and wallet balance. An action response also includes `rewardPaid`, `missionCompleted` and `notice`. Story missions are currently individual account progress, not shared co-op objectives. See [the scene setup and checkpoint guide](MISSIONS_AND_OBJECTIVES.md).

### Jobs and wallet

Every joined player receives a `careerState` message after `welcome`. The nested `career` object includes `walletBalance`, `activeJobId`, `activeJobTitle`, `nextObjectiveIndex`, `objectiveCount`, `nextObjectiveId`, `nextObjectiveDescription`, checkpoint coordinates/radius, the next objective availability time, and `completedJobs`.

Start one of the available jobs near its depot:

```json
{"type":"job","action":"start","jobId":"courier"}
```

The other starter job is `taxi`. Only one job may be active at a time.

Complete the current route checkpoint:

```json
{"type":"job","action":"complete","objectiveId":"courier_north"}
```

The server accepts only the expected next objective, verifies that the latest reported player position is within its configured radius, and enforces a minimum travel interval. It computes the reward on the server and returns an updated `careerState` with `rewardPaid`. Clients must never send a reward amount or a wallet balance.

Cancel the active route:

```json
{"type":"job","action":"cancel"}
```

The first career record receives 250 IR Credits. Courier pays 60/75/95 Credits across three checkpoints; Taxi pays 70/85/105. Active progress and wallet balance are stored in `player-careers.json`.

Prototype limitation: server-side speed/displacement bounds and position correction reduce simple teleporting, but character transforms and vehicle physics are still client-reported. These checks are not authoritative collision/physics or a complete anti-cheat system. Keep the economy private until movement simulation and the economy database are production-grade.

### City economy

Wallet, purchased vehicle IDs, the selected vehicle, property ownership and selected home are stored with the player's career record in `player-careers.json`. All amounts are prototype IR Credits, not real money.

The dealership is at `(5,0,7)` with an 18-unit interaction radius. The estate office is at `(-5,0,-7)` with the same radius.

```json
{"type":"economy","action":"buyVehicle","vehicleId":"compact_sedan"}
{"type":"economy","action":"selectVehicle","vehicleId":"compact_sedan"}
{"type":"economy","action":"buyProperty","propertyId":"studio_apartment"}
{"type":"economy","action":"selectProperty","propertyId":"studio_apartment"}
{"type":"economy","action":"spawnVehicle"}
{"type":"economy","action":"storeVehicle"}
{"type":"economy","action":"enterProperty"}
{"type":"economy","action":"exitProperty"}
{"type":"economy","action":"transfer","recipientDisplayName":"Player Two","amount":100}
{"type":"vehiclemove","vehicleNetworkId":"<server-issued-id>","x":26,"y":0,"z":7,"heading":90}

The `speedKph` field is optional and ignored when supplied by older clients. The server derives replicated speed and traffic citations only from accepted displacement and elapsed server time.
```

Vehicle catalog and prices: `compact_sedan` 900, `family_sedan` 1,800, `utility_pickup` 2,500, `city_taxi` 3,200, `executive_sedan` 5,500. Property catalog and prices: `studio_apartment` 4,000, `family_house` 9,000, `garden_villa` 18,000.

A purchase is accepted only at the relevant office and only if the player has enough credits. The server selects the price and performs the wallet deduction plus ownership update in one career-store transaction. Vehicle selection and home selection require existing ownership. The garage request is accepted only for the selected owned vehicle and while near the dealership; the server creates a shared-world vehicle record and broadcasts `vehicleSpawned`. The client prefab spawner creates a drivable instance for the owner and visual-only instances for other players. `storeVehicle` despawns the owner's vehicle only when the owner is back at the dealership and is not driving it.  Home purchases and active-home selection are available, but `enterProperty` returns `home_entry_disabled` in this build. The legacy private-interior and exit handlers are not reachable through normal gameplay. Do not configure interior prefabs or home-storage interactions for this build.

Transfers require a unique exact recipient display name, two online players in the same world/interior, within 12 units, and 1–100,000 credits. Both wallet records are saved atomically. Duplicate display-name matches, self-transfers, insufficient funds and wallet overflow are rejected.

The first career starts with 250 IR Credits. The listed cars/homes cost more than the starting balance; players earn more via jobs. None of these credits can be purchased with or cashed out for real money.

### Inventory and home storage

The player's bag item stacks, each owned property's separate private storage, hydration, energy and flashlight toggle are persisted with the career record in `player-careers.json`. Hydration and energy begin at 80/100 and each drop by one point per five minutes of elapsed play time when the bag synchronizes. Water restores up to 35 hydration points, a snack restores up to 30 energy points, and the flashlight toggles a local spotlight without consuming the flashlight item. Water and snacks are consumed one at a time; a full stat or missing item is rejected without consuming anything. First-aid, repair-kit and toolbox use effects, equipment slots and item trading are not included yet.

The general store is at `(20,0,20)` in `main/outdoor`, with an 18-unit interaction radius. Send a server-priced purchase request while standing near the store:

~~~json
{"type":"inventory","action":"buy","itemId":"bottled_water","quantity":3}
~~~

Starter catalogue and unit prices:

| Item ID | Display name | Price |
| --- | --- | ---: |
| `bottled_water` | Bottled Water | 10 CR |
| `snack_pack` | Snack Pack | 15 CR |
| `flashlight` | Flashlight | 45 CR |
| `first_aid_kit` | First Aid Kit | 60 CR |
| `repair_kit` | Vehicle Repair Kit | 90 CR |
| `toolbox` | Mechanic Toolbox | 120 CR |

A single purchase request may contain 1–20 units. The server chooses the price, validates the item's stack limit and atomically updates the wallet and bag. Clients cannot send their own price or balance.

Enter one of your own homes, then deposit or withdraw an item stack:

~~~json
{"type":"inventory","action":"deposit","itemId":"bottled_water","quantity":2}
{"type":"inventory","action":"withdraw","itemId":"bottled_water","quantity":1}
{"type":"inventory","action":"use","itemId":"bottled_water"}
{"type":"inventory","action":"use","itemId":"snack_pack"}
{"type":"inventory","action":"use","itemId":"flashlight"}
{"type":"inventory","action":"sync"}
~~~

The underlying server store still contains separate 60-item home-storage records, but homes cannot be entered in this build and these records are inaccessible through gameplay. This backend is dormant until a later release enables house interiors.

The server returns `inventoryState` with `walletBalance`, `storagePropertyId`, `inventoryItems`, `storageItems`, `storageCapacity`, `storageUsed`, `hydration`, `energy` and `flashlightEnabled`. A `sync` request outside a home returns bag contents and an empty home-storage selection. The server applies item effects and stores the updated stats atomically with the inventory record; clients cannot send stat values.
### Cooperative jobs

Teams contain at most four players. The leader creates a Courier or Taxi group at the relevant depot, invites a nearby player by exact unique display name, and the target must accept within 20 units before the 60-second invite expires. Starting requires at least two members, everyone within 30 units of the leader, and the leader at the depot.

```json
{"type":"groupjob","action":"create","jobId":"courier"}
{"type":"groupjob","action":"invite","targetDisplayName":"Player Two"}
{"type":"groupjob","action":"accept","groupId":"<group-id-from-groupInvite>"}
{"type":"groupjob","action":"decline"}
{"type":"groupjob","action":"start"}
{"type":"groupjob","action":"complete","objectiveId":"courier_north"}
{"type":"groupjob","action":"leave"}
{"type":"groupjob","action":"cancel"}
```

Any member may submit the current checkpoint. The server checks the next objective, elapsed route time, and that member's latest reported location. The route reward is split as evenly as possible among the current team members, and wallet updates are saved in one operation. Completed route count increments for every member when the route finishes. Members may leave; only the leader can cancel. A disconnect removes the player and promotes another member if needed.

Group membership and route progress are in-memory and reset on server restart. Rewards already paid remain persisted. A player cannot hold an individual job and a group job at the same time.

### Server messages for city services and teams

- `economyState`: wallet, owned vehicle IDs, active vehicle, owned property IDs, and active home.
- `vehicleSpawnAuthorized`: server-approved vehicle ID and local spawn transform; this is not a network-wide vehicle spawn.
- `creditTransferReceived`: credits received and sender display name.
- `groupInvite`: group ID, job, leader and invitation expiry.
- `groupJobState`: team roster, leader, active objective, progress and completion state.
- `groupNotice`: a short invitation/team status notice.

Prototype limitations remain: player positions are client-reported, so proximity and checkpoint validation are not cheat-resistant. Vehicle transforms are relayed to other clients as visual-only cars, but vehicle physics/collision are not server-authoritative; spawned-world car state is in memory and is lost on server restart. Homes are purchase-only in this build; no interior entry is available. The new driving license is a fictional game credential, not a real-world permit.

### In-game phone signalling

The player must first activate a fictional SIM at the Chaharbagh mobile shop. The server then assigns a persistent `ISF-xxx-xxxx` number to the authenticated account and sends `phoneState`.

Requests:

```json
{"type":"phone","action":"sync"}
{"type":"phone","action":"buySim"}
{"type":"phone","action":"call","phoneNumber":"ISF-123-4567"}
{"type":"phone","action":"accept","callId":"<call-id>"}
{"type":"phone","action":"decline","callId":"<call-id>"}
{"type":"phone","action":"hangup","callId":"<call-id>"}
```

The server returns `phoneCallRinging` to the caller, `phoneIncomingCall` to the target, and `phoneCallConnected` to both after acceptance. `phoneCallEnded` is sent when either player declines, hangs up, disconnects, or an unanswered ring expires after 30 seconds. Only one active call is permitted per account. The number registry is persisted in `player-phone-numbers.json`.

This is call-control signalling only; it does not carry microphone audio. A separate LiveKit call-room flow is still required.

## Driving license

The server persists the game driving license in `player-driver-licenses.json`. New accounts begin without a license. The driving school is centred at `(-60, 0, 45)` with an 18-unit radius. Send:

```json
{"type":"license","action":"sync"}
{"type":"license","action":"start"}
{"type":"license","action":"complete","objectiveId":"driving_test_gate"}
{"type":"license","action":"complete","objectiveId":"driving_test_turn"}
{"type":"license","action":"complete","objectiveId":"driving_test_finish"}
```

The server validates the test area, current checkpoint order, player proximity and minimum elapsed time. The resulting license is required for owned-car collection, car movement, vehicle-seat movement and Scooter Beroz recovery. This is a fictional gameplay license only.

The new-player spawn is the Isfahan arrival plaza at `(0, 0, 0)`, radius 45 world units. The server exposes `safeZoneId` and `safeZoneRadius` in the welcome response for UI/world setup; this version has no combat or crime system to protect against.

## Scooter Beroz recovery

Send `{"type":"economy","action":"scooterBeroz"}` to ask the server to bring the currently selected owned vehicle near the player's latest accepted outdoor position. No destination coordinates are accepted from the client. The server verifies ownership and replaces any earlier spawned instance for that account. The prototype does not yet include road-aware placement or an autonomous delivery driver.

## Finstagram profile, feed and photos

All routes require the normal game bearer session:
- `POST /api/finstagram/profile` JSON body: `{"handle":"isfahan_player","bio":"Exploring Isfahan"}`.
- `GET /api/finstagram/feed` returns the caller's profile plus the latest 30 public post records.
- `POST /api/finstagram/posts?caption=Sunset%20in%20Isfahan` accepts a raw `image/jpeg` body, limited to 512 KiB. The server applies a rolling 10-post-per-account 24-hour limit.
- `GET /api/finstagram/media/{postId}` streams the stored JPEG for a valid post ID.

Media bytes are not sent over WebSocket. The Unity client captures the rendered game camera to a temporary 640×360 texture (falling back to 480×270 if needed), encodes a JPEG, and uploads it after explicit player input. The device photo gallery is not accessed.

This early prototype stores post metadata in `finstagram.json` and JPEG files in `finstagram-media/`. It validates the JPEG start/end markers and size but does not yet decode/re-encode uploads or enforce parsed image dimensions. Likes, comments, follow/unfollow, deletion, blocks, and production moderation are not implemented. Do not enable unrestricted public posting until those safety controls and image processing are added.

## Keepalive

```json
{"type":"ping"}
```

## Server to client

- `welcome`: server-issued account/player ID and initial player state.
- `worldSnapshot`: players already connected.
- `playerJoined`: a player entered the session.
- `playerLeft`: a player disconnected.
- `playerMoved`: an accepted position update.
- `playerEmote`: a nearby player started/stopped an emote.
- `playerSkinChanged`: a player changed their saved appearance.
- `skinUpdated`: the server saved the current player's selected appearance.
- `chatMessage`: a nearby text message, containing the sender's server-issued player ID/display name and sanitized text.
- `careerState`: current server-persisted wallet and individual job progress; includes `rewardPaid`, `jobCompleted`, and an optional `notice`.
- `economyState`: current wallet, owned vehicle IDs, active vehicle, owned property IDs and active home.
- `vehicleSpawnAuthorized`: authorized local vehicle prefab ID and spawn transform.
- `creditTransferReceived`: nearby player transfer notification.
- `groupInvite`, `groupJobState`, `groupNotice`: cooperative team invitation, roster and route state.
- `pong`: keepalive response.
- `error`: a protocol, validation, authentication, or rate-limit error.

## Limits

- Maximum JSON message size: 8 KiB.
- Maximum position update rate: 20 per second per connection.
- Default player cap: 5.
- Configurable player cap is clamped to 1–50, but 50-player performance has not been tested or guaranteed.
- Emotes are sent only within 80 world units and the same world/interior.
- Text chat is sent only within 60 world units and the same world/interior; each player is limited to one message every 1.2 seconds.
- Voice uses one private LiveKit room per player; the server forwards microphone tracks only to players within 35 world units and the same world/interior.
- Voice join tokens expire after two minutes and require an active game connection.
- Player reports are rate-limited to one per 15 seconds per reporter and are accepted only for nearby players in the matching game area.
- Individual and cooperative job/economy actions are rate-limited per player; only the next route objective can be completed and each route leg has a minimum elapsed time. Transfers require a unique nearby online recipient and a bounded positive amount.
- Authentication endpoints are limited to 8 requests per minute per observed client IP.
- One active WebSocket session per account.
- Server sends have a two-second deadline per recipient. A socket that cannot accept a message is removed so it cannot hold up broadcasts to other players.

## Voice deployment

The LiveKit server is external to this repository's Compose stack. Set `LIVEKIT_URL`, `LIVEKIT_API_KEY`, and `LIVEKIT_API_SECRET` on the game server. The API secret stays server-side; the Android client receives only a short-lived participant token for its private room.

## Service health

- `GET /health` is a liveness check.
- `GET /ready` performs a small write probe in the configured account data directory and returns HTTP 503 when that storage is not writable.

## Security and persistence notes

- Account passwords are stored as PBKDF2-HMAC-SHA256 hashes with individual random salts.
- Only a hash of each live session token is held in server memory.
- Each connected player stores only that session fingerprint. After logout or expiry, subsequent client commands are rejected; an outbound broadcast also detects and removes an inactive session.
- Account profiles are persisted to `accounts.json`; player appearance choices are persisted separately to `player-skins.json`; wallet, vehicle/property ownership, selected assets and job progress are persisted to `player-careers.json`. All files must live on persistent storage. Active sessions are invalidated when the server restarts.
- Position is still client-reported. This is not sufficient anti-cheat protection for a public game.
- The JSON account file is only suitable for a single small prototype instance. Move to a real database before scaling.

## Remaining protocol work

- Account recovery and stronger account lifecycle controls.
- Server-authoritative movement and vehicle physics/transform replication; vehicle ownership itself is stored by account.
- Spatial interest management for player and vehicle state.
- Proximity voice through a separate voice service, driven by trusted server position/area updates.
- Moderation events: mute, block, report, and server-side enforcement.


### Fictional arcade gear shop (Godot client pilot)

The arcade gear shop uses a separate in-world marker at prototype coordinates `(45, 0, 20)`, with an 18-unit interaction radius. It sells three fictional, appearance-only collectibles with no real-world counterpart. They are stored in the account's existing persistent inventory and are not usable as real-world weapon instructions or simulations.

Requests:

~~~json
{"type":"arcadeshop","action":"buy","itemId":"photon_tag_wand","quantity":1}
{"type":"inventory","action":"sync"}
~~~

Available collectibles: `photon_tag_wand` (850 IR Credits), `gravity_orb` (1,100 IR Credits), and `holo_boomerang` (650 IR Credits). The server checks the shop location, price, balance and inventory stack limit, and persists the resulting ownership in the normal career inventory store. They are display/collection items only in this pilot; no firing or combat behavior is implemented.
