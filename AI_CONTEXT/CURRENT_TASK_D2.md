# Current task: Hub Phase D2 "DARK HUB", scene wiring and tests (Antigravity)

Goal: wire the dark hub in `HUB.unity`, move the Fire portal, set fog and background, then test every item in Play mode.
Why: the hub is a dead machine the player brings back to light. First puzzle: the two Fire conductors.
Mode: level
Files you may touch: Assets/Scenes/Hub/HUB.unity, AI_CONTEXT/HUB_PLAN.md (tick D2, add measured numbers)
Files you must not touch: every script, shader, material and prefab asset, HubLayout.asset, other scenes, Project Settings
Docs to read: AI_CONTEXT/HUB_PLAN.md section 10 only
Report: standard format from AGENTS.md; stop after D2

## 0. The USER clicks first (the agent waits)
1. `Elemento > Hub > Prepare Dark Hub (step 1)` -> Prepare.
2. Open `HUB.unity` -> `Elemento > Hub > Build Layout` -> Build. The delete list must be exactly: `Step_Water_1` to `Step_Water_9`
   (1 and 2 come back in the group `Water_Climb`). Anything else in that list: Cancel and report.

Agent check: `HubLayout.asset` has 332 entries, `Assets/Prefabs/Hub/HubDark.prefab` exists, Console 0 errors.

**Wiring rule:** most of these objects are prefab instances. Set values through `SerializedObject` + `ApplyModifiedProperties` (or
`component set_properties`). A value set directly from C# is LOST when Play mode starts. Read every slot back after saving the scene.

## 1. Delete from the scene (replaced)
`Fire_Slates`, `Debris_Earth`, `Blocks_air`. Nothing else.

## 2. Place
| Object | Position | Rotation | Notes |
|---|---|---|---|
| `HubDark` (prefab, one instance, at the scene root) | 0, 0, 0 | 0 | never move it: its cables use world numbers |
| `FirePortal` (existing) | -82, 1.6, 82 | 0, 315, 0 | |
| `Fire_Return` (existing) | -84.83, 0.05, 84.83 | 0, 135, 0 | |
| `Hint_Landslide` = `Prefabs/LEVEL/Interactables/DashZone` | 31.8, 0.06, 31.8 | 90, 315, 0 | Mode **Hint**, Size 6 x 3. The arrows must run toward the rocks |
| `Slide_Platter` = `Prefabs/Props/Earth/BG_DrivePlatter_Ring` | 38, 9.5, 41.5 | 35, 20, 25 | decoration, no collider. Wedged in the top of the pile: move it up to 2 u if it hides the keystone |

## 3. Wire (object -> field -> value)
| Object | Field | Value |
|---|---|---|
| `Lock_Fire` | Contacts | `HubDark/Conductor_A`, `HubDark/Conductor_B` |
| `Lock_Fire` | Show When Open | unchanged: `Bridge_Fire_Gap`, `FirePortal`, `Face_Fire_Lit` |
| `HubDark/FireBridge` (HubBridgeSpark) | Lock / Piece | `Lock_Fire` / `HUB_LAYOUT/Fire/Bridge_Fire_Gap` |
| `Lock_Earth` | Blocks | the 13 `Slide_*` objects of `HUB_LAYOUT/Earth_Landslide` |
| `Lock_Earth` | Hide When Open | `HUB_LAYOUT/Earth_Landslide`, `Slide_Platter`, `Hint_Landslide`, `Face_Earth_Dark` |
| `HubDark/EarthLandslide` (HubLandslide) | Keystone / Pile | `Slide_Keystone` / `HUB_LAYOUT/Earth_Landslide` |
| `Lock_Air` | Blocks | `Air_Pin_1`, `Air_Pin_2`, `Air_Pin_3` |
| `Lock_Air` | Hide When Open | `Air_Hatch`, the 3 pins, `Face_Air_Dark` |
| `Lock_Air`, `Lock_Earth` | Hide Delay | 1 |
| `HubDark/AirHatch` (HubDropHatch) | Lock / Hatch | `Lock_Air` / `Air_Hatch` |
| `HubDark/PinTrace_1`, `_2`, `_3` | Lit By Block / Lock | `Air_Pin_1`, `_2`, `_3` / `Lock_Air` |
| `HubDark/Motes_Fire`, `_Earth`, `_Air`, `_Water` | Zone | `Glow_Fire`, `Glow_Earth`, `Glow_Air`, `Glow_Water` |

`HubDark/Motes_Lobby`: Zone stays empty. `HubDark/Lights`: nothing to wire.

**HubGlow > Roots: ADD (keep the existing group in each list)**
| Object | Add |
|---|---|
| `Glow_Fire` | `Fire_Interior`, `FirePortal`, `SecretPortal` |
| `Glow_Earth` | `Earth_Interior`, `EarthPortal`, `Shaft_Grav_SecretB_Entry`, `Shaft_Grav_SecretB_Tunnel` |
| `Glow_Air` | `Air_Interior`, `AirPortal` |
| `Glow_Water` | `Water_Interior`, `WaterPortal`, `Shaft_Grav_Water_1`, `Shaft_Grav_Water_2`, `Shaft_Grav_SecretD_Entry`, `Shaft_Grav_SecretD_Dome` |
| `Glow_Core` | `CorePortal`, `Shaft_Grav_Core` |

Do NOT add `Earth_Landslide`, `Air_Pins`, `Water_Climb` or `Fire_Cables`: they use the lobby light.

## 4. Fog and background (scene values, not Project Settings)
- `Player Camera` > Background: (0.003, 0.004, 0.010), alpha 1.
- Window > Rendering > Lighting > Environment: Fog on, Exponential Squared, color (0.003, 0.004, 0.010), density 0.004.
- The neon blocks do not use Unity's fog: their own fade (110 to 340) does that job. The fog is for the few other objects.

## 5. Play-mode tests (report pass / fail + the number)
Before: `Elemento > Hub > Reset Hub Locks`. Two confirmation runs at most per item.

**Light**
1. Spawn: ball halo, dim lobby and CPU cube, aurora barely there. The 4 chips are outlines only; no sign or color detail of them reads.
2. Each opened world: its chip lights up in about 3 s, the lobby and the aurora get a little brighter.
3. `HubDark/Lights > Test Opened Worlds` = 5 in Play mode, wait 15 s: lobby and aurora fully alive, nothing brighter than the gameplay lines.

**Fire (no power)**
4. Neither pad is in the first picture at the spawn. Both cables lead to the bridge.
5. One pad alone: lit, its cable drains back, dark again 7 s after leaving it, spark + sound, the bridge stays broken.
6. Run A -> B and B -> A. Time both. Wanted: 3.5 to 4.9 s. Outside: change `Charge Seconds` on BOTH pads to time / 0.6 (scene override).
7. Both charged: arcs over the gap, the piece rises, the chip lights up. Wait 10 s: the pads stay lit.
8. Cross. The portal is right after the bridge and opens the Fire level list. Leave a level: you land at `Fire_Return`, outside the trigger.
9. Stop and Play again: bridge there, pads lit, no sound and no arc at the start.

**Earth (dash)**
10. Without the keystone: jumps, wall kicks, dash over and around both ends for 2 minutes. Nobody gets past. Dashing any other rock does nothing.
11. Dash the keystone: the whole pile falls in under 1 s, `Lock_Earth` opens.

**Air (ground pound)**
12. Dash on a pin: nothing. Slam each pin: green burst, its trace lights up. After the third the hatch drops and the hole is free.
13. From the lobby nothing of the world under the lid is visible, from any camera angle.

**Water (double jump + glide)**
14. Without Air: stuck after step 2 (try kicks and dash on Lily 1 for 2 minutes).
15. With Air: 3 double jumps, then double jump + glide running from Lily 3 reaches the landing. Report the spare distance.
16. Double jump + dash WITHOUT glide from Lily 3: must fall short. If it reaches, report it, do not move blocks.
17. Slam the pad on the landing: the Water lock opens as before. The Core contact still works and stays on.

**Rest**
18. Title screen (start the game from Boot with a save): is the hub picture still readable behind the title? Screenshot.
19. Menu option Flashes OFF: no hard flash anywhere (pads, bridge, world opening).
20. Console: 0 errors, 0 new warnings. Known old one: "The GUID inside 'Assets/ART/Shaders/Hub.meta'..." (see the D1 report).

## 6. End
- `Elemento > Hub > Reset Hub Locks`, set `Test Opened Worlds` back to -1, save `HUB.unity`.
- Screenshots: spawn dark, pad charged, arc, landslide, pins, climb, all worlds open.
- Leave Play mode, then turn auto tick off: `unity command editor set_auto_tick --enabled false`.
