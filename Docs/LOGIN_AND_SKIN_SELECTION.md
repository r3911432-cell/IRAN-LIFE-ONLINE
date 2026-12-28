# Login and character skin selection

The Unity Android client includes a runtime account panel for registration and login, followed by an authenticated WebSocket connection. After the server confirms the connection, `MobileSkinSelectionPanel` opens and presents six prototype appearance choices: Urban Blue, Urban Red, Forest, Sand, Graphite, and Violet.

## Setup

1. Add `IranLifeOnlineClient` to a persistent scene object and configure its HTTPS API base URL.
2. Add `MobileAccountPanel` and assign the client. It creates the login/register interface at runtime.
3. Add `MobileSkinSelectionPanel` and assign the same client.
4. Assign the local character's Renderer components to `localCharacterRenderers` if you want the selected color to tint the current placeholder character.
5. The selected skin index and ID are saved locally using PlayerPrefs. The picker is shown after successful login and server connection.

## Current limits

These six choices are prototype color variants, not finished character models or clothing. The choice is local to the device and is not yet stored in the account profile or sent to other players. Server-side skin persistence, remote-player appearance replication, model previews and actual character assets remain future work. Never store passwords or session tokens in PlayerPrefs.
