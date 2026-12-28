# Unity Android client adapter (prototype)

This folder contains a Unity-facing network adapter and a small remote-player presentation layer for the server protocol. It is not yet attached to a playable Unity scene or tested in an Android APK.

## Requirements

- Unity 2020.3.26f1 or newer.
- Set the Unity API Compatibility Level to .NET 4.x / the compatible .NET Standard profile for the editor version.
- Install NativeWebSocket through Unity Package Manager using the official UPM Git URL:
  `https://github.com/endel/NativeWebSocket.git#upm-2`

The NativeWebSocket project documents Unity 2019.1+ support and Android among its supported targets. It is distributed under Apache-2.0. Do not copy its raw source files; install it with UPM so its Unity-specific build transformations are applied.

## Add the adapter

Copy all files from `Runtime/` into the Unity project's `Assets/Scripts/Networking/` folder. Attach `IranLifeOnlineClient` to a persistent networking GameObject.

Set `Api Base Url` in the Inspector:
- Remote/test server: `https://your-server-hostname` (the WebSocket URL is derived as `wss://your-server-hostname/ws`).
- Local development only: `http://localhost:8080`.

Remote non-loopback HTTP is rejected by the adapter. Use HTTPS/WSS for remote play.

## Configure remote players

1. Create a remote-player prefab containing your character model, renderers, and an Animator.
2. Add an Animator Controller to that Animator. The adapter's defaults are:
   - Bool parameter: `IsSitting`
   - Trigger: `Wave`
   - Trigger: `Greet`
3. Add a `NetworkPlayerRoster` to the scene.
4. Assign the `IranLifeOnlineClient` reference and remote-player prefab in the Inspector.
5. Optionally assign a parent Transform for spawned remote players.
6. In `RemotePlayerView`, change Animator parameter names if your controller uses different names.

The roster consumes `worldSnapshot`, `playerJoined`, `playerMoved`, `playerLeft`, and `playerEmote` messages. Remote position and heading are interpolated locally; this is presentation smoothing, not authoritative movement prediction.

## Synchronize the local player

1. Add `LocalPlayerNetworkSync` to the local player root.
2. Assign the same `IranLifeOnlineClient` instance.
3. Assign the Transform controlled by your local movement component.
4. Keep the default rate at 10 updates per second for the prototype. The script sends the initial state after the server confirms the join and then sends only meaningful position/heading changes.
5. Set `worldId` and `interiorId` to the same area identifiers used by the game server.

Make sure the local movement controller updates the Transform before `LocalPlayerNetworkSync` samples it (adjust Script Execution Order if required). Coordinates are sent in Unity world units; verify that the server's 80-unit emote radius matches the scale of the eventual map.

## Example usage

```csharp
using UnityEngine;
using IranLifeOnline.UnityClient;

public sealed class NetworkBootstrap : MonoBehaviour
{
    [SerializeField] private IranLifeOnlineClient client;

    private async void Start()
    {
        client.Error += Debug.LogWarning;

        await client.LoginAsync("player_01", "your-password");
        await client.ConnectAsync();
        // ConnectAsync completes after the server returns "welcome".
    }

    private async void OnDestroy()
    {
        if (client != null)
            await client.DisconnectAsync();
    }
}
```

## Current protocol behavior

- `RegisterAsync` and `LoginAsync` call the HTTP authentication API.
- The bearer token is kept in memory only. It is not written to PlayerPrefs or logs. Add Android secure storage before shipping a real account flow.
- `ConnectAsync` starts the WebSocket receive loop, sends the authenticated `join` message when the socket opens, and completes only after the server returns `welcome` (or fails/times out). NativeWebSocket's `Connect()` method runs until the socket closes, so it must not be awaited as if it were a one-shot handshake.
- `SendPositionAsync` sends a position update. Call it at a controlled rate, not every rendered frame.
- `SendEmoteAsync` supports `sit`, `stand`, `wave`, and `greet`.
- Incoming server messages are raised through `ServerMessageReceived`; `NetworkPlayerRoster` turns presence/movement/emote messages into remote prefab instances.
- `RemotePlayerView` interpolates remote transforms and maps prototype emote IDs to configurable Animator parameter names.
- `LocalPlayerNetworkSync` sends the local player's Transform to the server at a capped rate and suppresses tiny changes.

## Important limits

This adapter is source code only. It has not yet been imported into the SanAndreasUnity project or built as an Android APK. The Unity project itself still needs to be brought into this repository as a proper Git submodule. The remote-player scripts still need a real character prefab and Animator Controller. Test on real Android devices before assuming that every selected scripting backend behaves identically.

The current server accepts client-reported positions. This network adapter is only for private prototype testing; server-authoritative movement/vehicle validation is required before public play.
