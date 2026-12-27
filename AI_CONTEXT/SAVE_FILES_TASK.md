# SAVE_FILES_TASK: check the 3 save files in Unity (Claude Code)

Mode: claude-code-build
One session, on the branch `HUB-SHOP-REDESIGN-B`. This file replaces `CURRENT_TASK.md` for this session only (the shop task waits).
The scripts were written in chat on Dec 27 2026 against `ef02891` and are already in the project. Their logic was tested with stand-ins: they have NEVER run in Unity.
If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`.

## What it does
- `SaveFile` (Core/Save) = 3 files, each with a backup, same functions as `PlayerPrefs`. The options stay in `PlayerPrefs`, shared by the 3 files.
- PRESS START opens the 3 files, with COPY / ERASE / OPTIONS / QUIT under them. A file in progress plays at once, an empty one starts the tutorial.
- First launch: the tutorial at once, file 1, no menu. Web: always the tutorial first, with the last file used.
- A file that never finished the tutorial goes back to the tutorial. Another file than the one the hub was loaded with: black, the hub loads again, the ball dives in.
- The single save from before is copied into file 1, once. The old `PlayerPrefs` keys are never erased.

## Files you may touch
- To fix an error only: the scripts of the pack (list in `README_SaveFiles.md`) and `Assets/Plugins/WebGL/SaveStorage.jslib`.
- `Assets/Prefabs/UI/TitleScreen 1.prefab`: only `FilesPage` and the texts of `Main Menu > Save files texts`, through the Editor.
- `AI_CONTEXT/CURRENT_TASK.md`: only rule 3, see step 7.
No scene is changed. No Git writes, no packages, no Project / Quality / Build Settings, no build.

## Rules
- Editor saves are in `SaveFile.Folder` (`Saves_Editor`). After step 2, copy that whole folder outside the project. At the end put it back and compare.
- NEVER erase `PlayerPrefs`: it holds the old save and the options.
- To set up a file for a test, use `SaveFile` in Play mode or copy a file, never edit a `.sav` by hand (its control number would be wrong).
- A menu that opens a dialog blocks the CLI: ask the user to click it. This is the case for `Add File Slots To Title Menu` and for `Elemento > Save > Erase` and `Damage`.
- Every test loop waits a frame and stops after 90 s. Never leave Play mode on.

## Steps
1. `git status`: only the files of the pack may be new or changed. Anything else: stop and ask. Then compile: 0 errors, 0 new warnings.
2. In Play mode, compare every progress key of the old `PlayerPrefs` save with file 1 (the list is in `OldSave.cs`). All equal. Then make the copy of the folder.
3. STOP: ask the user to click `Elemento > UI > Add File Slots To Title Menu`. Then check the prefab: no empty link in `Save files page`, and `HUB.unity` shows the page (no override hides it).
4. Play from `Boot`. PRESS START, then screenshots at 1920x1080, 1280x720 and 16:10: files page, ERASE mode, the question page. Nothing cut, nothing outside the title frame, columns aligned.
5. Test with the keyboard, then a gamepad if there is one, then the mouse:
   - the file already loaded: goes in with no loading. Another file with progress: black, hub, dive, controls back, right doors open, right skin and powers.
   - an empty file: the tutorial. Stop in the middle, Play again: that file goes back to the tutorial.
   - COPY on an empty file, COPY on a used file (asks), ERASE (asks, NO is selected), Esc / B at each step, OPTIONS and back.
   - finish a level in file 2: file 1 does not change. The Fire race best time and an atom go in the right file too.
   - after a level, SAVE & RETURN TO MENU: the numbers of the file line are right.
6. Backup and web path:
   - read only (it cannot run in the Editor): `WebBuild.HideQuit` hides QUIT in `MainMenu`, `CabinetMenu` and `LevelEndCard` in a browser. In the Editor the 3 QUIT buttons are still there and work.
   - ask the user to click `Damage The Current File`, Play: `CORRUPTED. BACKUP RESTORED.` and the progress is there.
   - `Boot > Test Web In Editor` ON: the tutorial starts with the last file used, and the portal to the hub is there if that file finished it. Put it back OFF.
   - finish a level with the Profiler of the CPU only: the save must not make a visible hitch. Give the ms of `SaveFileRunner.LateUpdate` on that frame.
7. In `AI_CONTEXT/CURRENT_TASK.md` (the shop), rule 3 says to copy the `Shop_*` keys: change it to "copy the `SaveFile.Folder` folder", nothing else.
8. Put the saves back, show the comparison. `git status`.

## Report
AGENTS.md format. For each point: tested in Play mode, only read, or not tested. The real browser storage can only be tested by the user in a Web build.
