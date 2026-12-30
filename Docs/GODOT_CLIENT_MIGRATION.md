# Godot client migration status

Active work branch: `godot-client-port`

Unity client reference: `Client/Unity/Runtime` and `Client/UnityProject`  
Godot client target: `Client/Godot`  
Server: existing .NET server, unchanged

## Ported and wired in GDScript

| Unity system / behavior | Godot implementation | Current state |
| --- | --- | --- |
| `IranLifeOnlineClient` authentication/network core | `scripts/game_client.gd` | HTTP registration/login, bearer session, WebSocket join, message routing and basic server-backed action adapters |
| `MobileThirdPersonController` | `scripts/player_controller.gd` | Third-person CharacterBody3D walking |
| `MobileCameraOrbit` | `scripts/camera_orbit.gd` | Follow camera and touch look |
| `MobileTouchHud` / `VirtualJoystick` | `scripts/touch_controls.gd` | Left touch joystick and right look area |
| `LocalPlayerNetworkSync` | `scripts/network_sync.gd` | Position sync and server correction |
| `NetworkPlayerRoster` / `RemotePlayerView` | `scripts/remote_players.gd` | Snapshot, join/move/leave and distance visibility |
| `MobileNeedsHud` | `scripts/needs_hud.gd` | Health/hunger/thirst from server inventory state |
| `MobileSkinSelectionPanel` | `scripts/skin_picker.gd` | Six server-supported appearance IDs |
| Inventory request handlers | `scripts/game_client.gd`, `scripts/gameplay_services.gd` | Sync, buy and use request buttons; server still decides price and effects |
| Individual job panel basics | `scripts/game_client.gd`, `scripts/gameplay_services.gd` | Start Courier/Taxi, submit next server-provided objective, cancel |
| Starter story mission basics | `scripts/game_client.gd`, `scripts/gameplay_services.gd` | Sync/start/complete-next/cancel requests |
| Basic economy service requests | `scripts/game_client.gd`, `scripts/gameplay_services.gd` | Spawn/store selected vehicle and Scooter Beroz request |
| Phone signalling basics | `scripts/game_client.gd`, `scripts/gameplay_services.gd` | Phone sync and SIM activation request only |
| Emote send actions | `scripts/game_client.gd`, `scripts/gameplay_services.gd` | Sit/stand/wave send; full remote animation playback is pending |
| Nearby text chat | `scripts/game_client.gd`, `scripts/nearby_chat.gd` | Send/receive nearby chat, local mute list, fixed-category report of last sender |

## Remaining parity gaps and deliberate limitations

- Vehicle meshes and city landmarks are temporary greybox; the controller is basic arcade movement without final collisions, road handling or server-authoritative physics.
- Server-gated home entry/exit is now wired; interiors are separate client-side greybox rooms, not final authored home assets.
- Phone call UI handles the signalling lifecycle only. No actual phone-call audio path is implemented.
- Proximity LiveKit voice is not integrated into Godot Android. The token endpoint is available but a token does not supply audio transport.
- Finstagram UI is ported for profile/feed/likes/follows/comments and game-viewport JPEG uploads; no device-gallery access is used.
- Procedural greybox emote movement is now wired for local and nearby players. Full skeletal animation playback, finished avatar models, finished Isfahan architecture/vehicles and polished Persian RTL typography still require assets and device QA.
- Fictional arcade gear ownership is persistent and its cosmetic display is local. These are non-functional collectibles with no real-world counterparts; no realistic weapon operation or combat mechanics are part of this port.

## Protocol compatibility

The client targets the existing `Docs/SERVER_PROTOCOL.md`: HTTP account registration/login, bearer token, `/ws` join, `move`, `skin`, `emote`, `chat`, `inventory`, `job`, `mission`, `economy`, `groupjob`, `phone` and `license` messages. The server remains the source of truth for player identity, wallet balance, item prices/effects, job and mission rewards, vehicle/property ownership and accepted movement.

The prototype server still uses some client-reported position data and is not production anti-cheat. The current JSON persistence is for one prototype server instance; PostgreSQL and server-side authority are required before public deployment or multiple server instances.

## Android build and validation

- `.github/workflows/godot-android.yml` exports a debug/test APK using Godot 4.8 stable and its matching templates.
- The APK artifact name is `IRAN-LIFE-ONLINE-Godot-Android-APK`.
- A workflow run must finish successfully and contain the APK artifact before saying an APK was produced.
- Parser/import success and an exported APK are not substitutes for live server, two-device or low-end-device tests.
- Test on at least Android 9 and Android 14, verify login/reconnect, chat, movement correction, player visibility and persistence, and profile FPS/RAM/thermal/battery behavior.
- No APK release keystore belongs in Git. Private tests can use the configured debug signing preset; release signing secrets are a separate future setup.

## Current visual and performance state

The Godot client is still an early technical greybox. Capsule players, simple ground geometry and basic runtime controls are placeholders, not approved final art. Preserve the project's requested San Andreas-era visual target. LOD and occlusion culling need actual authored environment assets and Android profiling; no 30 FPS or device-compatibility guarantee is made before those tests.
