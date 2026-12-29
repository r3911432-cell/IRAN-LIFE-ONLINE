# Isfahan world and in-game mobile services

This design makes **Isfahan** the planned home city. The current branch contains an original landmark catalogue and gameplay coordinates, not a finished playable city. The final interpretation should use original geometry, signage, interiors, NPCs, vehicles, textures and audio. No proprietary game assets are included.

## City identity and districts

The first world should be a connected, walkable/drivable city, not a row of unrelated landmark dioramas.

| District | Real-world inspiration | Game role and visual identity |
|---|---|---|
| Naqsh-e Jahan | Meidan-e Emam, Ali Qapu, Sheikh Lotfollah Mosque, Imam Mosque and Qeysarieh entrance | The historic heart: a large rectangular pedestrian square, arcades, fountains, gardens, craft stalls and the four landmark sides. |
| Bazaar-e Bozorg and Atiq | Qeysarieh bazaar route, Atiq Square and Jameh Mosque | Narrow covered lanes, brick vaults, workshops, courtyards, delivery routes and older urban fabric. |
| Chaharbagh | Chaharbagh avenue and its garden-like axis | Tree-lined boulevard, shops, public transport, cafés and the main mobile-network shop. |
| Zayandeh-Rud riverfront | Si-o-se-pol and Khaju Bridge | River corridor, planted banks, promenades, bridge arches and evening social spaces. |
| Jolfa | Vank Cathedral and New Julfa streets | Distinctive low-rise streets, cafés, small plazas and residential blocks. |
| South Isfahan / Sofeh | Sofeh mountain and recreational foothills | A larger scenic edge of the map with trails, viewpoints and a lower-density road network. |

The UNESCO management plan describes Naqsh-e Jahan as the historic urban centre and identifies the four major buildings around its sides; it also documents the relationship between the old city/Jameh Mosque, the bazaar axis, Chaharbagh and the river bridges. The square is approximately 510 by 170 metres. These are design references, not permission to copy protected photographs or 3D assets:
- https://whc.unesco.org/document/218274/
- https://whc.unesco.org/en/list/115/
- https://www.iranicaonline.org/articles/isfahan-xii-bazaar-plan-and-function/

## Playable-world coordinate convention

Use Unity X/Z as the ground plane, with Naqsh-e Jahan at the origin and north approximately +Z. One Unity unit represents approximately one metre for the first blockout. The coordinate catalogue is a **gameplay layout guide**, not a survey-grade GIS export. Landmark placement can be shifted during road/terrain integration while preserving their relative city relationships.

The starter catalogue is in `Client/Unity/Runtime/IsfahanWorldCatalog.cs`. It provides stable IDs and landmark coordinates for scene designers and waypoint systems. The current greybox builder remains a temporary test scene only; it is not the final Isfahan city.

## Visual detail without sacrificing mobile performance

- Build the city in streamed neighbourhood cells, initially 256 m × 256 m. Load the current cell and its neighbours; unload distant interiors and small props.
- Use detailed original meshes for the player's nearby street, landmark façades and key interiors. Use simplified authored LODs for distant buildings; do not make the final characters, cars or buildings from cubes.
- Landmark silhouettes must be recognizable from a distance: the long arcade edges of Naqsh-e Jahan, turquoise tilework and domes, brick bazaar vaults, the many arches of Si-o-se-pol, and the tiered stone/brick appearance of Khaju Bridge.
- Give Isfahan its own material palette: warm brick, cream plaster, turquoise/blue tile, aged wood, patterned brick, shaded courtyards and restrained greenery. Avoid turning every street into a generic modern glass city.
- Use baked lighting for static buildings, light probes for moving characters/cars, limited real-time shadows, shared materials/texture atlases, GPU instancing for repeated trees/lamps, and pooled NPC/traffic objects.
- Use distance-based LOD and culling. Keep interior props and high-detail colliders disabled until the player enters that building.
- Avoid per-frame allocations and expensive scene-wide searches. Update distant ambience less often; keep physics active only for nearby vehicles and interactive objects.
- Provide Low / Balanced / High presets. The low preset should reduce traffic density, NPC update frequency, shadow distance, particles and texture resolution before reducing the quality of the nearby hero assets.
- Performance is a target, not a guarantee: profile on the Galaxy A23 and a lower-end Android device. The existing server CI does not test Unity rendering or real device frame rate.

## In-game smartphone

The phone is a permanent, lightweight HUD item with four built-in apps. It opens only when tapped and does not keep a heavy 3D phone mesh or camera feed rendering while closed.

### SIM shop and calls

A player visits a clearly marked fictional mobile-network shop in the Chaharbagh district and activates one in-game SIM. The account receives a persistent fictional number in the `ISF-xxx-xxxx` format. This is a game-only identifier, not a real telephone number or carrier service.

The first server increment adds persistent number assignment and authenticated call signalling: call, incoming ring, accept, decline, hang up and disconnect cleanup. Calls can target another online game account by its in-game number, regardless of map distance. **Live audio for phone calls is still pending**; the current LiveKit integration is proximity-based and needs a separate private call-room flow before calls carry microphone audio.

### Finstagram

Finstagram is the game's fictional photo-sharing app. Planned flow:
1. Create a Finstagram handle once per game account and edit a short bio.
2. Open the in-game camera from the phone, compose a view of the game world, and take a screenshot.
3. Preview/crop the captured image, add a caption, then publish it to the account feed.
4. Browse public posts, open a profile, follow/unfollow, and report/block abusive accounts.

The first Finstagram profile/feed/photo flow is now implemented in source: authenticated profile creation with unique handle, short bio, latest-post feed, and raw JPEG upload to the dedicated HTTP endpoint. The Unity panel captures only the rendered game camera (640×360, fallback 480×270) and does not read the phone gallery. The current hard photo limit is 512 KiB and each account is limited to 10 posts in a rolling 24-hour window. Metadata is stored in `finstagram.json`; JPEGs use server-generated IDs under `finstagram-media/`. Image bytes never go over the real-time WebSocket channel.

The server now validates JPEG marker structure and enforces a maximum 1920×1080 image size before storing a post. Full pixel decode/re-encode and content inspection, thumbnail generation, CDN/object storage, post deletion, block controls and content moderation/review are still pending. The current feed is a source prototype, not a fully moderated public social network.

### Scooter Beroz

Scooter Beroz is the fictional vehicle-recovery app. It requests the player's currently selected owned car and brings it to a safe nearby street-side spawn point. The server must use the player's last accepted outdoor position, verify car ownership and prevent duplicate active vehicles. It must not spawn a car inside a building, private interior, mission-only space or occupied vehicle.

The first prototype hook requests a vehicle near the player's outdoor location. It is a spawn/recovery shortcut, **not yet an autonomous AI driver or a real timed delivery animation**. Road-aware safe placement and a visible delivery NPC/van can be added after the Isfahan roads and navigation data exist.

## Current city gameplay scope

The work board defines ten server-owned Isfahan routes: Courier, Taxi, City Bus, Roadside Mechanic, Historic City Guide, City Cleaner, Postal Worker, Farm Worker, Warehouse Worker, and Airport Ground Crew. Each route has three ordered checkpoints. The airport task covers ground-service markers only; flight simulation and travel to other cities are not included.
The Unity package also includes `AirportStaticAircraftDisplay`, a hook for placing a static parked-aircraft prefab at the apron. The prefab must be original or properly licensed and is frozen as scenery; it cannot be flown.

New players appear at the central Isfahan arrival plaza at `(0, 0, 0)`. The gameplay safe-zone reference radius is 45 units. This version does not yet include combat/crime gameplay, so the zone is presently a protected-design spawn reference rather than a tested combat safe-zone system.

The driving school is centred at `(-60, 0, 45)`. A player must pass three ordered server-validated checkpoints before vehicle collection or vehicle movement is allowed. The resulting license is a fictional game credential only.

Homes can be purchased and selected, but entering their interiors is disabled in this build. The private interior and storage code is retained only as dormant future support.

### Radio and distance impostors

The Unity runtime includes a ten-slot Persian radio player. The ten AudioClip slots are empty in source; project authors must add original compositions or properly licensed tracks. No commercial Iranian recordings or song lyrics are distributed with the project.

The `DistanceImpostorView` component supports ten authored camera-angle sprites for distant buildings/props and swaps to a full 3D model inside the configured near distance. The ten image sprites and 3D models are not bundled. Capture/create all views from original or licensed source assets, assign them in Unity, and profile the near/far thresholds on Android devices.

## Still outside this prototype

- Full Isfahan streets, terrain, architecture, traffic and final interiors.
- Final player clothing/character models and original vehicle prefabs.
- A static aircraft model/aircraft hangar scene and all flight controls; the airport currently exists as a ground-service job/landmark only.
- Police player roles, wanted status, jail sentences, lawyers and bail interactions.
- A fully moderated Finstagram community (likes, follows, comments, block, deletion, reporting workflow).
- Real microphone audio inside phone calls. Current phone functionality is call signalling only.
- Public cloud hosting, production database, sustained 30-player load tests and Android device validation.

## Server authority and privacy

- The server assigns SIM numbers; clients cannot choose or claim another account's number.
- Only a logged-in, currently connected account can place or receive an in-game call.
- Call requests are rate-limited; one active call per account; pending rings expire.
- Social posts must be tied to the authenticated account, never a client-supplied owner ID. Add reporting, blocking, visibility controls, deletion and moderation before enabling public posting.
- Phone numbers, Finstagram handles and image metadata are game data. Do not collect real phone numbers, contact lists, microphone recordings or photos from the device gallery.
- The phone is an optional UI. It must not block movement controls or run camera capture, feed polling or animations while closed.

## Current implementation boundary

The branch contains a landmark/design catalogue, ten job routes, a safe-arrival spawn reference, a server-issued game driving license, phone/SIM signalling, Finstagram profile/photo posting, Scooter Beroz vehicle recovery, a ten-slot radio player and ten-angle distance-impostor component. It does not contain a finished Isfahan map, final 3D assets, licensed audio, real phone-call audio, aircraft/flight simulation, public cloud deployment, sustained 30-player benchmark or Android APK.
