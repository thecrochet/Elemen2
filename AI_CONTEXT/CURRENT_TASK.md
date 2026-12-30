# CURRENT_TASK: World names and secret portal window (Claude Code)

Mode: claude-code-build
Two steps, N1 and N2, ONE PER SESSION. The user confirms the step in the chat. Do only that step, report, stop.
Start ONLY when step R3 of `FAST_TRAVEL_TASK.md` is finished and merged into `main`: it edits the same `HubRace.cs`, `TrialCatalog.asset` and `HUB.unity`.
Written by reading `main` at e3d9fbf (Dec 29), without the `fast-travel` branch, never tested in Unity. If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`.
`[USER]` = decided, do not change a letter. `[DEFAULT]` = proposed: ask the user about each one of the step before you start.

Permission: the user allows changes ONLY to the files listed in the step. All other AGENTS.md limits stay: no Git writes, no packages, no Project / Build Settings, no build profiles, never delete or rename assets, never leave Play mode on.
Prefabs, data and scenes are changed through the Unity Editor (`unity-pipeline`), never as text. If the user has unsaved work in the Editor, ask first.

---------------------------------------------------------------------------------------------------
# STEP N1: the names

## Goal
The player never reads Fire, Earth, Air, Water or Aether as the name of a world. World, place and boss become three separate texts in `WorldData`. After this, renaming one = one field in one asset.

## 1. `WorldData.cs`
- `Title` stays and is now ONLY the world name (update its comment / tooltip). `Folder` stays.
- Add `PlaceName`, `BossName`, `BossLine1`, `BossLine2`. Empty = the old text of that screen, so nothing can go blank.

## 2. Values [USER]
| Asset | Title | PlaceName | Folder | BossName |
|---|---|---|---|---|
| World_Fire | MELTDOWN | HEATSINK | `C:\HEATSINK` | OVERHEAT.EXE |
| World_Earrth (2 r) | FIREWALL | HARDDRIVE | `C:\HARDDRIVE` | DEFENDER.BIN |
| World_Air | COOLING SYSTEM | VENTSHAFT | `C:\VENTSHAFT` | FAN.DRV |
| World_Water | CACHE CLEAR | MEMORY | `C:\MEMORY` | PURGE.BAT |
| World_Core | KERNEL ERROR | CPU | `C:\CPU` | BSOD.SYS |
| World_SecretA | BAD SECTORS | (empty) | `C:\$RECYCLE.BIN` | (empty) |

| Asset | Subtitle | StatusLine | UnlockLine |
|---|---|---|---|
| World_Fire | THERMAL PROTECTION FAILURE | PROCESS STATUS: CRITICAL | SYSTEM ACTIVATED |
| World_Earrth | VIRUS DETECTED | THREAT LEVEL: SEVERE | DRIVE MOUNTED |
| World_Air | AIRFLOW BLOCKED | EXHAUST SPEED: MAXIMUM | AIR DUCTS ONLINE |
| World_Water | MEMORY OVERFLOW | FLUSH STATUS: IMMINENT | BUFFER ALLOCATED |
| World_Core | FATAL SYSTEM ERROR | AUTODESTRUCT SEQUENCE ENGAGED | CORE UNLOCKED |
| World_SecretA | DATA UNREADABLE | RECOVERY: UNLIKELY | (leave) |

| Boss | BossLine1 | BossLine2 |
|---|---|---|
| OVERHEAT.EXE | HEAT WAVE ARMED | ENGAGING ESCAPE SEQUENCE |
| DEFENDER.BIN | VIRUS IDENTIFIED | QUARANTINE IN PROGRESS |
| FAN.DRV | FOREIGN DEBRIS DETECTED | EXECUTING EXHAUST CYCLE |
| PURGE.BAT | DELETING TEMP FILES | EVACUATION IRREVERSIBLE |
| BSOD.SYS | FATAL ERROR SHUTDOWN | T-MINUS 3:00 |

`AlertLine`, colors, `LevelCount`, `ScenePrefix`, `Atoms`: do not change. No extension on the levels: the rows read `C:\HEATSINK\01`.

## 3. Screens
| Screen | Must show | Where it is today |
|---|---|---|
| Level list | big title = `Title`, rows = `Folder\01` | `LevelSelectTerminal.cs`: values only |
| World opens in the hub | `PlaceName` (big), `UnlockLine`, `Subtitle` | `HubUnlockText.Show`: reads `Title` |
| Sectors page | `C:\MELTDOWN` | `CabinetMenu.World.Title`: values only |
| Race card | `RACE // MELTDOWN` | `HubRace.OpenCard` prints `_data.Id`: use the world. The Id is the save key, never change it |
| Archive, lost note | `LOCATION: HEATSINK`, hub notes keep `HUB` | `CabinetMenu.cs`, prints the enum `NoteLibrary.Place`: take `PlaceName` from its `Worlds` list |
| Boss alert | `AlertLine`, `BossName`, `BossLine1`, `BossLine2` | typed in the scenes, see 4 |
| Trials | see 5 | `TrialCatalog.asset`, `TrialsPanel.cs` |
| Powers page, 6th power | `TEMPORAL REFLUX` / `REWIND BEFORE DEATH`, still hidden until discovered | `ElementoMenu.prefab`, PowersPanel, the row of type Aether (and the default in `PowersPanel.cs`) |
| Demo end card, if `DemoEndCard.prefab` exists | WORLD 1 -> MELTDOWN, WORLD 2 -> FIREWALL, the 3 others stay `???` | texts `Name_1`, `Name_2` |

## 4. Boss alert (`SystemAlertCard.cs`)
- Optional `World` field + 4 text links. World set = the card writes its texts from it in `Awake`, before anything measures them. World empty = the typed texts stay.
- `W1_L16`: World_Fire, links to `SystemLine`, `TitleLine`, `SubLine`, `EscapeLine`. The two boss templates and `FIRE_BOSS`: links only in the templates, World empty, nothing in `FIRE_BOSS`.
- [DEFAULT] `TitleLine` uses `Montserrat_SemiBold_SDF`, whose atlas holds ONLY digits: the title is probably drawn in the default TMP font today. Check it, show a picture of both, and ask before changing to `Montserrat_Bold_SDF`.

## 5. Trials
- Texts can use `{1}` = the world name and `{2}` = the boss name of the trial's `World` (for a race, the world of its `Race`). `{0}` works as today. A trial with no world must not break.
- Never change an Id, a Kind or a Target. A trial already won stays won.

| Id | Name | Text |
|---|---|---|
| firewall_down | COOLED DOWN | `Beat {2}` (set its World to World_Fire: it is empty today) |
| cold_blooded | (same) | `Beat {2} without dying` |
| full_speed | (same) | `Get all {0} chips of {1}` |
| exhausted | (same) | `Win the {1} race` |

The name FIREWALL DOWN is kept for a later trial, beating DEFENDER.BIN. Do not add it now.

## 6. ELEMENTO -> EKA-87
`ElementoMenu.prefab`: boot page `ELEMENTO` -> `EKA-87`, header `C:\ELEMENTO>` -> `C:\EKA-87>`. `TitleScreen 1.prefab`: header, same.
Product and company names are done by the user by hand: do not touch them.

## 7. Sizes: the new names are longer
- Level list title: box 1300 wide, 88 pt, spacing 40, no auto size. `COOLING SYSTEM` does not fit.
- Unlock card title: box 560 wide, 96 pt, no auto size. `HARDDRIVE` and `VENTSHAFT` do not fit.
- Fix with auto size on those texts (max = the size of today, so short names do not change). Never two lines.
- `$` and `\` are not in ShareTechMono: check `C:\$RECYCLE.BIN\01` on screen.

## Do not rename (saves or links break, the player never sees them)
`HubLock.Id`, `HubRaceData.Id`, trial Ids, `PowerUpType`, `NoteLibrary.Place`, scene names, scripts, shaders, prefabs, folders. `PropPaletteSwitcher` and `PlayerLab` are debug: leave them.

## Files you may touch
`WorldData.cs`, `HubUnlockText.cs`, `HubRace.cs` (that one line), `CabinetMenu.cs`, `PowersPanel.cs` (default text), `SystemAlertCard.cs`, `TrialsPanel.cs`, `TrialCatalog.cs` (tooltips), the 6 assets of `Assets/Data/Worlds/`, `TrialCatalog.asset`, `ElementoMenu.prefab`, `TitleScreen 1.prefab`, `TerminalCanvas.prefab`, `HubUnlockShots.prefab`, `DemoEndCard.prefab`, `W1_L16.unity`, `LEVEL_TEMPLATE_BOSS.unity`, `LEVEL_TEMPLATE_BOSS_X.unity`. `HUB.unity` only if one of these texts is overridden there: list what you change.

## Done when
1. Pictures: level list of the 6 worlds, unlock card of the 5 worlds (`HubUnlockDirector` > Play Test Shot where a shot exists, else the text alone), race card, archive, trials, Sectors, W1_L16 alert. Nothing cut, nothing on two lines.
2. Search again in `Assets/Data`, `Assets/Prefabs/UI`, `Assets/Prefabs/Hub`, HUB, World 1 levels and runtime scripts for FIRE, EARTH, AIR, WATER, AETHER, ELEMENTO in texts the player can read: report what is left.
3. An existing save keeps its best times, race time, open worlds and won trials.
4. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
# STEP N2: the window of a secret portal

## Today
`StarGate` + `HubPortal` on `SecretPortal.prefab`. Locked: a solid blocker (3.4 x 3.4 x 1.2) hides the trigger (3 x 3 x 1.2) and `HubPortal` is off, so the ball only bumps into it. Open: it opens the level list.

## Wanted
| | Not enough chips | Enough chips |
|---|---|---|
| Alert | the world's `AlertLine` | the world's `AlertLine` |
| Title | `ACCESS DENIED` | `BAD SECTORS` (the world's `Title`) |
| Text | `INSUFFICIENT CHIPS`, then `32 / 60` with the chip icon [USER: the exact count] | `WARNING: CORE REBOOT`, small and dim violet |
| Buttons | `ROLLBACK` (closes) | `DESCEND` (enters the black void), `ABORT` (closes) |

All words in the Inspector [USER].
- Look: the race card (`HubRaceCard`, `HubRaceHud.prefab`), in dark violet. Reuse its parts, do not move or change the race card itself.
- Buttons and rules as the level list: Enter / Space / A, Esc / B closes, up / down to choose, the game frozen, menus off, a button held at the opening does not count, the closing press is not also a jump.
- The ball stops and stays outside. To open the window again it rolls away and comes back.
- [DEFAULT] The portal stays solid in both states, and the trigger reaches about 1 u in front of it. Keep the 3D label `32 / 60 CHIPS` over the portal.
- DESCEND: the secret levels do not exist yet. [DEFAULT] It shows `DECOMPILING...` about 1 s with the dissolve of `HubVoidFade`, then loads the first level of the world. If that scene is not in the build: no loading, the window says `DATA UNREADABLE` and only ROLLBACK stays. The 3 life run and the tombstones are NOT part of this task.
- `RequiredStars` stays 60 in HUB.unity [USER]: World 1 gives 48 at most, so it is closed in the web demo.
- `HubPortal.cs` may hold a line of the web demo (`DemoEndCard.TakesPortal`): keep it, and the world portals must not change.
- `GameSettings.Flashes` off: no flicker. 0 garbage per frame while the window waits.

## Files you may touch
New: `Assets/Scripts/Hub/HubSecretCard.cs`, `Assets/Scripts/Hub/Editor/HubSecretCardBuilder.cs`, `Assets/Prefabs/Hub/UI/HubSecretCard.prefab`. The builder says what it creates and asks first.
Edit: `StarGate.cs`, `HubPortal.cs`, `SecretPortal.prefab`, `HUB.unity` (the card and this portal only).

## Done when
1. New save: window with `0 / 60`, only ROLLBACK, the ball stays out. 10 times in a row with Jump and Dash mashed: never inside, never stuck.
2. `ForceOpen` on: DESCEND and ABORT. DESCEND without a scene in the build does not break anything. `ForceOpen` back off.
3. Keyboard and gamepad. Start or Esc never opens the pause menu behind the window. Focus lost with the window open: nothing breaks.
4. World portals, race and travel rings: as before.
5. Pictures of both windows. Console: 0 new errors or warnings.