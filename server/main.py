"""Authoritative room-based multiplayer prototype for IRAN-LIFE-ONLINE."""
from __future__ import annotations

import asyncio
import json
import logging
import os
import re
import time
import uuid
from collections import defaultdict, deque
from dataclasses import dataclass, field
from typing import Any

from websockets.asyncio.server import ServerConnection, serve
from websockets.exceptions import ConnectionClosed

HOST = os.getenv("HOST", "0.0.0.0")
PORT = int(os.getenv("PORT", "8765"))
MAX_PLAYERS_PER_ROOM = int(os.getenv("MAX_PLAYERS_PER_ROOM", "50"))
MAX_MESSAGE_BYTES = 16 * 1024
MAX_NAME_LENGTH = 20
MAX_ROOM_LENGTH = 32
MAX_RATE_MESSAGES = 30
RATE_WINDOW_SECONDS = 5.0
TICK_INTERVAL = 1.0 / 15.0

ROOM_RE = re.compile(r"^[a-zA-Z0-9_-]{1,32}$")
EMOTES = {"sit", "wave", "idle", "dance", "cheer", "point"}

logging.basicConfig(
    level=os.getenv("LOG_LEVEL", "INFO"),
    format="%(asctime)s %(levelname)s %(message)s",
)
log = logging.getLogger("iran-life-server")


@dataclass(eq=False)
class Player:
    ws: ServerConnection
    player_id: str = field(default_factory=lambda: uuid.uuid4().hex[:12])
    name: str = "Player"
    room: str | None = None
    x: float = 0.0
    y: float = 0.0
    z: float = 0.0
    heading: float = 0.0
    emote: str = "idle"
    last_state: float = field(default_factory=time.monotonic)
    messages: deque[float] = field(default_factory=deque)


rooms: dict[str, dict[str, Player]] = defaultdict(dict)
players: dict[ServerConnection, Player] = {}


async def send(ws: ServerConnection, payload: dict[str, Any]) -> None:
    await ws.send(json.dumps(payload, separators=(",", ":"), ensure_ascii=False))


async def broadcast(room: str, payload: dict[str, Any], exclude: str | None = None) -> None:
    members = list(rooms.get(room, {}).values())
    if not members:
        return
    message = json.dumps(payload, separators=(",", ":"), ensure_ascii=False)
    results = await asyncio.gather(
        *(p.ws.send(message) for p in members if p.player_id != exclude),
        return_exceptions=True,
    )
    for result in results:
        if isinstance(result, Exception):
            log.debug("Broadcast send failed: %s", result)


def public_state(p: Player) -> dict[str, Any]:
    return {
        "id": p.player_id,
        "name": p.name,
        "x": p.x,
        "y": p.y,
        "z": p.z,
        "heading": p.heading,
        "emote": p.emote,
    }


def check_rate(p: Player) -> bool:
    now = time.monotonic()
    while p.messages and now - p.messages[0] > RATE_WINDOW_SECONDS:
        p.messages.popleft()
    if len(p.messages) >= MAX_RATE_MESSAGES:
        return False
    p.messages.append(now)
    return True


async def leave_room(p: Player) -> None:
    room = p.room
    if room is None:
        return
    rooms[room].pop(p.player_id, None)
    p.room = None
    await broadcast(room, {"type": "player_left", "id": p.player_id})
    if not rooms[room]:
        rooms.pop(room, None)


async def join_room(p: Player, room: str) -> None:
    if not ROOM_RE.fullmatch(room):
        await send(p.ws, {"type": "error", "code": "invalid_room"})
        return
    current = rooms.get(room, {})
    if p.player_id not in current and len(current) >= MAX_PLAYERS_PER_ROOM:
        await send(p.ws, {"type": "error", "code": "room_full"})
        return
    await leave_room(p)
    p.room = room
    rooms[room][p.player_id] = p
    await send(p.ws, {
        "type": "joined",
        "room": room,
        "self": public_state(p),
        "players": [public_state(other) for other in rooms[room].values() if other is not p],
    })
    await broadcast(room, {"type": "player_joined", "player": public_state(p)}, exclude=p.player_id)


def number(value: Any, default: float = 0.0, limit: float = 100000.0) -> float:
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        return default
    value = float(value)
    if value != value or abs(value) > limit:
        return default
    return value


async def handle_message(p: Player, data: Any) -> None:
    if not isinstance(data, dict):
        await send(p.ws, {"type": "error", "code": "invalid_message"})
        return
    kind = data.get("type")

    if kind == "join":
        room = data.get("room", "lobby")
        name = data.get("name", "Player")
        if not isinstance(name, str):
            name = "Player"
        p.name = "".join(ch for ch in name.strip() if ch.isprintable())[:MAX_NAME_LENGTH] or "Player"
        await join_room(p, room if isinstance(room, str) else "")
        return

    if kind == "ping":
        await send(p.ws, {"type": "pong", "time": time.time()})
        return

    if p.room is None:
        await send(p.ws, {"type": "error", "code": "join_room_first"})
        return

    if kind == "move":
        p.x = number(data.get("x"), p.x)
        p.y = number(data.get("y"), p.y)
        p.z = number(data.get("z"), p.z)
        p.heading = number(data.get("heading"), p.heading, 100000.0)
        p.last_state = time.monotonic()
        await broadcast(p.room, {"type": "player_moved", "player": public_state(p)}, exclude=p.player_id)
        return

    if kind == "emote":
        emote = data.get("emote")
        if emote not in EMOTES:
            await send(p.ws, {"type": "error", "code": "unknown_emote"})
            return
        p.emote = emote
        await broadcast(p.room, {
            "type": "player_emote",
            "id": p.player_id,
            "emote": emote,
        })
        return

    if kind == "voice_signal":
        # Signaling only; actual voice media must use WebRTC or a dedicated
        # media relay. Forward only to the named peer in the same room.
        target_id = data.get("target")
        signal = data.get("signal")
        if not isinstance(target_id, str) or not isinstance(signal, dict):
            await send(p.ws, {"type": "error", "code": "invalid_voice_signal"})
            return
        target = rooms[p.room].get(target_id)
        if target is None:
            await send(p.ws, {"type": "error", "code": "voice_peer_not_found"})
            return
        encoded = json.dumps(signal, separators=(",", ":"))
        if len(encoded.encode("utf-8")) > 8192:
            await send(p.ws, {"type": "error", "code": "voice_signal_too_large"})
            return
        await send(target.ws, {
            "type": "voice_signal",
            "from": p.player_id,
            "signal": signal,
        })
        return

    await send(p.ws, {"type": "error", "code": "unknown_message_type"})


async def handler(ws: ServerConnection) -> None:
    p = Player(ws=ws)
    players[ws] = p
    try:
        await send(ws, {
            "type": "hello",
            "protocol": 1,
            "player_id": p.player_id,
            "max_players_per_room": MAX_PLAYERS_PER_ROOM,
        })
        async for raw in ws:
            if len(raw.encode("utf-8") if isinstance(raw, str) else raw) > MAX_MESSAGE_BYTES:
                await send(ws, {"type": "error", "code": "message_too_large"})
                await ws.close(code=1009, reason="Message too large")
                break
            if not check_rate(p):
                await send(ws, {"type": "error", "code": "rate_limited"})
                await ws.close(code=1008, reason="Rate limit exceeded")
                break
            try:
                data = json.loads(raw)
            except (json.JSONDecodeError, UnicodeDecodeError):
                await send(ws, {"type": "error", "code": "invalid_json"})
                continue
            await handle_message(p, data)
    except ConnectionClosed:
        pass
    finally:
        await leave_room(p)
        players.pop(ws, None)


async def main() -> None:
    if not 1 <= MAX_PLAYERS_PER_ROOM <= 100:
        raise ValueError("MAX_PLAYERS_PER_ROOM must be between 1 and 100")
    log.info("Starting IRAN LIFE ONLINE server on %s:%s", HOST, PORT)
    async with serve(
        handler,
        HOST,
        PORT,
        max_size=MAX_MESSAGE_BYTES,
        ping_interval=20,
        ping_timeout=20,
        close_timeout=5,
    ):
        await asyncio.Future()


if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        log.info("Server stopped")
