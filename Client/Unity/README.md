# Unity Android client adapter (prototype)

This folder contains a Unity-facing adapter for the server protocol. It is not yet attached to a playable Unity scene or tested in an Android APK.

## Requirements

- Unity 2020.3.26f1 or newer.
- Set the Unity API Compatibility Level to .NET 4.x / the compatible .NET Standard profile for the editor version.
- Install NativeWebSocket through Unity Package Manager using the official UPM Git URL:
  `https://github.com/endel/NativeWebSocket.git#upm-2`

The NativeWebSocket project documents Unity 2019.1+ support and Android among its supported targets. It is distributed under Apache-2.0. Do not copy its raw source files; install it with UPM so its Unity-specific build transformations are applied.

## Add the adapter

Copy `Runtime/IranLifeOnlineClient.cs` into the Unity project's `Assets/Scripts/Networking/` folder. Attach `IranLifeOnlineClient` to a persistent networking GameObject.

Set `Api Base Url` in the Inspector:
- Remote/test server: `https://your-hostname` (the WebSocket URL is derived as `wss://your-hostname/ws`).
- Local development only: `http://localhost:8080`.

Remote non-loopback HTTP is rejected by the adapter. Use HTTPS/WSS for remote play.

## Example usage

```csharp
using System;
using UnityEngine;
using IranLifeOnline.UnityClient;

public sealed class NetworkBootstrap : MonoBehaviour
{
    [SerializeField] private IranLifeOnlineClient client;

    private async void Start()
    {
        client.ServerMessageReceived += OnServerMessage;
        client.Error += Debug.LogWarning;

        await client.LoginAsync("player_01", "your-password");
        await client.ConnectAsync();
    }

    private void OnServerMessage(ServerMessageDto message)
    {
        switch (message.type)
        {
            case "worldSnapshot":
                // Create/update remote player representations from message.players.
                break;
            case "playerJoined":
            case "playerMoved":
                // Update the matching remote player.
                break;
            case "playerLeft":
                // Remove the remote player.
                break;
            case "playerEmote":
                // Play message.emoteId on the matching remote player.
                break;
        }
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
- `SendPositionAsync` sends a position update. Call it at a controlled rate (around 10 Hz for this prototype), not every rendered frame.
- `SendEmoteAsync` supports `sit`, `stand`, `wave`, and `greet`.
- Incoming server messages are raised through `ServerMessageReceived`; the game scene must map them to player objects and animations.
- The adapter does not contain player movement, touch controls, vehicles, reconnect logic, voice chat, or scene prefabs yet.

## Important limits

This adapter is source code only. It has not yet been imported into the SanAndreasUnity project or built as an Android APK. The Unity project itself still needs to be brought into this repository as a proper Git submodule. Test on real Android devices before assuming that every selected scripting backend behaves identically.
