# CURRENT_TASK: Hub race 1, COMBUSTION EXHAUST (Fire quadrant only) (Claude Code)

Mode: claude-code-build
Two parts, ONE part per session: **R1** = the race is playable, plain look. **R2** = the look, the card, the sounds. Stop and report after each; the user commits.
Track checked again against `main` at commit 663b87c (Dec 25 2026, after the hub tidy). If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, and the section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`. Picture of the track: `AI_CONTEXT/hub_refs/fire_race_map.png`.

Permission: the user allows changes ONLY to the files listed below (confirmed in the chat message that starts the task). All other AGENTS.md limits stay:
no Git writes, no packages, no Project/Quality/Build Settings, never delete or rename assets, never leave Play mode on.
Scenes, prefabs, materials and data are changed through the Unity Editor (`unity-pipeline` skill), never as text. `HUB.unity` is the only scene to edit.
A menu that opens a dialog blocks the CLI: ask the user to click it. Builder menus list what they create or change and ask first.
NEVER run the GPU profiler and NEVER draw the play camera into a render texture (it crashed Unity on Dec 24). Screenshots = Game view, 1920x1080.

## Goal
A vortex on the ground in the middle of the Fire quadrant. Accept, and the ball drops from the sky into a darker version of the same quadrant, closed in by
see-through walls. Follow the lit trail, take 30 mini atoms before the time runs out, touch the real atom. It makes the player discover the quadrant.

## Decisions (user, 2026-12-24)
- Fire first. Earth, Air and Water come later with the same system: everything that changes per world is DATA, not code.
- Powers in the race = only what is needed to enter that world. Fire = wall jump only. No dash, ground pound, double jump, glide or flip, even if owned.
- One lit trail, a loop that ends back at the centre. All 30 are needed. Then the real atom materialises at the centre; touching it stops the clock.
- Death or lava: back at the last mini atom taken, the clock keeps running.
- Limit 60 s (a perfect run should be about 34 s). The clock starts on the first input after landing.
- Replayable for a best time. The atom is a ghost once owned, no second reward.
- Card in the level list style: race name, time limit, atom found or not, best time. Buttons `SEAL` (Enter / A) and `CANCEL` (Esc / B).
- See-through walls in the world colour close the quadrant and block shortcuts, plus arrows on the floor. Other portals, collectibles and secrets are off.
- At most 8 moving lights, the closest atoms. The feature must stay light: a Web build at 30 fps is the target.
- The 4 race atoms are the ONLY atoms of the hub. The 2 atoms now in the scene go away. This race gives note 12; note 11 will be the reward of the Earth race.
- The mini atoms can be taken in ANY order. The trail is a guide, never a rule: shortcuts are welcome.
- Start during a race opens RESUME / RETRY / LEAVE (not the normal menu).

Default the user can veto after seeing it: retry skips the sky drop.

## How it is today (read in the code)
- `RespawnManager.SetCheckpoint` only takes a `Checkpoint`, and refuses the one already active: there is no way to move the return point to an atom.
- Its `RestartAction` goes to `HubVoidFade.TakeRestart()`, a slow dissolve. `KillPlayer()` is the fast death (0.25 s).
- `CP_Entrance_Fire` (-74, 2, 74) is INSIDE the race walls and would steal the return point.
- `GravityShaft` calls `SetLoadout` only when something changes (`_applied`), and its masks are private: after a race nothing gives the hub loadout back.
- Wall jump is not in the loadout: `SetLoadout(PowerMask.None, false, false)` keeps it if the save owns the electricity.
- `HubLightDirector` owns 8 lights in fixed places (music 3, conductor 2, arc 2, burst 1) and sets the shader globals every frame.
- `HubSocketGlow` sends `_ZoneLight` to each renderer of a world, and stops updating once the world is lit.
- `LevelSelectTerminal.Open / Close` shows the right way to freeze the game, switch `CabinetMenu` off, and give time back at the end of the frame so the same press is not a jump.
- The hub has no level HUD and no `LevelManager`. An `Atom` there saves on touch.
- `NoteLibrary` note 12 is already "Day 110 - Combustion - More tests needed": it is this race's reward.
- Saving: look for a script `SaveFile` in `Assets/Scripts`. On Dec 25 it was NOT in `main`: progress uses `PlayerPrefs`, and `MainMenu.EraseSave` clears it key by key.
  If `SaveFile` is there when you start, use it instead (same functions), and `MainMenu` needs nothing.

## Files you may touch
- New: `Assets/Scripts/Hub/HubRace.cs`, `HubRaceData.cs`, `HubRacePortal.cs`, `HubRaceHud.cs`, `HubRaceCard.cs` (R2), `Assets/Scripts/Hub/Editor/HubRaceBuilder.cs`,
  `Assets/Data/Hub/Race_Fire.asset`, prefabs in `Assets/Prefabs/Hub/Race/`, materials `M_HubRace_*`, one shader `Assets/ART/Shaders/Hub/HubRaceWall.shader` (R2).
- Edit, small additions only: `RespawnManager.cs`, `GravityShaft.cs`, `HubLightDirector.cs`, `HubSocketGlow.cs`, `Atom.cs`,
  `MainMenu.cs` (only `EraseSave`, only without `SaveFile`),
  `SfxType` (append at the END), `Assets/Data/NoteLibrary.asset` (note 11: Hidden In = Earth, nothing else), `HUB.unity`.
- Do NOT edit `CC_ELEMENTO`, `HubLayout.asset`, `HubLayoutBuilder`, `LevelSelectTerminal` or any existing shader or material.
- Levels must behave exactly as before.

---------------------------------------------------------------------------------------------------
# R1: playable

## 1. Data: `HubRaceData` (one asset per race)
Id (`FIRE`), RaceName (`COMBUSTION EXHAUST`), World (`World_Fire`, gives the colour), Lock Id, TimeLimit 60, AllowedPowers (None), NoteNumber 12, start point,
drop height, bounds, list of atoms { Position, ReturnPoint }, list of race blocks { name, centre, size }, list of walls { centre, size },
list of extras { prefab, position, rotation, size }: any existing level prefab that exists only during the race. Empty for Fire. Earth will use it for dash walls,
crumbling blocks and a hazard floor. A death, RETRY and a new race put every resettable extra back as new
(the ball may come back ON a block that had crumbled: it must be there).
Everything has a tooltip. Atom positions can be moved with handles in the Scene view (custom editor), and the trail line is drawn with gizmos.

## 2. Builder: `Elemento/Hub/Build Races`
Builds `HUB_RACES/Race_Fire`: `HUB_RACES` is at the scene root (never in a folder) and active, `Race_Fire` is inactive. Outside `HUB_LAYOUT`.
Lists what it creates or replaces and asks first. Never touches anything else.

## 3. The track
Y = floor height. Draw a mini atom 1 u above that. Bounds: the Fire chip, x -170 to -70, z 70 to 170. Start and finish: (-120, 4.5, 130) on `Fire_Terrace_C`.

| # | X, Y, Z | On | # | X, Y, Z | On |
|---|---|---|---|---|---|
| 1 | -113, 4.5, 137 | Terrace C | 16 | -147, 1.5, 95 | pit rim W |
| 2 | -105, 0, 145 | floor | 17 | -153, 3.1, 88 | SecretA_Step_1 |
| 3 | -92, 2, 148 | Race_Stack_1 | 18 | -157, 6.3, 96 | SecretA_Step_3 |
| 4 | -84, 4, 156 | Race_Stack_2 | 19 | -157, 9.5, 107 | SecretA_Launch |
| 5 | -94, 3, 163 | Race_Stack_3 | 20 | -147, 1.5, 107.5 | big drop, pit rim N |
| 6 | -105, 0, 162 | floor | 21 | -135.5, 1.5, 95 | PitStep_2 |
| 7 | -120, 1, 161 | Race_RiverN_Stone | 22 | -129.5, 1.5, 95 | PitStep_1 |
| 8 | -134, 0, 160 | floor | 23 | -120, 1.5, 93 | pit rim E |
| 9 | -152, 3, 150 | Down_2 | 24 | -102, 2, 80 | Race_Vent_1 |
| 10 | -145, 6, 143 | Ledge D | 25 | -94, 3, 78 | Race_Vent_2 |
| 11 | -156, 7.5, 134 | Tower 1 | 26 | -87, 2, 84 | Race_Vent_3 |
| 12 | -156, 12, 129 | IN THE AIR, wall jump climb | 27 | -80, 0, 93 | floor |
| 13 | -159.5, 12, 130 | Tower 2 | 28 | -82, 0, 106 | floor |
| 14 | -160, 1, 118 | Race_RiverW_Stone | 29 | -94, 1.5, 114 | Terrace A |
| 15 | -160, 0, 109.5 | floor | 30 | -112, 4.5, 125 | Terrace C |

ReturnPoint = the same place on the floor, except #12: return to (-156, 7.5, 134).

Race blocks (exist only during a race, `NeonBlock` whole sizes, solid):

| Name | Centre | Size |
|---|---|---|
| Race_Stack_1 | -92, 1, 148 | 5, 2, 5 |
| Race_Stack_2 | -84, 2, 156 | 5, 4, 5 |
| Race_Stack_3 | -94, 1.5, 163 | 5, 3, 5 |
| Race_RiverN_Stone | -120, 0.5, 161 | 3, 1, 3 |
| Race_RiverW_Stone | -160, 0.5, 118 | 4, 1, 4 |
| Race_ClimbWall | -153.5, 11.5, 129 | 1, 8, 6 (leaves a 4 u gap to `Fire_Tower_2`: wall jump from 7.5 up to 12) |
| Race_Vent_1 | -102, 1, 80 | 4, 2, 4 |
| Race_Vent_2 | -94, 1.5, 78 | 4, 3, 4 |
| Race_Vent_3 | -87, 1, 84 | 4, 2, 4 |

Every jump was calculated against the player's reach: the hardest gap uses 64 % of a running jump, no rise is over 2 u except the climb.
The path is about 400 u: 25 s at full speed in a straight line, before the climb and the turns. **Measure the real time in Play** and report it. If a clean run is
far from 34 s, propose moved atoms, do not change them alone.

Walls: 4 around the bounds from y 0 to 40, and one shortcut wall between Terrace C and Ledge D: x -130, z 130 to 140, y 4 to 10.
They stop the ball but must NOT pull the camera in: use a layer the camera deoccluder ignores, without changing the layer matrix. If no layer fits, stop and ask.
Add an invisible solid ceiling over the bounds at y 40: in a corner the ball can wall jump from one wall to the other and climb forever.
Try to climb out in all 4 corners. Reaching the top of a tower that way is fine, leaving the quadrant is not.

## 4. The run: `HubRace`
States: Off, Drop, Ready (waiting for the first input), Running, AtomReady, Won, Lost.
1. **Enter:** short dip to dark (reuse `HubVoidFade`'s dip values), race root on, hub things off, loadout set, ball about 28 u above the start (under the ceiling), camera behind it facing atom 1.
2. **Ready:** the clock shows 60.00 and waits for a stick push past the dead zone, or a jump, after landing. A button held since the card does not count.
3. **Running:** counts down with scaled time (a pause stops it). Each atom sets the return point and faces the ball toward the next missing one.
4. **30 taken:** the real atom appears at the centre. The clock still runs until it is touched.
5. **Won:** controls off, save, result card: time, best, `RETRY` / `LEAVE`. **Lost** (0.00): same card, `TIME OUT`.
6. **Retry** (card or Restart button): all 30 back, clock at 60, ball at the start, in under 0.5 s, no drop.
7. **Leave:** everything back exactly as before. The ball stands beside the vortex, outside its trigger.

- Lava keeps its fast 0.25 s death. `HubVoidFade` is not used during a race.
- Hub things off: Fire's other portals and `SecretPortal`, diamonds, all hub `Checkpoint`s. Remember each one's state and restore THAT (a locked thing stays locked).
- Leaving, a scene change, Stop Play or an error must always restore: loadout, controls, time scale, lights, checkpoints, menu. One `Cleanup()`, safe to call twice.
- Small additions: `RespawnManager.SetReturnPoint(position, rotation)` + a way to take over Restart; `GravityShaft.Reapply()`; `Atom` re-arm + ghost + an event when taken.

## 5. Save
Best time `BestTime_RACE_FIRE` (float, seconds used). Note 12 through `NoteLibrary.Recover`. A new game erases both.

## 6. Normal hub
- `HubRacePortal` on Terrace C at the start point, visible once `Lock_Fire` is revealed. Trigger about 3 wide; it opens the card once, then only after rolling out.
  In R1 a simple flat visual and a simple frozen card are enough. The object goes in the scene folder `World_Fire` (not in `Fire_Interior`, which gets dimmed).
  It cannot open while a world unlock shot is playing.
- Remove the two scene atoms: `World_Fire/Atom` (-160, 2, 80) and `Lobby/Atom (1)` (0.5, 2, -67). In `NoteLibrary`, note 11 (`Boot_Section_2`): Hidden In = Earth.

## 7. HUD: `HubRaceHud`
Time left (big, top centre, 1/100 s) and `ATOMS 12 / 30`. World colour; the time turns red under 10 s. No per-frame string: char buffer, like `LevelEndCard`.

## R1 done when
1. A clean run and a slow run, both finished. Report both times.
2. Lava at atoms 7, 14 and 21: back on solid floor at the last atom, clock running, under 0.5 s.
3. Dash, ground pound, double jump, glide and flip do nothing in the race with a save that owns them, and all work again after LEAVE. A gravity shaft still works after.
4. Lose on time, retry 5 times in a row, leave, enter again. No leftover object, light or sound.
5. The same after Stop Play in the middle of a race, and after a death on the last frame of the clock.
6. Normal hub: compare screenshots before and after. Nothing changed except the vortex and the 2 atoms.
7. A level (W1_L03): death, checkpoint and restart unchanged. Console 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
# R2: the look (after the user has played R1 and approved the track)

- **Fire jets first** (user decision 2026-12-24: the exhaust fires). 4 `FireJet` extras, floor level, Height 3, On 1.2, Off 1.6 (warning included), prefab look:

| Atom | Jet at | Time Offset | New ReturnPoint of that atom |
|---|---|---|---|
| 4 | -84, 4, 156 | 0 | -85.8, 4, 154.2 |
| 10 | -145, 6, 143 | 0.7 | -142, 6, 143 |
| 20 | -147, 1.5, 107.5 | 1.4 | -143.5, 1.5, 107.5 |
| 25 | -94, 3, 78 | 2.1 | -95.4, 3, 79.4 |

  The atom floats inside the flame: wait for it to stop, then take it. The ball must never come back inside a flame. The jets restart the same way at each race.

- **Vortex portal:** lies flat on the ground, about 5 u wide. Duplicate the vortex material with Fire colours. Slow at rest, faster when the ball is near.
- **Card:** same family as the level list (fonts, corner brackets, glow drawn in the UI). `COMBUSTION EXHAUST` big, then `TIME LIMIT`, `ATOM`, `BEST TIME`,
  then `SEAL` / `CANCEL`. After the race the same card shows the result with `RETRY` / `LEAVE`.
- **Dark hub:** a race dim on `HubLightDirector` and Fire's `HubSocketGlow` (one multiplier each, about 0.25, Inspector). Lava stays clearly readable.
- **Lights:** during a race the 8 lights belong to the race: the closest missing atoms, refreshed about 5 times a second with a soft hand-over. No Unity lights.
- **Mini atoms:** one shared mesh and material for the 30, animated in the shader, one script for all (no `Update` per atom). Next 3 on the trail brighter, the rest faint.
  White, like the real atom (user rule).
- **Real atom:** the 30 fly to the centre and form it, about 0.8 s. Never blocks the player.
- **Walls:** see-through grid in the world colour, brighter near the ball, faint far away. Flat arrows on the floor where the trail turns.
- **Sound:** new `SfxType` entries at the end: `RaceEnter`, `MiniAtom` (pitch rises a little each time), `RaceTick` (last 10 s), `RaceWin`, `RaceLose`. Clips may stay empty: list them for the user.
- `GameSettings.Flashes` OFF: no flicker, no hard flash.

## R2 done when
Screenshots: vortex, card (new and with a best time), start, climb, both rivers, all 30 taken, result won and lost. Frame time in the race no worse than the normal hub from
the same place (+1 ms at most). 0 bytes of garbage per frame. No new texture over 256 px and no new package. Console clean.
