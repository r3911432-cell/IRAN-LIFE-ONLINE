# Mobile gameplay, survival HUD and performance specification

Status: implementation contract for the next Android gameplay slice. This document distinguishes existing source code from work that is still required; it is not evidence of an Android build or device test.

## Non-negotiable product constraints

- The game is third-person.
- The visual target remains the stylized, low-poly/high-contrast world-art language of GTA: San Andreas. Do not drift toward photorealistic PBR rendering.
- Android compatibility and stable frame pacing take priority over optional visual effects.
- Do not add a rendering feature merely because it exists. Add it only when a measured visual or gameplay need justifies its CPU, GPU, memory, bandwidth, and battery cost.
- Do not replace final characters, vehicles, buildings, or environments with primitive shapes. Greybox primitives are temporary technical fixtures only.
- Test on the weakest supported Android device before increasing visual defaults. A universal FPS guarantee is not possible; record measured device, scene, resolution, frame-time, memory and thermal results.

## Existing implementation found in the repository

- `MobileThirdPersonController` already provides local CharacterController movement using a virtual joystick and camera-relative movement.
- `MobileCameraOrbit` already provides a mobile orbit camera.
- `MobileTouchHud` already creates the movement joystick.
- `MobileNeedsHud` is connected to the launch bootstrap and displays server-authoritative health, hunger and thirst values. It refreshes on inventory-state messages and respects the Android safe area.
- `NetworkPlayerRoster` now culls remote avatar visuals outside a configurable 140-unit range and refreshes visibility at a low frequency. Player state remains tracked so an avatar can appear again when it comes into range; this is client rendering culling, not server network-interest management.
- `DistanceImpostorView` already supports full 3D models at close range, authored multi-angle impostor sprites at distance, and culling beyond a configured distance. It still needs real, authored/licensed assets and scene integration.
- `InventoryStateDto` exposes server-supplied `health`, `hunger`, `hydration` and `energy` values. A separate always-visible HUD shows health, hunger and thirst; the bag panel also lists all four values.
- The server persists health and hunger with legacy-safe defaults, decays hunger/hydration/energy in five-minute buckets, and applies gradual health loss only after hunger or hydration has reached zero for a sustained period. Water restores hydration, snacks restore hunger and energy, and a first-aid kit restores health.
- The current project scene and avatar remain explicitly labelled technical greybox placeholders. No claim is made that final art is integrated.

## Required survival HUD

A compact, always-visible mobile HUD should show three separate values:

1. Health (جان)
2. Hunger (گرسنگی)
3. Hydration/thirst (تشنگی)

Requirements:
- Use simple flat bars/icons and short labels; no animated shader, blur, particles, or post-processing.
- Anchor the HUD inside safe screen margins and scale it with the existing CanvasScaler.
- Update the display only when a new authoritative inventory/status snapshot arrives or when a low-frequency UI refresh is needed. Do not allocate UI objects every frame.
- Keep the existing energy value as a separate gameplay stat only if its gameplay role remains useful; do not relabel energy as hunger.
- Health and hunger are now server-authoritative persisted values included in inventory snapshots; existing JSON career records receive safe defaults when the fields are absent. They are not client-controlled.
- Preserve backward compatibility for existing JSON career records by giving new fields safe defaults when old records are loaded.
- Apply food/water effects and any health consequences on the server. Client requests must not be trusted to set status values.
- Keep needs decay on elapsed-time buckets and persist only when a bucket changes; avoid per-frame network messages or disk writes.
- Define balanced, non-punitive decay rates and communicate low-status warnings clearly. Do not cause sudden health loss from one short disconnection.

## Map service: limited equipment shop

Planned feature, not yet implemented: one compact, clearly marked in-game equipment shop with a deliberately small, fictional game-only catalogue. Keep all item presentation and character/prop art within the GTA: San Andreas visual language. Purchases must use the existing server-authoritative wallet and inventory patterns; the client must never grant equipment locally. Reuse shared low-resolution assets and avoid a 3D showroom or preview animations. Do not include real-world firearm specifications or operational guidance. The physical shop building and final prop models must be original or properly licensed assets; temporary map markers remain greybox-only.

## Performance architecture

### Mandatory

- LOD: keep full models for nearby objects; use genuinely authored, visually consistent lower-detail models or impostors at distance. Transitions must not visibly pop where practical.
- Occlusion culling: configure and bake it for suitable static, room/building-heavy scenes after final geometry exists. Do not expect a runtime script to replace Unity's scene bake workflow.
- Current state: the launch camera explicitly enables Unity occlusion culling, but the greybox has no final baked occlusion data. Bake it only after the actual city/building meshes and static flags are integrated.
- Distance-based visibility: continue to avoid rendering distant decorative objects when they do not contribute meaningfully to the view.
- Profile CPU, GPU, memory, frame-time and thermal behavior on real Android hardware.

### Conditional only

These are optional experiments, not required features. Enable them only after a measurable visual need and a low-end Android profile justify their cost:

- Normal maps and roughness maps on selected materials only.
- Very low-cost ambient occlusion, disabled on the lowest graphics tier.
- A compact HDRI-derived skybox texture for the sky only; no runtime environment reflections.
- Soft shadows at low resolution and limited range, only on devices that can sustain the frame-time budget.
- Small, capped, short-lived particle effects for clear gameplay feedback.
- Texture atlases, GPU instancing, asset streaming and baked lighting only when the actual scene/content benefits from them.

### Excluded from the baseline

- Planar reflections.
- Subsurface scattering.
- Motion blur.
- Perceptual noise until a concrete gameplay purpose is identified.
- Expensive screen-space ambient occlusion.
- High-cost dynamic soft shadows and runtime HDRI reflections.
- Decorative particles with no gameplay value.

A simple skybox, restrained directional lighting, simple shadows, and carefully authored San Andreas-style textures are the default. Do not trade touch clarity, frame pacing, or low-end compatibility for cosmetic effects.

## Camera and mobile controls acceptance criteria

- Third-person camera follows behind the local character with configurable distance and height.
- Right-side touch drag rotates the camera without stealing joystick input or UI button touches.
- Movement remains camera-relative and uses the existing virtual joystick.
- UI remains within Android safe areas on tall and notched displays.
- Camera and movement do not require expensive per-frame scene searches or allocations.

## Survival HUD acceptance criteria

- Logged-out state shows neutral placeholders and does not invent values.
- After login, the always-visible HUD displays server-provided health, hunger and hydration.
- Drinking water changes hydration, food changes hunger/energy, and a first-aid kit changes health only after server processing.
- Status survives reconnect and server restart through persisted server records.
- HUD refresh is event-driven from status snapshots, with no per-frame network polling.
- Existing energy and flashlight values remain correctly labelled in the inventory screen.

## Release gate

No feature in this document is considered complete until the relevant server tests pass, Unity source/build checks pass, and the Android client is exercised on at least one low-end and one mid-range device. CI source checks alone do not prove Android runtime compatibility or a target FPS.
