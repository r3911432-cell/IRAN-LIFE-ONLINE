# Engine baseline review

## Selected upstream project

- Project: [SanAndreasUnity](https://github.com/in0finite/SanAndreasUnity)
- Upstream branch reviewed: `dev`
- Pinned upstream commit: `f685c437f48721afc0787f27d22c85d96e8684c7`
- Upstream branch commit date: 2022-09-30
- Upstream license file: MIT
- Unity Editor version recorded by the project: `2020.3.26f1`

The project describes itself as an open-source reimplementation of the GTA San Andreas game engine in Unity. Its README documents Android testing and multiplayer modes (dedicated server, host, and client).

## Important constraints

1. **Not standalone yet.** The upstream README says a user-owned GTA San Andreas installation is required. For Android, it says PC-version game data must be copied to the target device. We must not bundle or redistribute Rockstar game data or other proprietary GTA assets.
2. **Separate dependency licenses.** The upstream project uses Git submodules: MirrorLite, UnityStandardAssets, NavMeshes, NetworkDiscoveryUnity, and UGameCoreUtilities. Their individual licenses and notices must be reviewed before redistribution.
3. **Mobile performance is unproven for our target.** Android support is documented, but we still need to build and profile on actual Android devices.
4. **Multiplayer capacity is unproven.** The upstream README documents multiplayer, but that is not evidence of stable 50-player sessions. The upstream multiplayer notes also mention vehicle synchronization/performance issues.
5. **Our game rules differ.** The intended game has no AI traffic or NPC population; moving characters and vehicles should be controlled by real players. Those systems will need to be identified and disabled or replaced.

## Safe integration approach

Add the upstream source as a Git submodule at `Engine/SanAndreasUnity`, pinned to the reviewed commit. This preserves the upstream repository and its own nested submodules instead of copying a snapshot and losing provenance. The exact local Git commands are in [Engine setup](../Engine/README.md).

Keep the MIT notice and check the licenses for every nested submodule and third-party plugin before shipping.

## Next engineering steps

1. Add the pinned upstream submodule and clone with recursive submodules.
2. Open the nested Unity project in Unity Editor 2020.3.26f1 or a carefully tested compatible version.
3. Confirm the editor can import the project and create an Android build.
4. Map the GTA-specific data-loading and asset pipeline.
5. Prototype one original test environment without GTA assets.
6. Test third-person touch controls, one vehicle, and 2–5 real players.
7. Only after those tests, evaluate persistence and larger server populations.
