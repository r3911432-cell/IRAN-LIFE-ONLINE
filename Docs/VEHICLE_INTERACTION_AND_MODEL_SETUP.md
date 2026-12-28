# Vehicle interaction, dashboard and 3D model setup

## Scope

The Unity runtime includes a local prototype flow for approaching, entering, driving and exiting a vehicle. The driving HUD now includes a speed readout in km/h, a reverse/neutral/drive indicator, and a short input status label.

This feature is deliberately separate from final vehicle art: it does not generate car geometry and does not treat primitive shapes as finished assets.

## Required vehicle prefab

Use a complete original or properly licensed 3D vehicle model as the prefab root. Add:

- A Rigidbody with tuned mass, drag and centre of mass.
- A main body collider and wheel/ground collision setup appropriate to the model.
- \`PrototypeVehicleController\`.
- A unique stable Network Vehicle ID, such as \`sedan_01\`. Do not duplicate IDs between placed vehicles.
- Child anchor transforms named \`DriverEntryPoint\`, \`DriverSeatRoot\` and \`DriverExitPoint\`.

Assign the anchors to the controller. The entry point belongs outside the driver's door; the seat root belongs where the character root should be positioned while seated; the exit point belongs clear of the body and nearby obstacles. The seat root should use unit scale and point forward in the same direction as the vehicle.

## Scene setup

1. Add \`MobileVehicleInteraction\` to the same bootstrap object as the other mobile controls.
2. Assign the local player's root transform.
3. Assign the local player's \`MobileThirdPersonController\`.
4. Assign the scene camera's \`MobileCameraOrbit\`.
5. Add one or more vehicle prefabs to the scene, each with the required Rigidbody, colliders, controller and anchors.

The interaction HUD creates its own button. It only appears when an unoccupied vehicle is within the configured entry range. Once seated, the player controller and CharacterController are disabled, the character root is parented to the seat anchor, and the camera follows the vehicle. GAS, BRAKE, LEFT and RIGHT are hold controls: input is removed as soon as the button is released or focus is lost. EXIT restores the character's previous parent, movement controller and camera target.

While inside the vehicle, a dashboard displays the current speed in km/h plus R (reverse), N (neutral) or D (drive). The small status line reflects whether the player is accelerating, braking or coasting.

## Important boundaries

- This is currently local-only. The player's transform may continue to be sent by the existing position sync, but vehicle state, vehicle ownership, authoritative physics and remote vehicle model replication are not implemented.
- The Network Vehicle ID is groundwork for the next vehicle replication milestone; assigning an ID does not itself make the vehicle networked.
- No Unity scene, APK or real-device test has been produced by adding these source files.
- The temporary greybox vehicle created by \`PrototypeWorldBuilder\` is not final art. The final prototype should use a full 3D vehicle asset with working doors/seats/wheels and proper material setup.
- Use only original assets or models/textures whose licenses permit redistribution. Do not add proprietary GTA game data to this repository.
