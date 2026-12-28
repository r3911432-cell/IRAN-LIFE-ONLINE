# Local mission board and objective checkpoints

## What is included

The Unity runtime includes a small mission loop for the first open-world prototype:

- A mission board lists up to four missions configured in the Inspector.
- A player can accept one mission at a time.
- Each mission contains ordered objectives.
- Checkpoint trigger volumes advance only the next expected objective.
- A checkpoint may be reached by the local third-person character or by the locally driven prototype vehicle.
- The mobile HUD shows the active mission, current objective and objective count.

This is a local gameplay prototype. Mission acceptance and progress are currently held in memory on the device. They are not synchronized to the server, shared with party members, saved to an account, or restored after the app closes.

## Scene setup

1. Add one \`MissionManager\` component to a scene bootstrap object.
2. In its Missions array, add up to four mission definitions.
3. Give each mission a unique \`missionId\`, a title, a short description and an ordered Objectives array.
4. Give each objective a unique \`objectiveId\` within its mission and a short player-facing description.
5. Add \`MobileMissionPanel\` to a scene bootstrap object. Assign the MissionManager reference, or leave it empty to find the scene manager automatically.
6. For every checkpoint/interact location, add a trigger collider and \`MissionObjectiveTrigger\`. Enter the exact missionId and objectiveId from the matching Inspector definition.
7. Make sure the checkpoint volume is placed at the actual location in the world and that the local player/vehicle colliders can enter it.

The objective trigger sets its Collider to Is Trigger if it was not already enabled. Character checkpoints detect the local \`MobileThirdPersonController\`; vehicle checkpoints detect a \`PrototypeVehicleController\` whose local driver seat is occupied.

## Example mission definition

Create a mission in the Inspector with:

- Mission ID: \`city_intro\`
- Title: \`First Day in the City\`
- Description: \`Explore the meeting points around the starter district.\`
- Objective 1 ID: \`reach_square\`, description: \`Reach the central square.\`
- Objective 2 ID: \`visit_garage\`, description: \`Drive to the garage entrance.\`
- Objective 3 ID: \`reach_market\`, description: \`Continue to the market checkpoint.\`

Place a MissionObjectiveTrigger at each checkpoint and enter the matching IDs. Objectives must be completed in order; entering a future checkpoint early will not skip the current objective.

## Limitations and next work

- The panel displays the first four configured missions; use four or fewer until a scrollable mission list is added.
- Progress is local and resets when the app/scene is restarted.
- The server currently has no mission accept, objective-complete or persistent mission-progress messages.
- Rewards, money, inventory, party missions, NPC dialogue, and server-authoritative completion are not part of this increment.
- Before giving rewards or persisting player progress, the server must validate the objective and complete the state change in a database transaction. A client message alone must never grant money or owned items.
- Use original or properly licensed models, props and environment assets for mission locations. The mission system does not create placeholder geometry or final art.
