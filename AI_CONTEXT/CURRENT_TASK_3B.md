# Current task: Hub Phase 3B (Antigravity, scene only)

To start it: copy this whole file over `AI_CONTEXT/CURRENT_TASK.md`.

Goal: place the Fire and Earth interior objects and the 2B fixes in `Assets/Scenes/Hub/HUB.unity`. No code.
Mode: level
Files you may touch: Assets/Scenes/Hub/HUB.unity, Assets/ART/Materials/Hub/M_Hub_Lava.mat (new), AI_CONTEXT/HUB_PLAN.md
Files you must not touch: all scripts, prefab assets, existing materials, HubLayout.asset, Project Settings
Docs to read: AI_CONTEXT/HUB_PLAN.md sections 1 and 8
Done when: every check in "Verify" passes, 0 new Console errors/warnings, scene saved
Report: standard format from AGENTS.md; stop after 3B

## Rules for this task
- Do not add or move anything INSIDE `HUB_LAYOUT`. Never Apply overrides to a prefab.
- Positions are world (x, y, z), rotations are Euler. Every root scale stays 1, 1, 1 unless a table says otherwise.

## 0. Before anything (the user does this)
1. Check that `HubLayout.asset` has **188 entries** (it had 133). If it still has 133, STOP: step 3A (C) was not run.
2. The user clicks `Elemento/Hub/Build Layout`. The dialog must say **CREATE (55)**, **DELETE (0)**. Then Build.

## 1. Fixes from 2B
| Object | Change |
|---|---|
| `Debris_Earth/Blocks`, `Blocks2`, `Blocks3` | Position Y 2.25 -> **4** (keep X and Z); Scale Y 4.5 -> **8** (top at 8) |
| `Core_Return` | Position **12, 0.05, 2** |
| `Contact_Water` | Rotation 0, 135, 0 (lines up with the landing). BoxCollider Size **3, 1, 3** |
| `Contact_Water/Base` | Scale 3, 0.1, 3; material `M_Hub_Air` (white on the blue deck = "press me") |
| `Contact_Water/LitVisual` | Scale 3.05, 0.12, 3.05; keep `M_Hub_Water` (turns blue once pressed) |

`Lock_Air`: check that Id says `Air`. Nothing to change in the scene.

## 2. Lava material
Duplicate `M_Hub_Fire` into `M_Hub_Lava` (same folder). The chip is already red, so lava needs a filled surface:
Fill Color 1.2, 0.35, 0.03 (HDR); Edge Color 4, 1.6, 0.2 (HDR); Grid Color 2.5, 0.8, 0.1 (HDR); `_FillAlpha` 1.

## 3. Fire: make an empty root `Fire_Interior` at 0, 0, 0
Lava = prefab `Assets/Prefabs/Level/Foundation/KillPit.prefab`, rotation 0, 0, 0. Keep `Hazard` as it is.
On the `Visual` child: local position 0, 0, 0, rotation 90, 0, 0, material `M_Hub_Lava`.

| Name | Position | BoxCollider Size (Center 0, 0, 0) | `Visual` Scale |
|---|---|---|---|
| Lava_Pit | -132.5, 0.15, 95 | 15, 0.3, 20 | 15, 20, 1 |
| Lava_River_W | -150, 0.15, 118 | 40, 0.3, 12 | 40, 12, 1 |
| Lava_River_N | -120, 0.15, 155 | 12, 0.3, 30 | 12, 30, 1 |

| Name | Prefab | Position | Rotation | Values |
|---|---|---|---|---|
| FireStash_Door | `Assets/Prefabs/Level/Interactables/Variants/DashWall_DashOnly.prefab` | -162, 3, 80 | 0, 0, 0 | NeonBlock Size **1, 3, 4** (its pivot is the top-left corner) |
| Spot_Diamond_FireStash | empty object | -164, 1, 80 | 0, 0, 0 | none (diamond in Phase 5) |

`SecretPortal` does not move (-165, 15.6, 99). Keep its World and RequiredStars.

## 4. Earth: make an empty root `Earth_Interior` at 0, 0, 0
Pads = `Assets/Prefabs/Level/Interactables/BouncePad.prefab`. Keep Mode Spring, 26 / 36.5.
**Never tilt a pad (X or Z rotation):** the launch code removes the Z direction, so a tilted pad throws wrong in 3D.

| Name | Position | Rotation |
|---|---|---|
| Pad_Earth_1 (on Mesa_B) | 133.3, 3, 120 | 0, 90, 0 |
| Pad_Earth_2 (on Isle_1) | 144.3, 6, 122 | 0, 90, 0 |
| Pad_Earth_3 (on Isle_2) | 152, 9, 126.3 | 0, 0, 0 |

## 5. Secret B
Add 2 x `Assets/Prefabs/Hub/GravityShaft.prefab` under the existing root `GravityShafts`. Player = the scene's `Player`.

| Name | Position | Size |
|---|---|---|
| Shaft_Grav_SecretB_Entry | 145, 0, 80 | 8, 18, 8 |
| Shaft_Grav_SecretB_Tunnel | 153, 12, 80 | 26, 6, 12 |

Under `Earth_Interior`, two empty objects (things placed here are upside down, on the ceiling, whose face is at y 18):
- `Spot_Atom_28`: 163, 17, 83
- `Spot_SecretPortal_B`: 163, 16.4, 78, rotation 0, 270, 180

Save the scene.

## Verify (Play mode; leave it at the end)
Run `Elemento/Hub/Reset Hub Locks` first (the user clicks). Use `PlayerLab` keys or the Player's cheat ticks for powers.

**Fixes**
- [ ] Debris cannot be climbed with jump + wall kick. Also try to go AROUND its ends over the void (jump off the bridge
      edge, hold the wall). If that works, tell the user: suggested fix is Scale X 24 on the 3 blocks. Do not apply it alone.
- [ ] Back from the Core: the ball lands on flat floor, not against `Socket_Plus_X`.
- [ ] `Contact_Water` is easy to see from the landing; a slam turns it blue, a normal landing does nothing.

**Fire, only jump and wall jump (first visit)**
- [ ] Entrance -> Terrace A -> B -> C -> Ledge D -> 3 steps down -> FirePortal, and the same way back.
- [ ] No dry floor route around the rivers. Lava reads as lava next to the red floor.
- [ ] Each lava kills and the ball comes back on the Fire entrance pad.
- [ ] Steps 1 to 4 and the launch slab are easy.

**Fire, with dash but WITHOUT double jump**
- [ ] The portal platform cannot be reached: from the launch slab try jump + wall kick on the lip, at its corners,
      then dash back. Also try from the top of Tower_4. Report any success with the exact spot.
- [ ] The stash door breaks with a dash only; no other way in.

**Fire, with double jump**
- [ ] Launch slab -> portal platform works. The ball fits around the portal and does not fall in a crack at the rim.

**Earth, with dash**
- [ ] Mesa A -> B -> pad -> Isle 1 -> pad -> Isle 2 -> pad -> Isle 3 -> jump -> rampart -> drop into the court -> EarthPortal.
- [ ] Walking is enough (no Run). A fall lands on the chip floor and you can walk back to Mesa A.
- [ ] From the court, the 6 stairs lead back on top of the rampart.

**Secret B**
- [ ] With every power except Water: no way in (double jump below the hood; glide from Earth_Crag and from the rampart).
- [ ] With Water: flip under the hood, go up through it, walk the ceiling over the divider to the far end. Flip over the
      hole to come out. The camera stays usable inside (report if not).
- [ ] Walking along the whole tunnel ceiling never drops the ball (the two shafts overlap).

Tick 3B in `HUB_PLAN.md` section 7 when done.
