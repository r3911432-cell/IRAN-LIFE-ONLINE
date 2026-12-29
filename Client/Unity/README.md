# IRAN-LIFE-ONLINE Unity Android client package

This folder is the reusable Unity Package Manager runtime. The complete Unity project shell that consumes it now lives in [../UnityProject](../UnityProject). It contains a pinned editor version, local package manifest, launch scene, runtime bootstrap and Android build settings. See [the GitHub APK build guide](../../Docs/ANDROID_CI_BUILD_FA.md) for the automated APK workflow.

The initial launch scene is a **technical greybox** only. Its capsule player and simple blockout world are temporary integration placeholders, not final character/building/vehicle art. Replace them with original or properly licensed assets before calling the visual milestone complete.

This folder is the reusable Unity Package Manager runtime. The complete project lives in `../UnityProject` and includes an initial Isfahan greybox scene, a runtime bootstrap, mobile UI wiring and Android build settings. The greybox is a technical integration scene, not the finished city: original/licensed terrain, buildings, player and vehicle models, Animator Controllers, Persian font assets and final props remain to be integrated.

## Install into Unity

1. Open the existing project at `Client/UnityProject` in Unity 2022.3.62f3. The GitHub Actions APK route can build this project without installing Unity on the development PC once the license secrets are configured.
2. In Unity Package Manager, choose **Add package from disk** and select this folder's \`package.json\`.
3. Let Package Manager resolve NativeWebSocket from its official UPM v2 branch. The client also depends on Unity UI (uGUI).
4. Create an empty scene object called \`NetworkClient\`. Add \`IranLifeOnlineClient\` and set \`apiBaseUrl\` to the HTTPS domain of the deployed server.
5. Add \`MobileAccountPanel\` to a scene bootstrap object and assign the \`IranLifeOnlineClient\` reference.
6. Create the local player using an original or properly licensed character model. Add a \`CharacterController\`, \`Animator\`, \`MobileThirdPersonController\`, and \`LocalPlayerNetworkSync\`.
7. Add a camera, then add \`MobileCameraOrbit\` to it and assign the local player root as its target.
8. Add \`MobileTouchHud\` and assign the local \`MobileThirdPersonController\`.
9. Add \`MobileEmotePanel\`, assign the network client and the local player's \`RemotePlayerView\`.
10. Add \`NetworkPlayerRoster\` to a scene object. Assign the network client, a remote-player prefab, and an optional parent for remote players. The remote prefab must contain an \`Animator\` and \`RemotePlayerView\`.
11. Add \`MobileNearbyChatPanel\` to a scene bootstrap object and assign the same network client. It builds its CHAT button and message panel at runtime.
12. Add \`MobileProximityVoiceController\` to a scene bootstrap object and assign the same network client. It builds the VOICE panel and HOLD TO TALK control at runtime. The LiveKit Unity SDK is included as a package dependency.
13. Add \`MobileVehicleInteraction\` to a scene bootstrap object. Assign the local player root, its \`MobileThirdPersonController\`, and the \`MobileCameraOrbit\` component.
14. Add `MobileJobPanel` to a scene bootstrap object. It creates the ten-route JOBS board and always-visible wallet indicator.
15. Add one `JobCheckpointTrigger` to each job route checkpoint. Give each trigger its matching jobId/objectiveId and place its SphereCollider at the documented world coordinates; the server decides whether the objective is currently valid.
16. Add `MobileCityServicesPanel` to a scene bootstrap object and assign the shared `IranLifeOnlineClient`. This builds the CITY panel for the vehicle dealership, estate office, garage, and nearby credit transfers.
17. Add `OwnedVehicleSpawner` to a scene object and assign the shared `IranLifeOnlineClient`. Add one `OwnedVehiclePrefabEntry` for every vehicle ID in [ECONOMY_AND_GROUP_JOBS.md](../../Docs/ECONOMY_AND_GROUP_JOBS.md), and assign a complete original or properly licensed 3D prefab containing `PrototypeVehicleController`. Do not use a placeholder cube as a final vehicle.
18. Add `MobileGroupJobPanel` once and assign the shared `IranLifeOnlineClient`. It builds the TEAM JOB interface for group creation, invites, acceptance, route start, checkpoint submission and leaving/cancelling.
19. Add `GroupJobCheckpointTrigger` to every cooperative Courier/Taxi route checkpoint, with the matching objective ID and a SphereCollider at the documented position/radius.
20. Homes are purchase-only in this build. Do not add OwnedPropertyInteriorLoader; the server rejects home entry and the city panel intentionally has no ENTER HOME control.
21. Add one \`MissionManager\` and one \`MobileMissionPanel\` to the scene. Configure the mission definitions in the manager Inspector. Add \`MissionObjectiveTrigger\` to each checkpoint trigger volume and enter the matching mission/objective IDs.
22. Add one `MobileInventoryPanel` to a scene bootstrap object and assign the shared `IranLifeOnlineClient`. It builds the BAG button, general-store purchase list, quantity field and USE/TOGGLE actions. The launch bootstrap also creates `MobileNeedsHud`, which keeps health, hunger and thirst visible during play using server snapshots. PUT/TAKE home-storage controls are dormant because homes cannot be entered in this build. Add `PlayerFlashlightController` to the local player root.
23. Add `MobilePhonePanel` to a scene bootstrap object and assign the shared `IranLifeOnlineClient`. It builds the PHONE panel for the fictional `ISF-xxx-xxxx` SIM, outgoing calls and incoming-call accept/decline/hang-up controls. The number shop is at the Chaharbagh test location documented in [the Isfahan/mobile-app design](../../Docs/ISFAHAN_WORLD_AND_MOBILE_APPS.md). Phone call signalling works in the server prototype; microphone audio for calls is not connected yet.
24. Add `MobileScooterBerozPanel` to a scene bootstrap object and assign the same client. It adds the SCOOTER shortcut for recovering the currently selected owned vehicle near the player's outdoor location. It is not an autonomous driving/delivery animation yet.
25. Use `IsfahanWorldCatalog` for stable IDs and approximate landmarks when placing map scenes, missions and waypoints. The catalogue does not create buildings or replace the temporary greybox scene; final district models, roads, terrain and props still need to be authored and assigned.
26. Add `MobileFinstagramPanel` to a scene bootstrap object and assign the shared `IranLifeOnlineClient` plus the active game camera. It supports a unique in-game handle, short bio, feed refresh, camera capture and JPEG publication. The camera capture runs only on explicit button press, uses a temporary 640×360 render texture and uploads a maximum 512 KiB JPEG. It never reads the Android photo gallery.

27. Add `MobileDriverLicensePanel` to a scene bootstrap object. Place three `DrivingTestCheckpointTrigger` sphere triggers at the exact server catalogue positions: `driving_test_gate` (-40, 0, 45), `driving_test_turn` (-20, 0, 65), and `driving_test_finish` (0, 0, 85). Each trigger should use the configured server radius. The driving-school office is at (-60, 0, 45). A game driving license is required before the server will move an owned vehicle.
28. Add `MobileRadioPanel` to a scene bootstrap object. In its Inspector, assign up to ten original or properly licensed Iranian audio clips to `iranianTracks`. No commercial recordings are included in this repository; unassigned slots remain silent.
29. For each original building/large prop, add `DistanceImpostorView`, assign its complete 3D model to `detailModel`, its far-distance SpriteRenderer to `impostorRenderer`, and ten angle sprites to `angleSprites`. Capture or author these ten views from your own/licensed model. Set the near and far distances by profiling the Android target.
30. For an airport aircraft display, add `AirportStaticAircraftDisplay` to a scene bootstrap object at the airport parking apron. Assign a static original or properly licensed aircraft prefab and a parking anchor. This prefab is scenery only: flight controls and travel are disabled.

## Mission setup

The mission manager supports up to four entries in its built-in mobile board. Each mission needs a unique ID, title, description and at least one ordered objective with its own unique ID. The checkpoint trigger volume completes only the next objective in the active mission. Character checkpoints detect the local third-person controller; driving checkpoints detect a prototype vehicle with a local driver. See [the mission setup guide](../../Docs/MISSIONS_AND_OBJECTIVES.md).

The online starter mission `city_intro` is server-owned and account-persistent. Its Inspector mission/objective IDs must exactly match the server catalogue: `city_intro`, `reach_square`, `visit_garage`, and `reach_market`. The server validates the checkpoint sequence and pays rewards; the local trigger only submits the objective ID. Other custom mission IDs are not accepted online yet. Story mission progress is individual rather than shared with a work group. See [the story mission guide](../../Docs/MISSIONS_AND_OBJECTIVES.md).

## Jobs and wallet

The work board exposes two server-owned starter routes: `courier` and `taxi`. Add `MobileJobPanel` once; it displays the persistent IR Credit balance, lets the player request a job, and shows the current objective and progress. The server sends a `careerState` message at join and after each accepted/rejected job operation.

Add a `JobCheckpointTrigger` to each route destination. The component requires a SphereCollider, configures it as a trigger, and sends the matching objective ID when the local character or locally driven vehicle enters it. Place each sphere so its center matches the server checkpoint coordinates. Keep the radius at 9 Unity units except `taxi_square`, which uses 10.

The first account career receives 250 IR Credits. The server chooses all job rewards; the client cannot grant itself credits. Career data is persisted in `player-careers.json` and restored after reconnect. The current two jobs and their coordinates/rewards are listed in [JOBS_AND_WALLET.md](../../Docs/JOBS_AND_WALLET.md).

## City services, garage and properties

Add `MobileCityServicesPanel` and `OwnedVehicleSpawner` as described in the installation steps. The dealership is centered at `(5, 0, 7)` and the estate office at `(-5, 0, -7)`; each purchase area has an 18-unit server-side radius. The city panel displays the persistent wallet, allows purchase or selection of the five catalogued vehicles and three property records, allows a nearby online player transfer by exact unique display name, and requests collection of the active owned car from the dealership.

Assign a full 3D vehicle prefab in the spawner's Inspector for every catalog vehicle ID. Prefabs must use original or properly licensed assets and include `PrototypeVehicleController`. The repository does not include these vehicle models. If an entry is missing, the spawner does not create a substitute. Vehicle ownership is persistent and server-backed. The owning client drives the full vehicle prefab; the server relays its transform so other players see a visual-only copy. Remote vehicle physics and collisions remain disabled, and the server is not yet authoritative for vehicle simulation.

Property purchase and active-home selection are implemented. Homes are purchase-only in this build: the server rejects interior entry and the CITY panel has no ENTER HOME action. The dormant interior loader and private-storage backend are reserved for a later release. Furnishing, rent, property sharing and multiple rooms are not included.

Add `MobileInventoryPanel` once to a scene bootstrap object and assign the shared `IranLifeOnlineClient`. The BAG panel displays persisted item stacks, wallet balance, hydration/energy meters, flashlight state and the general-store catalogue. Home storage is locked while interiors are disabled. Water restores up to 35 hydration points, snacks restore up to 30 energy points, and the flashlight can be switched on/off without consuming it. Hydration and energy decay by one point per five minutes of elapsed play time when the bag synchronizes. The general store is at `(20, 0, 20)` with an 18-unit server-side purchase radius. The underlying per-home storage records remain inaccessible until house entry is added.

## Cooperative group jobs

Add `MobileGroupJobPanel` once. The server supports groups of up to four online players. The leader creates Courier or Taxi at its depot and invites players by exact unique display name; invitations expire after 60 seconds. A target must accept while within 20 world units of the leader. Starting requires at least two players gathered at the depot; team members must remain within 30 units when the route begins.

Add `GroupJobCheckpointTrigger` at each route checkpoint with its matching objective ID. The server checks the current expected checkpoint, minimum route time and the submitting player's latest reported position, then divides the checkpoint reward among the current team members and persists all payouts atomically. Completed route count is saved for every member when the route finishes. Group membership and route progress are held in memory and reset on server restart; already-paid credits remain in each account.

The individual and group checkpoint system still relies on client-reported movement coordinates. It is suitable for private prototype work only, not a cheat-resistant public economy. More details are in [ECONOMY_AND_GROUP_JOBS.md](../../Docs/ECONOMY_AND_GROUP_JOBS.md).

## Vehicle prefab setup

Use an original or properly licensed 3D vehicle model as the prefab root. Add a Rigidbody, sensible body/wheel colliders, and \`PrototypeVehicleController\`. Give every placed vehicle a unique stable \`Network Vehicle ID\` in the Inspector, for example \`sedan_01\`, \`taxi_01\`, or \`pickup_02\`. Do not reuse the same ID for two different vehicles; stable IDs will be used by the future vehicle replication protocol.

Under the model, create three empty child transforms and assign them in the controller:

- \`DriverEntryPoint\`: outside the driver's door, where the player must stand to enter.
- \`DriverSeatRoot\`: where the root of the full 3D character model should sit. Match the seat's position and forward direction.
- \`DriverExitPoint\`: a clear position beside the vehicle where the character appears after leaving.

Keep the seat anchor at unit scale where possible. The character root is parented to this anchor while driving, so its mesh and Animator remain visible as the seated driver. The entry button appears only when the player is within the configured range and the vehicle is not already occupied. While seated, the mobile HUD provides hold-to-use GAS, BRAKE, LEFT and RIGHT controls; releasing a button releases that input.

While driving, the dashboard displays the live speed in km/h, the current direction (R / N / D), and a short driving status. It disappears when the player exits the vehicle.

The current greybox vehicle generated by \`PrototypeWorldBuilder\` is only a temporary development placeholder. It is not a final art asset. Replace it with a complete 3D vehicle prefab before the visual prototype milestone.

The account screen and mobile controls are generated at runtime. The left joystick moves the local player. Dragging the right side of the screen rotates the third-person camera. The emote menu sends gesture events to the server and plays the local animation; nearby clients receive the same event through \`NetworkPlayerRoster\`. The nearby-chat panel sends short text messages to players within 60 world units in the same world and interior. The protocol preserves Unicode and Persian zero-width non-joiner characters; the current built-in Unity font does not guarantee correct Persian/Arabic shaping or right-to-left layout, so a supported RTL font/rendering package is still needed for polished Persian chat display. The optional voice panel connects to LiveKit using a short-lived token from the game server. HOLD TO TALK requests Android microphone permission only after a press, opens capture only while held, and unpublishes the microphone track when released. Remote voice uses 3D Unity audio positioned from the latest game-player coordinates, with a 35-unit maximum audio distance. MUTE LAST affects only this device. REPORT LAST submits a fixed category; it does not attach or record audio.

## Animator contract

The character Animator Controller should expose:

- Bool: \`IsSitting\` for the persistent sit/stand pose.
- Triggers: \`Wave\`, \`Greet\`, \`Clap\`, \`Cheer\`, \`Dance\`, and \`Point\`.
- Optional local movement parameters: Float \`MoveSpeed\` and Bool \`IsGrounded\`.

Create animation clips from original or properly licensed assets and connect these parameters to the desired states/transitions. Missing Animator parameters are ignored safely. The code does not include third-party character models or animation clips.

## Android build settings

- Install Android Build Support, Android SDK/NDK tools, and OpenJDK through Unity Hub.
- Use landscape orientation.
- For a Unity 6 target, set Minimum API Level to 26 (Android 8.0) or higher. Android 9 and Android 14 meet this minimum.
- Set Internet Access to **Require**.
- Build an APK for private device testing first. Keep signing keys outside Git and never commit them.
- Use HTTPS/WSS for remote hosts. Plain HTTP is permitted by the client only for loopback development.
- The prototype keeps the login token in memory only. Users sign in again after restarting the app; do not put session secrets in ordinary PlayerPrefs.

## Included runtime systems

- HTTP registration, login and logout.
- Authenticated WebSocket join and server-message handling.
- Local player position synchronization at a capped rate.
- Remote player spawn, interpolation, emote events, persistent appearance sync and disconnect cleanup.
- Touch joystick and CharacterController-based third-person movement.
- Right-side touch-drag third-person camera orbit with UI-touch filtering.
- Runtime account screen and eight-button mobile emote menu.
- Nearby synchronized emotes: sit, stand, wave, greet, clap, cheer, dance and point.
- Nearby text chat with a runtime mobile panel and server-side distance, area, length and rate checks.
- Optional LiveKit voice, explicit push-to-talk, local per-speaker mute and fixed-category player reports.
- The LEGAL panel for server-measured traffic citations, police-station case processing, timed detention and a one-time lawyer appeal. See [the city-law design note](../../Docs/CITY_LAW_SYSTEM.md).
- Local vehicle enter/exit interaction, hold-to-drive mobile controls and a live speed/gear dashboard.
- Server-persisted wallet HUD, ten individual Isfahan jobs, cooperative Courier/Taxi groups, dealership purchases, persistent garage ownership, purchase-only home ownership/selection, nearby credit transfers and server-issued game driving licenses.
- Local mission board, ordered objective progression and character/vehicle checkpoint triggers. The complete project bootstrap now configures the server-owned `city_intro` mission at the central-square board, with checkpoints `reach_square`, `visit_garage` and `reach_market`; the server validates order, location, elapsed time and persistent rewards.
- Ten server-owned city jobs and a persistent driving-license test with checkpoint triggers.
- Ten-slot Persian radio player (original/licensed audio must be assigned) and ten-angle distance impostor rendering for far objects.

## What still needs a Unity/device validation pass

Finstagram profile/feed/photo endpoints and a game-camera capture panel are now present in source. Likes, follow/unfollow, comments, post deletion, content moderation, and production image processing are still pending.

This repository now contains an initial Unity launch scene and bootstrap, but not a finished Isfahan world scene, local/remote player models, Animator Controller assets, or final camera/vehicle prefabs. The LiveKit SDK requires a configured reachable LiveKit service and server credentials. The GitHub Actions workflow validates project structure and will build an APK after Unity Personal license secrets are configured; until then the APK job is skipped. Actual Unity compilation, asset import, two-device Android testing and device-performance checks remain outstanding.

Vehicle ownership is server-backed and owned-vehicle transforms are relayed to remote clients as visual-only cars. Vehicle physics and collisions are not server-authoritative, and spawned-world car state resets when the server restarts. A full 3D vehicle prefab must be assigned in the Unity Inspector. Property purchase/ownership and active-home selection are implemented; homes cannot be entered in this build. The starter story mission progress is server-owned and account-persistent. Other custom mission definitions are not accepted online yet. Cooperative group membership/progress is in memory and resets when the server restarts, although credits already paid remain persisted. The server still accepts client-reported movement positions, so job checkpoint, dealership and transfer proximity checks are prototype-grade rather than cheat-resistant. The 30-player CI check verifies simultaneous connections and rejection of player 31; it is not a sustained load test. The game driving license is server-persisted and required for vehicle collection/movement, but is a fictional game credential only. Wallet, ownership and solo-job progress use a single-server JSON career file, not a production database. This network layer is suitable only for private prototype tests, not a public release or a cheat-resistant game.

## Login and character skin selection

Add \`MobileSkinSelectionPanel\` to a scene bootstrap object and assign the same \`IranLifeOnlineClient\` used by \`MobileAccountPanel\`. After a successful login and WebSocket join, the skin picker appears with six prototype color variants. Optionally assign the local character Renderer components so the selected color is applied to the placeholder character. A confirmed selection is sent to the server, stored in the persistent \`player-skins.json\` file, restored on the next login, and broadcast to other connected players. The remote-player prefab can optionally assign its \`appearanceRenderers\`; when left empty, \`RemotePlayerView\` searches its child renderers. These six choices are still colour variants, not finished clothing or character models. See [LOGIN_AND_SKIN_SELECTION.md](../../Docs/LOGIN_AND_SKIN_SELECTION.md).
