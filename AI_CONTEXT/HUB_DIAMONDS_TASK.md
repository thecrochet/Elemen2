# CURRENT_TASK: Hub diamonds, lobby + Fire (Claude Code)

Mode: claude-code-build
One short session, AFTER part R1 of `HUB_RACE_TASK.md` is committed.
Checked against `main` at commit ff271be (Dec 24 2026). If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`.

Permission: the user allows changes ONLY to the files listed below (confirmed in the chat message that starts the task). All other AGENTS.md limits stay:
no Git writes, no packages, no Project/Quality/Build Settings, never delete or rename assets, never leave Play mode on.
Scenes and data are changed through the Unity Editor (`unity-pipeline` skill), never as text. `HUB.unity` is the only scene to edit.
A menu that opens a dialog blocks the CLI: ask the user to click it.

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
- With no `LevelManager` in the scene, a diamond saves on touch (the same rule as `Atom`) and never comes back after a respawn.
- `Renumber Diamonds` must refuse to run in the hub (it sorts left to right and would mix up the saves). Say why in the message.
- `ShopSave` then counts them by itself: check it, do not edit it unless it is wrong.
- Saving: on Dec 25 the script `SaveFile` was NOT in `main`. Without it: `PlayerPrefs`, and `MainMenu.EraseSave` must clear Ids 0 to 17 of `HUB` (it stops at 9 today).
  If `SaveFile` is there when you start, use it, and `MainMenu` needs nothing.
- `LevelProgress.GameTotals`, only if it exists: it counts the levels only, add the hub diamonds, found and placed (6 today).
- Put the diamonds in the scene folders `Lobby` and `World_Fire`, never inside `Fire_Interior` or `HUB_LAYOUT`.
- `CabinetMenu`: the diamond total of the hub page counts the hub ones too (found and maximum). The maximum counts only the diamonds PLACED today (6), not 18.
  Put that number in the Inspector.
- Levels: no change at all (counter, end card, SECTORS, validator).

Files you may touch: `Diamond.cs`, `LevelProgress.cs`, `MainMenu.cs` (only `EraseSave`), `CabinetMenu.cs` and its prefab value, `Assets/Data/Hub/HubLayout.asset`, `HUB.unity`.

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
- Tower step: `Fire_Tower_Step`, 3 x 1 x 3, centre (-163, 16.5, 134), Fire colour. Tower 2 is 12 high, the step 17, tower 3 is 22: two rises of 5 (a double jump gives 6.3).
  Add it to `HubLayout.asset` and build with the normal menu. If that build would change anything else in the scene, stop and ask.
- Use `Diamond.prefab` with its normal look and ghost.
- During a hub race, hub diamonds stay off (already done by `HubRace`).

## Done when
1. Each of the 6: visible from the ground nearby, impossible without its power, possible with it. Try hard to cheat with wall jumps, above all Id 0 and Id 5.
   If one can be reached without its power, report it with a suggestion, do not move it alone.
2. Taken once: the shop balance goes up by 1, it is a ghost after Stop / Play, a fall in the void does not bring it back, a new game clears it.
3. W1_L03: 3 diamonds, end card and SECTORS exactly as before.
4. Console: 0 new errors or warnings.
