# Account authentication (prototype)

## Endpoints

| Method | Path | Purpose |
| --- | --- | --- |
| POST | `/api/auth/register` | Create an account and issue a session |
| POST | `/api/auth/login` | Verify credentials and issue a new session |
| GET | `/api/me` | Read the current account profile |
| POST | `/api/auth/logout` | Revoke the current session |

Register request:

```json
{
  "userName": "player_01",
  "displayName": "Player One",
  "password": "a-long-private-password"
}
```

Login request:

```json
{
  "userName": "player_01",
  "password": "a-long-private-password"
}
```

Successful registration/login returns a session with a random bearer token, an expiry time, and the public profile. Send the token as `Authorization: Bearer <token>` to the profile/logout endpoints and as `sessionToken` in the initial WebSocket `join` message.

## Current controls

- Username: 3–24 English letters, digits, or underscores. Stored in lowercase to make uniqueness case-insensitive.
- Display name: 2–20 characters; control characters are rejected.
- Password: 12–128 characters.
- Password hashing: PBKDF2-HMAC-SHA256, 600,000 iterations, 16-byte random per-account salt, 32-byte derived hash.
- Session: 32 random bytes, 12-hour lifetime. Only the SHA-256 digest of the token is kept in memory.
- Authentication rate limit: 8 requests per minute per observed remote IP.
- Only one active game WebSocket connection per account.

## Persistence

Account profiles and password hashes are written to `accounts.json`; player appearance selections are written separately to `player-skins.json` in the same configured data directory. Both stores use a temporary file followed by an atomic replace. The data directory must be on persistent storage when deployed in a container.

Active sessions intentionally do not survive a server restart. A player must log in again. Session tokens must never be committed to Git, printed in logs, shared with another player, or embedded into a public game client.

## Important limits

This is an early prototype. It does not yet provide email verification, password recovery, account deletion, parental/privacy settings, multi-factor authentication, distributed session storage, or a full audit/abuse process. It is not ready for public registration. Use HTTPS for HTTP APIs and WSS for game connections, and keep testing private.

The JSON account file is a single-instance prototype store, not a production database. Move to PostgreSQL or another managed database, with backups and restore testing, before multiple server instances or public release.
