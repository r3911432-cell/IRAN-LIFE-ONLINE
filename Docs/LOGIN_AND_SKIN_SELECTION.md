# Login and character skin selection

The Unity Android client includes a runtime account panel for registration and login, followed by an authenticated WebSocket connection. After the server confirms the connection, `MobileSkinSelectionPanel` opens and presents six prototype appearance choices: Urban Blue, Urban Red, Forest, Sand, Graphite, and Violet.

## Setup

1. Add `IranLifeOnlineClient` to a persistent scene object and configure its HTTPS API base URL.
2. Add `MobileAccountPanel` and assign the client. It creates the login/register interface at runtime.
3. Add `MobileSkinSelectionPanel` and assign the same client.
4. Assign the local character's Renderer components to `localCharacterRenderers` if you want the selected colour to tint the current placeholder character.
5. Assign `NetworkPlayerRoster` and a remote-player prefab. On the prefab's `RemotePlayerView`, optionally assign `appearanceRenderers`; when empty, the view searches child renderers automatically.

## How saving works

When the player confirms a selection, the Unity client sends a `skin` WebSocket message. The server validates the ID against its six-item allow-list, applies a short change cooldown, and persists the selection in `player-skins.json` in the configured server data directory. Writes use a temporary file followed by an atomic replace.

When the player joins again, the server restores the saved skin into the initial player state. Other players receive a `playerSkinChanged` event and update the remote character's appearance. A new player also receives the saved appearance of everyone already online through `worldSnapshot`.

The local PlayerPrefs entry is only a convenience cache for the picker. The server copy is authoritative. Passwords and session tokens are never stored in PlayerPrefs.

## Current limits

These six choices are prototype colour variants, not finished character models, outfits, or clothing inventories. The appearance renderer tints the assigned placeholder renderers; production character customization will need original or properly licensed models, material slots, and a server-owned catalog of unlocked items. The project still needs Unity scene assembly and device validation.
