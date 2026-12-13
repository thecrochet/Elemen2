# Current task: Hub Phase 4B (Antigravity, scene only)

To start it: copy this whole file over `AI_CONTEXT/CURRENT_TASK.md`.

Goal: place the Air and Water interior objects in `Assets/Scenes/Hub/HUB.unity`. No code.
Mode: level
Files you may touch: Assets/Scenes/Hub/HUB.unity, AI_CONTEXT/HUB_PLAN.md
Files you must not touch: all scripts, prefab assets, existing materials, HubLayout.asset, Project Settings
Docs to read: AI_CONTEXT/HUB_PLAN.md sections 1 and 9
Done when: every check in "Verify" passes, 0 new Console errors/warnings, scene saved
Report: standard format from AGENTS.md; stop after 4B

## Rules for this task
- Do not add or move anything INSIDE `HUB_LAYOUT`. Never Apply overrides to a prefab.
- Positions are world (x, y, z), rotations are Euler. Every root scale stays 1, 1, 1. Resize with the fields in the tables.
- After setting a NeonBlock Size, check that the BoxCollider and `Visual` followed.

## 0. Before anything (the user does this)
1. Check that `HubLayout.asset` has **281 entries** (it had 188). If it still has 188, STOP: step 4A was not finished.
2. The user clicks `Elemento/Hub/Build Layout`. The dialog must say **CREATE (93)**, **DELETE (0)**. Then Build.

## 1. Air: make an empty root `Air_Interior` at 0, 0, 0
**Hatches** = `Assets/Prefabs/Level/Interactables/Variants/DashWall_PoundOnly.prefab` (pivot = top-left). `Visual` material: `M_Hub_Earth`.

| Name | Position | NeonBlock Size |
|---|---|---|
| Hatch_Air_1 | -128, -25, -123 | 6, 1, 6 |
| Hatch_Air_2 | -128, -32, -90 | 6, 1, 6 |

**Lifts** = `Assets/Prefabs/Level/Platforms/MovingPlatform 1.prefab` (pivot = centre). `Visual` material: `M_Hub_Air`. Smooth Ends on.

| Name | Position | NeonBlock Size | Travel | Speed | Pause At Ends |
|---|---|---|---|---|---|
| Lift_Court | -151.5, -30.3, -151.5 | 6, 1, 6 | 0, 4.82, 0 | 3 | 1.5 |
| Lift_Lobby | -165.5, -37.3, -151.5 | 6, 1, 6 | 0, 36.82, 0 | 8 | 1.5 |
| Mover_Deep | -145.5, -39.5, -90 | 4, 1, 4 | -10, 0, 0 | 4 | 1 |

**Lid cover** = `Assets/Prefabs/Level/Platforms/OneWayPlatform.prefab` (pivot = top-left, CellSize 0.5: do not change it)

| Name | Position | NeonBlock Size | Values |
|---|---|---|---|
| OneWay_Air_Lid | -169, 0, -151.5 | 14, 1, 14 (= 7 x 0.5 x 7) | **Allow Drop Through OFF**; `Visual` material `M_Hub_Air` |

**Wind** = `Assets/Prefabs/LEVEL/Interactables/UpdraftFan.prefab` and `GustLane.prefab`. Leave all other values.
**Never move or turn these:** in 3D the wind is endless along the object's blue axis. These positions keep it inside layer 3.

| Name | Prefab | Position | Rotation | Values |
|---|---|---|---|---|
| Fan_C_Out | UpdraftFan | -110, -39, -91 | 0, 0, 0 | Width 6, Height 6; child `FanBase` scale X 6 |
| Gust_C_Out | GustLane | -110, -34, -108 | 0, 90, 0 | Length 28, Width 4 |
| Fan_C_Back | UpdraftFan | -112, -39, -136 | 0, 90, 0 | Width 6, Height 6; child `FanBase` scale X 6 |
| Gust_C_Back | GustLane | -136.5, -34, -136 | 0, 180, 0 | Length 38, Width 4 |

**Empty spots:** `Spot_Atom_29` at -107, -38, -129; `Spot_SecretPortal_C` at -107, -37.4, -136.

## 2. Water: make an empty root `Water_Interior` at 0, 0, 0
**Canopies and ice** = `Assets/Prefabs/Level/Platforms/IceSurface.prefab` (pivot = top-left, Z centred). Acceleration 40 everywhere.

| Name | Position | NeonBlock Size | Deceleration |
|---|---|---|---|
| Canopy_1 | 160, 31, -107 | 10, 1, 26 | 20 |
| Canopy_2 | 160, 31, -133 | 10, 1, 26 | 8 |
| Ice_1 | 98, 21.5, -79 | 6, 1, 4 | 20 |
| Ice_2 | 107, 23, -79 | 6, 1, 4 | 20 |
| Ice_4 | 129, 26, -79 | 8, 1, 4 | 8 |

**Moving ice** = `MovingPlatform 1.prefab`, plus an added `IceSurface` component. `Visual` material: `M_Level_Ice`.

| Name | Position | NeonBlock Size | Travel | Speed | Pause At Ends | Acceleration / Deceleration |
|---|---|---|---|---|---|---|
| Ice_3 | 117, 24, -79 | 4, 1, 4 | 8, 0, 0 | 3 | 1 | 40 / 20 |
| Ice_5 | 141, 27, -79 | 4, 1, 4 | 6, 0, 0 | 3 | 1 | 40 / 8 |

**Pads** = `Assets/Prefabs/LEVEL/Interactables/VaporPad.prefab` and `IcePad.prefab`. **Width 8** on all.
Vapor pads are on the floor (rotation 0, 0, 0); Ice pads are on the ceiling (rotation 0, 0, 180).

| Name | Position | | Name | Position |
|---|---|---|---|---|
| Vapor_1_In | 165, 20, -101 | | Ice_Pad_1_In | 165, 30, -116 |
| Vapor_1_Back | 165, 20, -112 | | Ice_Pad_1_Back | 165, 30, -97 |
| Vapor_2_In | 165, 20, -128 | | Ice_Pad_2_In | 165, 30, -143 |
| Vapor_2_Back | 165, 20, -139 | | Ice_Pad_2_Back | 165, 30, -124 |

**Shafts** = `Assets/Prefabs/Hub/GravityShaft.prefab`, under the existing root `GravityShafts`. Player = the scene's `Player`.

| Name | Position | Size |
|---|---|---|
| Shaft_Grav_Water_1 | 165, 20, -107 | 10, 10, 26 |
| Shaft_Grav_Water_2 | 165, 20, -133 | 10, 10, 28 |
| Shaft_Grav_SecretD_Entry | 84, 20, -146 | 8, 18, 8 |
| Shaft_Grav_SecretD_Dome | 92, 32, -146 | 26, 6, 12 |

**Empty spots:** `Spot_Atom_30` at 102, 33, -143; `Spot_SecretPortal_D` at 102, 33.6, -149, rotation 0, 270, 0;
`Spot_Diamond_IcePath` at 154, 30, -79.

Save the scene.

## Verify (Play mode; leave it at the end)
Use `PlayerLab` keys or the Player's cheat ticks for powers.

**Air, without ground pound**
- [ ] On the lid, at (-165.5, 0, -151.5): walking, jumping, dashing and **stick back + jump** never drop the ball through the cover,
      with the lift up and with the lift down.
- [ ] Hatches 1 and 2 do not break with a dash. No way into the portal court from the -25 floor.

**Air, first visit (dash + ground pound, NO double jump, NO glide)**
- [ ] Trace -> pound Hatch 1 -> tunnel -> Lift_Court -> AirPortal. The slam stops at -32.
- [ ] From the court, Lift_Lobby carries the ball through the cover and leaves it standing on the lid when it goes back down.
- [ ] Standing at the very edge of each lift while it passes a floor: the ball is not stuck or pushed out of the world.
- [ ] Standing under each lift while it comes down: the ball survives.
- [ ] Hatch 2 -> islands -> Mover_Deep -> Dock -> Lift_Lobby. A fall brings the ball back to `CP_Air_Deep`.
- [ ] Secret C cannot be reached (best try: run + jump + dash from the fan island).

**Air, with double jump + glide**
- [ ] Fan -> gust -> release glide -> land on the Secret C island. Then the other fan and gust -> Dock.
- [ ] Gliding in the tunnel: no wind.

**Water, first visit (everything except flip)**
- [ ] Trace -> hall -> Vapor -> ceiling 1 -> Ice pad -> Vapor -> ceiling 2, over the ridge -> Ice pad -> court -> WaterPortal.
- [ ] The way back out works too, walking and running. The ball is never left without a pad.
- [ ] Ceiling 1 feels mild, ceiling 2 clearly more slippery. Crossing from one to the other never drops the ball.
- [ ] Ice path to the look-out with normal jumps.
- [ ] No way into Secret D (double jump under the hood; glide from the tower top and from the tall pipe).

**Water, with flip**
- [ ] The flip works inside the hall and does nothing on the open chip floor.
- [ ] Secret D: hood -> dome ceiling -> down -> under the curtain -> up over the kerb -> down next to the spots. And back out.

**Both**
- [ ] The camera stays usable in the Air tunnel, in the hall and in the dome (report if not; do not change camera settings).

Tick 4B in `HUB_PLAN.md` section 7 when done.
