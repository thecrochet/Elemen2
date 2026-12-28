# HUB_DIAMONDS_TASK: hub diamonds, lobby + Fire (Claude Code)

# ROUND 2 (user, Dec 27 2026, after playing). Do ONLY this part.
Round 1 (everything below the line `ROUND 1`) is built. Where the two disagree, round 2 wins. The permissions and safety rules of round 1 still apply: read them first.
Files: `HUB.unity`, plus one new glass material in `Assets/ART/Materials/Hub/` if you need it. No script change expected: if one is needed, stop and say why.
`Ids`, `HubPlaced` = 6 and the save keys do not change. Never delete an old block: switch it off. Never run `Build Layout`.
Every new block goes in `World_Fire` (or `Lobby`), sized with `NeonBlock > Size`, and in `Roots` of the Fire `HubSocketGlow` if it is in Fire (dark until Fire opens).

## A. The 6 diamonds now
| Id | Centre | How the player gets it |
|---|---|---|
| 0 | (0, 14, 0), floating above the CPU cube | Double jump only |
| 1 | (15, 2.5, -26), on `Arm_S_Pylon_E`, in its pound block (same centre) | Ground pound. NOTHING may stay on `Conductor_B` / `Arm_S_Pylon_W` |
| 2 | unchanged, in `Shaft_Main` | Gravity flip |
| 3 | (-164, 1, 80), inside the little house (Fire stash) | Ground pound, through the roof: see B |
| 4 | (-132.5, 8, 95), over the lava between `Fire_PitStep_1` and `Fire_PitStep_2` | Double jump only. No block around it |
| 5 | (-163, 25, 127), above `Fire_Tower_3` | Wall jump + dash is now ALLOWED, even if hard. Raised only so that it can be seen from the ground |

## B. The little house (x -167 to -161, z 77 to 83)
- One diamond, inside. Nothing on top of the roof any more: the diamond and green block that were there leave (diamond 4 moves to the lava).
- `FireStash_Door` off. In its place a see-through GLASS wall, thin Fire-coloured edges, same opening. It never breaks, not even with the dash. The diamond must be clearly seen through it from the ground in front.
- `FireStash_Roof` off. New roof = 4 blocks around a hole, all at y = 3.5: (-166.5, 80) size 1 x 1 x 6; (-161.5, 80) size 1 x 1 x 6; (-164, 82.5) size 4 x 1 x 1; (-164, 77.5) size 4 x 1 x 1.
- In the hole: a pound block 4 x 1 x 4, centre (-164, 3.5, 80), the same see-through green as the other one. Only the ground pound breaks it.
- The diamond cannot be touched through the glass, the walls or the closed roof. Once inside, the ball can climb out with wall jumps (the walls are 4 apart): test it.
- During the race this roof block STAYS (it is part of the house: hiding it would leave a hole). Only its diamond is hidden. Check how round 1 picks the blocks it hides.

## C. The secret portal tower (Fire, `World_Fire/SecretPortal`)
- `StarGate > Required Stars` = 60 on this scene object only, not on the prefab. World 1 gives 48 chips at most, so Earth levels are needed. The label must read `x / 60 CHIPS`.
- Its own steps stay as they are: a curious player may climb and look at the closed portal.
- It must not be reachable FROM the diamond tower with run + jump + dash + wall jump. Calculated: about 17.6 of flight for a gap of 21.5. Test 10 tries from the top of `Fire_Tower_3`.
  Landing on `SecretA_Launch` is fine (it is on the normal way up). If the portal's platform itself is reached, report it, change nothing.

## D. Flickering lines (two faces in exactly the same place)
Seen by the user on `Fire_Terrace_A` / `Fire_Terrace_B`. Fix = move the smaller block 0.03 outwards, like the user already did on z for the towers. Positions of the scene objects:
- `Fire_Terrace_B`: x -105.03, z 120.03
- `Fire_Tower_2`: x -161.53. `Fire_Tower_3`: x -163.06 (z of both unchanged)
Same problem by the numbers, look at each one while the camera moves, and fix it the same way only if it flickers. Never open a gap in a floor, never raise a floor:
`Lobby_Middle` with `Arm_W_Dais` and `Arm_E_Dais`; `Lobby_North` with `Arm_N_Dais`; `Arm_N_Dais` with `Cable_A_Dais`; `Socket_Ring` with `Socket_Plus_Z`; `Chip_Earth` with `Earth_Cliff_N`, `Earth_Crag`, `Earth_Rampart_S`,
`Earth_Rampart_W`, `Earth_CourtStair_1`; `Earth_Crag` with `Earth_Cliff_N`; `Air_Vent_Core` with `Air_Lid_Lift_E`; `Chip_Water` with `Water_River_2`.
The new roof blocks and the glass must not create new ones.

## Done when
1. Each diamond is seen from the ground nearby and taken as in table A. 0 and 4: try every trick without the double jump (wall jump + dash included). 1 and 3: impossible without the pound.
2. New save file: the first Fire puzzle works with the ball standing on `Conductor_B`, and the bridge opens. The jump from the lobby to `Step_Water_1` is as before.
3. Fire race: start, fall in the lava, RETRY, LEAVE. No diamond during the race (the one over the lava above all), the house roof is closed, all is back after.
4. No flicker on the terrace and the towers, camera moving, near and far.
5. Saves put back and identical, 0 new errors or warnings, `git status` clean except the files above (`SkinShop.prefab` rewritten by Unity: say so, the user discards it).
Screenshots from the ball's normal camera: the house, the lava diamond, the east pylon, the tower, the cube.

---
# ROUND 1 (built)

Mode: claude-code-build
One session, on a new branch made from `main`. `CURRENT_TASK.md` holds the shop task: do not read it, do not change it.
Checked on Dec 27 2026 against `main` at commit ae0148b, by reading files only, never in Play mode. If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`.

Permission: the user allows changes ONLY to the files listed below (confirmed in the chat message that starts the task). All other AGENTS.md limits stay:
no Git writes, no packages, no Project/Quality/Build Settings, never delete or rename assets, never leave Play mode on.
Before starting: `git status` must be clean except `AI_CONTEXT`, and no other agent works in `HUB.unity`. If not, stop and ask.
Scenes and data are changed through the Unity Editor (`unity-pipeline` skill), never as text. `HUB.unity` is the only scene to edit.
A menu that opens a dialog blocks the CLI: ask the user to click it. Never run the GPU profiler, never draw the play camera into a render texture (it crashed Unity).
Save only the assets you changed, one by one, never "save all assets". Every test loop waits a frame and stops after 90 s.
The tests need powers. Progress is in `SaveFile`, no longer in `PlayerPrefs`: first copy the folder `SaveFile.Folder` (`Saves_Editor`) outside the project, put it back at the end, prove it is identical.

## Decisions (user, 2026-12-24)
- 18 diamonds in the hub: 3 lobby, 3 per quadrant, 3 Aether. This task places 6: lobby and Fire.
- You see them early, but you need a power earned later to reach them.
- The Fire tower diamond must be reachable ONLY with the double jump. A step may be added, but the step must not make it reachable without it.

## Ids (never change them after this: they are the save)
0-2 lobby, 3-5 Fire, 6-8 Earth, 9-11 Air, 12-14 Water, 15-17 Aether.

## 1. Code (small)
Today a hub diamond is lost: `Diamond` saves only when a `LevelManager` finishes, and only Ids 0 to 2 count.
- `Diamond.cs`: one function gives the number of diamonds of a scene: 18 for `HUB`, `PerLevel` (3) for all the others. Use it in `CountCollected`, `AllCollected`,
  the save guard and the Inspector messages. Keep `PerLevel` = 3 and the save keys unchanged.
- With no `LevelManager` in the scene, a diamond saves on touch (the same rule as `Atom`), through `SaveFile`. It must never come back after a respawn, even with no checkpoint after it:
  today `ResetObject` goes back to `_committedHeld`.
- `Renumber Diamonds` must refuse to run in the hub (it sorts left to right and would mix up the saves). Say why in the message.
- `Diamond.cs` also gets one constant, `HubPlaced` = 6: the hub diamonds that exist today. The totals below use it as the maximum, not 18. It grows when a world gets its diamonds.
- Three places add up the diamonds of the whole game. Add the hub ones (found and `HubPlaced`) in each: `LevelProgress.GameTotals` (file screen, total %),
  `MainMenu.FillMainPage`, `CabinetMenu.FillTotals`. Not in the totals of one world (`ReadWorld`, SECTORS, hub level list).
- `ShopSave` counts them by itself, because `HUB` is in the Build Settings: check it, do not edit it.
- Put the diamonds in the scene folders `Lobby` and `World_Fire`, never inside `Fire_Interior` or `HUB_LAYOUT`.
- Levels: no change at all (counter, end card, SECTORS, validator).

- `HubRace.cs`: `HideHubThings` switches off renderers and colliders once, at the start. But each return of the ball calls `ResetObject` on every object, and `Diamond` and
  `DestructibleObject` then switch theirs ON again, in the middle of the race. So for the hub diamonds and their 2 pound blocks: switch the whole object off for the race,
  and back on when it ends (only what was on). Do it for the end of the race, LEAVE, and a scene change.

Files you may touch: `Diamond.cs`, `LevelProgress.cs`, `MainMenu.cs` (only `FillMainPage`), `CabinetMenu.cs` (only `FillTotals`), `HubRace.cs` (only the hiding), `HUB.unity`.

## 2. Where they go (centre of the diamond)

| Id | Position | Power | What is built |
|---|---|---|---|
| 0 | 0, 9, 0: on top of the CPU cube | Double jump | nothing |
| 1 | -15, 5.5, -26: on `Arm_S_Pylon_W` | Ground pound | a pound block around it, 3 x 2 x 3, centre (-15, 5.5, -26) |
| 2 | 12.5, 30, 10: halfway up `Shaft_Main`, off its middle so you must steer | Gravity flip | nothing |
| 3 | -164, 1, 80: inside the Fire stash, behind `FireStash_Door` | Dash | nothing |
| 4 | -164, 5, 80: on the roof of the stash | Ground pound | a pound block around it, 3 x 2 x 3, centre (-164, 5, 80) |
| 5 | -163, 23, 127: on top of `Fire_Tower_3`, the tallest tower | Double jump | one step, see below |

- Pound blocks: the same prefab as the Air pins (`DashWall_PoundOnly`, whole sizes). The diamond inside must be SEEN from outside, and cannot be touched until the block breaks.
- They break only with the ground pound, never with a dash.
- Tower step: `Fire_Tower_Step`, 3 x 1 x 3, centre (-163, 16.5, 134). Tower 2 is 12 high, the step 17, tower 3 is 22: two rises of 5 (a double jump gives 6.3).
  Copy of `HUB_LAYOUT/Fire/Fire_Tower_3`, resized with `NeonBlock > Size`, placed in `World_Fire`, NOT in `HUB_LAYOUT` and not in `HubLayout.asset`.
  NEVER run `Build Layout`: it would undo the hand-made changes of the hub. Add the step to `Roots` of the Fire `HubSocketGlow`, so it is dark and lit together with the towers.
- Use `Diamond.prefab` with its normal look and ghost.
- During a hub race the hub diamonds and their pound blocks must be off, and come back as they were after LEAVE (a broken block, a taken diamond). Check it: the race code was
  written before they existed. The tower step stays.
  Mini atoms 12 and 13 of the race are close to tower 2 (12 high): the step must not be in the way.

## Done when
1. Each of the 6: visible from the ground nearby, impossible without its power, possible with it. Try hard to cheat with wall jumps, above all Id 0 and Id 5.
   Reaching the STEP without the double jump (wall jump off tower 3) is likely and accepted. Reaching the diamond on tower 3 that way is not.
   If one can be reached without its power, report it with a suggestion, do not move it alone.
2. Taken once: the shop balance goes up by 1, it is a ghost after Stop / Play, a fall in the void does not bring it back, another save file does not have it, erasing the file clears it.
3. W1_L03: 3 diamonds, end card and SECTORS exactly as before. File screen, title and pause menu show the same new total.
4. Fire race: no diamond and no pound block at the start, after a fall in the lava, and after RETRY. After LEAVE they are as before, a taken one still a ghost. The race itself plays as before, also around `Fire_Tower_Step`.
5. Console: 0 new errors or warnings. `git status`: only the files allowed here.