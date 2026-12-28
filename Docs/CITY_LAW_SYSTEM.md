# City-law gameplay (prototype)

This is a fictional, non-violent city-law loop for the Isfahan prototype. It covers server-measured traffic citations, a marked police service centre, timed detention and a one-time lawyer appeal. It deliberately does not implement pursuits, weapons or evasion gameplay.

## How a citation is created

- The central district is a prototype speed zone centred at the city origin, with a radius of 120 Unity units.
- The server measures accepted vehicle displacement against elapsed server time. It does not trust only the speed number sent by the client.
- A traffic citation is recorded when the measured in-game speed exceeds 55 km/h inside that zone.
- A 20-second per-account citation cooldown prevents a burst of network updates from creating many citations.
- The persistent record is stored in `player-city-law.json`.

This movement validation is suitable for the current prototype only. Vehicle physics and collisions are not server-authoritative, so it is not a production anti-cheat guarantee.

## Case levels and sentence durations

| Active citations | Case level | In-game sentence |
|---:|---:|---:|
| 0–2 | Clear / citation notice | None |
| 3–4 | 1 | 1 minute |
| 5–6 | 2 | 5 minutes |
| 7–8 | 3 | 10 minutes |
| 9+ | 4 | 3 hours |

The player must visit the marked City Police Service Centre at prototype coordinates `(-110, 0, 110)` and choose **Process Case** in the LEGAL panel. Processing moves the player to the City Detention Centre marker. While the timer is active, movement, driving, jobs, purchases and other gameplay actions are blocked; chat and legal-service actions remain available.

Sentence deadlines are stored as UTC timestamps, so a reconnect or server restart does not reset an active sentence. When the sentence expires, three active citations are cleared and the player returns to the central spawn.

## Lawyer appeal

While detained, the LEGAL panel offers one lawyer appeal for the current sentence. An accepted appeal moves the sentence down one tier:

- 3 hours → 10 minutes
- 10 minutes → 5 minutes
- 5 minutes → 1 minute
- 1 minute → release

The appeal may be used once per sentence. The server persists appeal use and updated deadlines.

## Validation

The automated server test checks initial records, citation cooldown, processing eligibility and persistence across a store reload. Unity source validation checks that the legal panel and station marker are connected to the bootstrap. Actual gameplay and Android behavior still need a later Unity/device run.
