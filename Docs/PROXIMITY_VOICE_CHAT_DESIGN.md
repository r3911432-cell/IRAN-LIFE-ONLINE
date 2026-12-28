# Proximity voice chat: implementation design

## Current state

Voice chat is **not implemented yet**. The game server deliberately replies with `voice_not_ready` to a `voice` message. The nearby text-chat feature is separate and does not capture or transmit audio.

## Intended design

Use a dedicated WebRTC-compatible Selective Forwarding Unit (SFU) or a managed voice provider. The game simulation server must not carry raw microphone audio over its player-state WebSocket.

The expected flow is:

1. A player explicitly enables voice and grants the operating system microphone permission.
2. Push-to-talk is the initial default. The microphone is not captured while voice is disabled or the talk control is released.
3. The client asks the authenticated game server for a short-lived voice join grant.
4. The game server verifies the active account session and derives the eligible voice audience from its own player state. The client must not submit an arbitrary room name, target player, position, or audience list.
5. The voice provider accepts only the short-lived grant and forwards audio to players currently eligible by the server's proximity rules.
6. When players move between areas or outside the voice radius, the game server updates the provider's subscription/room membership. Audio fades with distance on the client.

The provider integration must support secure transport, short-lived credentials, server-controlled subscription changes, participant removal, and a way to revoke access when a game session ends.

## Safety and privacy requirements

- Voice is optional; a player can play with voice disabled.
- Push-to-talk is the starting mode. Do not start background microphone capture automatically.
- Provide per-player mute and block controls, plus a clear report path before enabling public voice.
- Do not record or store voice by default.
- Display a clear microphone-active indicator and a clear way to leave voice.
- Do not expose a player's email, login token, or other account secrets to the voice provider.
- Keep voice moderation and reporting separate from the audio transport; the SFU is not a moderation system.
- Keep initial voice tests private with people the project owner knows. Public voice needs an abuse-report workflow, moderation rules, retention policy, and parental/privacy controls first.

## Spatial rules

- The game server is authoritative for the last accepted player position and current world/interior.
- Players in different worlds, interiors, or isolated instances must not hear one another.
- A configurable voice radius is separate from the text-chat radius and must be tuned after real map scale and network latency are known.
- The SFU receives only the data needed to update eligible subscriptions. It must not trust a client-provided list of listeners.
- If the provider cannot update subscriptions safely as players move, it is not suitable for this game.

## Provider-neutral integration contract

The eventual server adapter needs operations equivalent to:

- Create a short-lived join credential for the authenticated player.
- Move a participant into the currently authorized voice scope.
- Update the participant's allowed listeners/subscriptions when proximity changes.
- Remove/revoke the participant on disconnect, logout, ban, or session expiry.
- Report provider readiness without returning credentials or private participant data.

No provider has been selected and no voice keys/secrets are configured in this repository. Do not add a real provider SDK or claim working voice until hosting, provider choice, credentials, the client WebRTC stack, and moderation controls are all in place.

## Implementation milestones

1. Choose a provider based on Android support, privacy terms, latency from intended player regions, concurrency limits, and cost.
2. Add server-side token issuance and proximity authorization using server-owned positions.
3. Add Android push-to-talk, permission flow, mute/block/report UI, and visible microphone status.
4. Add subscription updates for players entering/leaving the allowed voice radius.
5. Validate with two Android devices on different networks, then gradually increase player count.
