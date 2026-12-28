# WebSocket protocol v1

Connect to the server's WebSocket URL. The server sends \`hello\` with a temporary player ID.

## Join a room
Client:
\`\`\`json
{"type":"join","room":"lobby","name":"PlayerOne"}
\`\`\`
Server replies with \`joined\`, containing \`self\` and the current \`players\` list. Other members receive \`player_joined\`.

## Movement
Client:
\`\`\`json
{"type":"move","x":1.0,"y":0.0,"z":2.0,"heading":90.0}
\`\`\`
Other members receive \`player_moved\`. The prototype relays bounded numeric state; production movement must add authoritative physics, speed validation and reconciliation.

## Emotes
Client:
\`\`\`json
{"type":"emote","emote":"sit"}
\`\`\`
Allowed values: \`sit\`, \`wave\`, \`idle\`, \`dance\`, \`cheer\`, \`point\`. Room members receive \`player_emote\`.

## Voice signaling
The server supports forwarding a small \`voice_signal\` JSON object to a peer in the same room. This is signaling only; it does not carry voice audio. A client still needs WebRTC media capture and a suitable STUN/TURN or SFU/media relay service. Voice should be proximity-gated by the server before production use.

## Other messages
- \`{"type":"ping"}\` → \`{"type":"pong",...}\`
- \`player_left\` is broadcast when a peer disconnects or changes rooms.
- Errors use \`{"type":"error","code":"..."}\`.

Limits: 16 KiB per message, 30 messages per 5 seconds per connection, room names up to 32 ASCII letters/digits/underscore/hyphen, and 50 members per room by default. Configure the room limit with \`MAX_PLAYERS_PER_ROOM\`.
