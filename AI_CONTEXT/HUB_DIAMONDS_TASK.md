# HUB_DIAMONDS_TASK: hub diamonds, lobby + Fire (Claude Code)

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