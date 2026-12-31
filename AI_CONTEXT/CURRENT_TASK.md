# CURRENT_TASK: The window of a secret portal, step N2 (Claude Code)

Mode: claude-code-build
**N1 (the world, place and boss names) is DONE and on `main`: do not run it again.** This file is only N2, the last step. One session. The user confirms it in the chat. Report, stop.
Written by reading `main` at b5b2f73 (Dec 30, 19:56), never tested in Unity. If the project disagrees with this file, trust the project and say so.

## Check first. If one is false, stop and say so
1. **Step M4 of the menu look is in this branch.** Quick test: `HubRaceHud.prefab` uses the slate fonts (`PC_ArchivoBlack_SDF`, `PC_Rajdhani_SemiBold_SDF`). If it still uses `Montserrat_*`, M4 is missing. On `main` at b5b2f73 it was missing.
2. `HubPortal.cs` contains `IsTravelling`, `MarkReached` AND `DemoEndCard.TakesPortal`.
3. `World_SecretA.asset`: Title `BAD SECTORS`, Folder `C:\$RECYCLE.BIN`.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`.
`[USER]` = decided, do not change a letter. `[DEFAULT]` = proposed: ask the user about each one before you start.

Permission: ONLY the files listed below. All other AGENTS.md limits stay: no Git writes, no packages, no Project / Build Settings, no build profiles, never delete or rename assets, never leave Play mode on. No shader variants (`multi_compile`).
Prefabs, data and scenes are changed through the Unity Editor (`unity-pipeline`), never as text. If the user has unsaved work in the Editor, ask first.
Start with a short plan (files, objects, risks) and wait for the user's yes.

**Saves.** Before any Play test: ask the open Editor for `SaveFile.Folder` and write this path in the chat. Never guess it (it is under `LocalLow\Binome\EKA-87`). Copy that folder to `Documents\EKA87_SaveBackups\<date and step>`. At the end put it back and prove file by file (hash) that it is identical.

---------------------------------------------------------------------------------------------------
## Today
- One secret portal in `HUB.unity`: `SecretPortal` at (-165, 15.6, 99), turned -135, on top of the small castle tower of the Fire world. `RequiredStars` = 60 in the scene (15 in the prefab).
- `StarGate` + `HubPortal` on the root. Locked: the solid `Blocker` (3.4 x 3.4 x 1.2) hides the trigger (3 x 3 x 1.2) and `HubPortal` is off, so the ball only bumps into it. Open: it opens the level list.
- The secret levels do not exist: no `SECRETA_L01` scene, in no build.

## Wanted
Rolling up to a secret portal opens a window.

| | Not enough chips | Enough chips |
|---|---|---|
| Alert | the world's `AlertLine` | the world's `AlertLine` |
| Title | `ACCESS DENIED` | the world's `Title` (`BAD SECTORS`) |
| Text | `INSUFFICIENT CHIPS`, then the exact count `32 / 60` [USER] with the chip icon | `WARNING: CORE REBOOT` [USER], small and dim violet |
| Buttons | `ROLLBACK` [USER] (closes) | `DESCEND` [USER] (enters the black void), `ABORT` [USER] (closes) |

All words, colors and times are fields in the Inspector.

**Look**
- Same family as the race card after M4: same fonts, frame, glow and key names (`[ENTER] ...`, `[ESC] ...`, following the device in use with `ButtonPrompt`). In dark violet. Reuse its parts, do not move or change the race card itself.
- The chip icon that already exists, no new picture.
- Nothing on two lines, nothing cut, at 16:9, 16:10 and 3:2.

**Buttons**
- As the level list: Enter / Space / A confirms, Esc / B closes, up / down to choose. The game is frozen, the menus are off. A button held at the opening does not count. The closing press is not also a jump.
- The ball stops and stays outside, on the tower: never pushed off it. To open the window again it rolls away and comes back.
- [DEFAULT] The portal stays solid in both states. The trigger is about 1 u larger than the blocker on every side, so the window opens just before the ball touches it, from any side.
- [DEFAULT] The 3D label `32 / 60 CHIPS` over the portal stays.

**DESCEND**
- [DEFAULT] `DECOMPILING...` for about 1 s, with the dissolve of `HubVoidFade`, then the first level of the world is loaded.
- [DEFAULT] If that scene is not in the build (always true today): nothing is loaded, the window says `DATA UNREADABLE` and only `ROLLBACK` stays. The ball is not dissolved in this case.
- The 3 life run, the tombstones and the isometric levels are NOT part of this task.

## Careful
- **The web demo.** Once the Earth lock is open, `DemoEndCard.TakesPortal` takes every portal whose levels are not in the build, so also this one. On a SECRET portal the new window must come first. Keep the line for the world portals.
- `RequiredStars` stays 60 [USER]: World 1 gives 48 chips at most, so it is closed in the web demo.
- The 5 world portals do not change: same list, same `MarkReached`, no window.
- The window must not open during a race (`HubRace` hides every `StarGate`), a ring trip or its map, a fall, a world opening shot, or the light reveal at the arrival.
- Other scripts ask `LevelSelectTerminal.IsOpen` to know if a window is open (`HubVoidFade`, `HubMap`, `HubRace`, `HubStarCounter`). Check that each one is right with the new window too. If one of them must change, stop and ask.
- If the window is interrupted (scene change, script disabled): time, menus and controls are given back.
- `GameSettings.Flashes` off: no flicker. 0 garbage per frame while the window waits.

## Files you may touch
New: `Assets/Scripts/Hub/HubSecretCard.cs`, `Assets/Scripts/Hub/Editor/HubSecretCardBuilder.cs`, `Assets/Prefabs/Hub/UI/HubSecretCard.prefab`. The builder says what it creates and asks first: ask the user to click its dialog.
Edit: `StarGate.cs`, `HubPortal.cs`, `SecretPortal.prefab`, `HUB.unity` (the window and this portal only).

## Done when
1. New save: window with `0 / 60`, only ROLLBACK, the ball stays out and on the tower. 10 times in a row with Jump and Dash mashed, from the front and from the back.
2. `ForceOpen` on: DESCEND, ABORT, then DESCEND with no scene in the build. `ForceOpen` back off.
3. Web demo: `DemoEndCard > Test In Editor` on and Earth open: the secret portal shows ACCESS DENIED, the Earth portal shows the end card. Put it back off.
4. Keyboard and gamepad. Start or Esc never opens the pause menu behind the window. Focus lost or pad unplugged with the window open: nothing stuck.
5. World portals, race, travel rings and map: as before.
6. Pictures of the 3 windows (denied, open, unreadable) next to the race card, in 3 screen shapes. Console: 0 new errors or warnings.

## Report
AGENTS.md format. For each "Done when" point: tested in Play mode, only read, or not tested.