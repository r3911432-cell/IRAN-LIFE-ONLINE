# Server-backed story mission: First Day in the City

## What is included

The server owns the starter story mission `city_intro` (First Day in the City). It has an ordered route of three objectives, pays IR Credits on each accepted checkpoint, prevents replay after completion, and stores each player's progress in `player-careers.json`.

Mission state belongs to each account. It is not a shared co-op mission; cooperative Courier/Taxi work remains a separate system. The server validates the mission ID, objective order, area, checkpoint distance and minimum elapsed time, computes rewards itself, and persists the reward and progress together.

## Starter mission

The mission board is in the central square at world position `(0, 0, 0)`, with a 16-unit interaction radius. Accept `city_intro` there.

| Order | Objective ID | Player instruction | Position | Radius | Minimum time | Reward |
| --- | --- | --- | --- | ---: | ---: | ---: |
| 1 | `reach_square` | Reach the central square. | (0, 0, 0) | 8 | 2 sec | 40 CR |
| 2 | `visit_garage` | Visit the vehicle garage. | (5, 0, 7) | 8 | 4 sec | 60 CR |
| 3 | `reach_market` | Continue to the district market. | (20, 0, 20) | 10 | 6 sec | 90 CR |

The complete mission pays 190 IR Credits. The server pays each checkpoint once and records `city_intro` as completed after the final objective. Replaying a completed mission is rejected. Cancelling an unfinished mission clears the active route but does not reverse rewards already paid.

## Scene setup

1. Add one `MissionManager` component to a scene bootstrap object and assign the shared `IranLifeOnlineClient` (or leave it empty to find the client automatically).
2. In the Inspector, add a mission with ID `city_intro`, title `First Day in the City`, and the description shown above.
3. Add exactly three ordered objectives with IDs `reach_square`, `visit_garage` and `reach_market`. The Inspector descriptions may be localized, but the IDs and order must match the server catalogue.
4. Add `MobileMissionPanel` to a scene bootstrap object. It displays the server's objective and progress, sends accept/cancel requests, and shows the latest reward notice.
5. Add `MissionObjectiveTrigger` to a trigger collider at each checkpoint. Enter the matching `city_intro` mission ID and objective ID. Place the trigger centers at the positions in the table and use the matching radii.
6. Ensure local character and locally driven vehicle colliders can enter the volumes.

The objective trigger sets its Collider to Is Trigger if needed. Character checkpoints detect the local `MobileThirdPersonController`; vehicle checkpoints detect a `PrototypeVehicleController` whose local driver seat is occupied. In an online session, the trigger only submits the objective ID; server confirmation advances the HUD and awards any credits.

## Protocol

After joining, the server sends `missionState`. Client requests use the authenticated WebSocket session:

```json
{"type":"mission","action":"sync"}
{"type":"mission","action":"start","missionId":"city_intro"}
{"type":"mission","action":"complete","objectiveId":"reach_square"}
{"type":"mission","action":"cancel"}
```

The `missionState` payload contains the active mission, next objective details and coordinates, completion IDs, wallet balance, and the next objective's availability time. It also reports `rewardPaid`, `missionCompleted` and a user-facing `notice` after an action. A client cannot submit a reward, progress index, completed-mission list or wallet balance.

## Limits

- Only the server-catalogued `city_intro` mission is currently available. The Inspector list must use matching IDs; adding another UI mission does not make it server-approved.
- Mission progress is individual and not synchronized as a shared party objective.
- The server's movement validation bounds client-reported displacement and corrects oversized steps, but character collision and vehicle physics are not fully server-authoritative. These checks are prototype validation, not a complete anti-cheat system.
- The JSON career store is for one server instance. Migrate to a transactional database before public release or multiple server replicas.
- Use original or properly licensed models, props and environment assets for mission locations. The mission system does not create placeholder geometry or final art.
