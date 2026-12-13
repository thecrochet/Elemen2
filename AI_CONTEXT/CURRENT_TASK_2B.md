# Current task: Hub Phase 2B (Antigravity, scene only)

To start it: copy this whole file over `AI_CONTEXT/CURRENT_TASK.md`.

Goal: wire the hub's 5 locks, dark/lit chips, CPU faces and gravity shafts in `Assets/Scenes/Hub/HUB.unity`. No code.
Mode: level
Files you may touch: Assets/Scenes/Hub/HUB.unity, AI_CONTEXT/HUB_PLAN.md
Files you must not touch: all scripts, prefab assets, materials, HubLayout.asset, Project Settings
Docs to read: AI_CONTEXT/HUB_PLAN.md sections 2, 3 and 5
Done when: every check in "Verify" passes, 0 new Console errors/warnings, scene saved
Report: standard format from AGENTS.md; stop after 2B

## Rules for this task
- Do not add objects or components INSIDE `HUB_LAYOUT` (referencing its objects in a field is fine).
- Prefabs are in `Assets/Prefabs/Hub/`, materials in `Assets/ART/Materials/Hub/`. Never Apply overrides to a prefab.
- Positions are world positions (x, y, z). Rotations are Euler (x, y, z).

## 1. Portals and returns
| Object | Position | Rotation |
|---|---|---|
| FirePortal | -160, 1.6, 160 | 0, 315, 0 |
| EarthPortal | 160, 1.6, 160 | 0, 45, 0 |
| AirPortal | -160, -23.4, -160 | 0, 225, 0 |
| WaterPortal | 160, 21.6, -160 | 0, 135, 0 |
| CorePortal (on the ceiling) | -16, 58.4, -16 | 0, 225, 180 |
| SecretPortal (Secret A, top of Fire_Tower_5) | -165, 15.6, 99 | 0, 45, 0 |
| Fire_Return | -157.2, 0.05, 157.2 | 0, 135, 0 |
| Earth_Return | 157.2, 0.05, 157.2 | 0, 225, 0 |
| Air_Return | -157.2, -24.95, -157.2 | 0, 45, 0 |
| Water_Return | 157.2, 20.05, -157.2 | 0, 315, 0 |
| Core_Return (on the floor, a respawn resets gravity) | 10, 0.05, 2 | 0, 0, 0 |

Leave `SecretPortal`'s World and RequiredStars values as they are.

## 2. Fire lock
- `Fire_Slates/FireContact1`: -40.4, 0.5, 36.4. `Fire_Slates/FireContact2`: -36.4, 0.5, 40.4. Mode = Touch (default).
  Both are on the near side of the gap, left and right edge.
- `Lock_Fire`: Contacts = those two. ShowWhenOpen = `HUB_LAYOUT/Fire/Bridge_Fire_Gap`, `FirePortal`
  (replace the old `Bridge_Fire` reference). HideWhenOpen = empty.

## 3. Earth lock
- `Debris_Earth/Blocks`, `Blocks2`, `Blocks3`: positions (36.5, 2.25, 36.5), (38, 2.25, 38), (39.5, 2.25, 39.5);
  rotation 0, 45, 0; scale 8.4, 4.5, 2.1. Keep their DestructibleObject values (dash only, chain on).
- New `ContactPad` instance named `Contact_Earth` at 46, 0.5, 46: Mode = GroundPound, BoxCollider size 3, 1, 3,
  scale of `Base` 3, 0.1, 3 and of `LitVisual` 3.05, 0.12, 3.05; LitVisual material = M_Hub_Earth.
- `Lock_Earth`: Contacts = Contact_Earth. Blocks = the 3 debris. ShowWhenOpen = `EarthPortal`.
  HideWhenOpen = `Debris_Earth` (today it wrongly hides `Lock_Earth` itself).
- **Ask the user before testing:** ground pound is only earned in the Earth world, so a normal player can never
  press a GroundPound pad here. Suggested fix: Mode = Touch on `Contact_Earth`. Use what the user answers.

## 4. Air lock (hatch over the lid hole)
- `Blocks_air/Blocks (1)`: position -76, -0.5, -76; rotation 0, 0, 0; scale 8, 1, 8. Keep: ground pound only.
- Deactivate `Blocks_air/Blocks (2)` and `Blocks (3)`.
- `Lock_Air`: **set Id = `Air`** (the prefab says `Earth` by mistake). Blocks = only `Blocks (1)`.
  ShowWhenOpen = `AirPortal`. HideWhenOpen = `Blocks_air`.

## 5. Water lock
- New `ContactPad` named `Contact_Water` at 69.5, 20.5, -69.5 (on `Water_TopLanding`): Mode = GroundPound, size
  and scales as Contact_Earth, LitVisual material = M_Hub_Water.
- Add prefab `Lock_Water`: Contacts = Contact_Water. ShowWhenOpen = `HUB_LAYOUT/Water/Bridge_Water`, `WaterPortal`.

## 6. Core lock
- New `ContactPad` named `Contact_Core` at 10, 59.5, 10, rotation 180, 0, 0 (ceiling end of the main shaft):
  Mode = Touch; LitVisual material = M_Hub_Core_Purple.
- Add prefab `Lock_Core`: Contacts = Contact_Core. ShowWhenOpen = `CorePortal`.

## 7. CPU cube faces
Make an empty root `CPU_Faces` at 0, 0, 0. In it, 10 cubes **without colliders**: for each face one `Face_<Name>_Dark`
(material M_Hub_Dim) and one `Face_<Name>_Lit`, same position and scale.

| Name | Position | Scale | Lit material |
|---|---|---|---|
| Fire (west) | -4.06, 4, 0 | 0.1, 6, 6 | M_Hub_Fire |
| Earth (north) | 0, 4, 4.06 | 6, 6, 0.1 | M_Hub_Earth |
| Water (east) | 4.06, 4, 0 | 0.1, 6, 6 | M_Hub_Water |
| Air (south) | 0, 4, -4.06 | 6, 6, 0.1 | M_Hub_Air |
| Core (top) | 0, 8.06, 0 | 6, 0.1, 6 | M_Hub_Core_Purple |

Add each `_Lit` face to its lock's ShowWhenOpen and each `_Dark` face to its HideWhenOpen
(keep what is already in those lists).

## 8. Dark / lit chips
Make an empty root `HubGlow` with 5 children, each with `HubSocketGlow`:

| Child | Lock | Roots | DimBrightness |
|---|---|---|---|
| Glow_Fire | Lock_Fire | HUB_LAYOUT/Fire | 0.12 |
| Glow_Earth | Lock_Earth | HUB_LAYOUT/Earth | 0.12 |
| Glow_Air | Lock_Air | HUB_LAYOUT/Air | 0.12 |
| Glow_Water | Lock_Water | HUB_LAYOUT/Water | 0.3 (the stair must stay readable) |
| Glow_Core | Lock_Core | HUB_LAYOUT/Core | 0.12 |

Leave Override Colors off.

## 9. Gravity shafts
Make an empty root `GravityShafts`; add `GravityShaft` prefab instances. On each: Player = the scene's `Player`,
set Size (the column resizes itself).

| Name | Position | Size |
|---|---|---|
| Shaft_Grav_Main | 10, 0, 10 | 8, 60, 8 |
| Shaft_Grav_SecretE | 0, 0, -60 | 8, 60, 8 |
| Shaft_Grav_Core | 0, 45, 0 | 50, 15, 50 |

## 10. The "New Text" labels
`TerminalCanvas/Panel/TerminalText` and `CoreCounter/Canvas/Counter` are filled by scripts while playing
(`LevelSelectTerminal.ScreenText` uses the first). **Do not delete them.**

Save the scene.

## Verify
First run `Elemento/Hub/Reset Hub Locks` (Fire is already saved as open on this computer; the user clicks Reset).
Give powers with `PlayerLab` keys or the Player's cheat ticks. Leave Play mode at the end.
- At start: all chips dim, 5 dark faces, bridge gap missing, no portals.
- Each lock: solve it, chip fades up, face lights, bridge/portal appears. Stop and Play again: still open, no fade.
- GroundPound pads: a normal landing does nothing; a slam works, also from a small hop.
- Debris: a dash breaks the whole pile; check it cannot be climbed with wall jumps (report if it can).
- Air hatch: only a ground pound breaks it; you drop to y -25.
- Gravity: the flip button does nothing outside shafts; in a shaft it works; walking out on the ceiling drops you back.
- Core: flip in the main shaft, touch the contact, walk the ceiling, reach CorePortal.
- Portals and returns: each is on solid floor, not inside a block (screenshot each).

Tick 2B in `HUB_PLAN.md` section 7 when done.
