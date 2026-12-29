# Godot client migration status

Branch: godot-client-pilot

## Protocol compatibility

The pilot keeps the existing .NET server and speaks the same HTTP/WebSocket protocol described in SERVER_PROTOCOL.md. It uses the same server-side account system, bearer-token session, /ws join packet, movement payload, skin IDs, and inventory-state message.

## Unity-to-Godot mapping

| Existing Unity client system | Godot pilot replacement | Status |
| --- | --- | --- |
| IranLifeOnlineClient auth/network core | scripts/game_client.gd | Initial login/register, WebSocket join, move, skin, emote and chat send methods |
| MobileThirdPersonController | scripts/player_controller.gd | Basic third-person CharacterBody3D movement |
| MobileCameraOrbit | scripts/camera_orbit.gd | Touch-look orbit camera |
| MobileTouchHud / VirtualJoystick | scripts/touch_controls.gd | Basic touch joystick and right-side look zone |
| LocalPlayerNetworkSync | scripts/network_sync.gd | 10 Hz position sync and correction |
| NetworkPlayerRoster / RemotePlayerView | scripts/remote_players.gd | Snapshot and presence/movement with distance culling |
| MobileNeedsHud | scripts/needs_hud.gd | Health/hunger/thirst display from server snapshot |
| MobileSkinSelectionPanel | scripts/skin_picker.gd | Existing six skin IDs and server save |

## Not ported yet

Inventory/economy UI and item use, all job/mission checkpoint interactions, vehicle physics and ownership UI, property services, city-law, nearby chat/report/mute flows, proximity voice and LiveKit, in-game phone signalling UI/audio, Finstagram profile/feed/photo tools, synchronized emote animation playback, final assets, full safe-area polish, and production-grade client error recovery remain pending.

## Validation still required

- Godot 4.8 headless editor import and Android export on GitHub Actions.
- Confirm inventoryState data shape and welcome player ID field against a live server.
- Run the client against the reachable server over HTTPS/WSS.
- Install and test the APK on Android 9 and Android 14 devices.
- Measure FPS, memory, thermals and battery; no performance claim is made before device tests.
- Validate a multi-device session and reconnect behavior.
