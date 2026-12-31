# CURRENT_TASK: M4, the level list and its cards join the menu family (Claude Code)

Mode: claude-code-build
Last step of the menu look. M1, M1B, M2 and M3 (title, saves, pause menu, hub reveal) are DONE: do not touch them. Do only M4, report, stop.
Branch: `menu-ui`. It already holds M3. If `ElementoMenu.prefab` has no `OldPages`, you are on the wrong branch: stop and say so.
World, place and boss names come from `WorldData` (`Title`, `PlaceName`, `BossName`, `Folder`), never typed.
M4 was written on Dec 30 before M3, never tested in Unity. If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`.
Picture: `AI_CONTEXT/hub_refs/menu_8_level_list.png`. The hub behind it is only a sketch and the numbers are examples. Living reference: the page SECTORS of the pause menu (`SectorsPanel`, `MenuSlate`), which already wears the colour of its world. Reuse its parts and its builder code (`MenuSlateBuilder`) before writing new ones.
`[USER]` = decided.

## New words (user, Dec 30). They win over every older text and picture
| What | Old word on screen | New word | In the code (do NOT rename) |
|---|---|---|---|
| The page of the 6 powers | POWERS | `ISOTOPES`, path `C:\ISOTOPES` | `PowersPage`, `PowersPanel` |
| The page of the skins (periodic table) | ISOTOPES // YOUR SPECIMENS, `C:\ISO.EXE` | `TRANSMUTATIONS // YOUR SPECIMENS`, `C:\TRANSMUTE.EXE` | `IsotopesPage`, `IsotopesPanel` |
| The shop: list title, 3D sign on the building | ISO.EXE | `TRANSMUTE.EXE` | `SkinShop`, `ShopTerminal` |
| Skin not bought, in the menu | SYNTHESIZE IT IN ISO.EXE | `SYNTHESIZE IT IN TRANSMUTE.EXE` | `BuyElsewhereWord` |
| A save | FILE | `ENTRY` | `SaveFile`, `FileRow` |
**Careful: ISOTOPES changes its meaning.** On screen it is now the powers. In this file, "the page TRANSMUTATIONS" is the periodic table, whatever the scripts are called.
The notes of the ARCHIVE stay files (`FILE_01`, `30 FILES`): only saves become entries. Never change a save key, a file name on disk or an asset name.

## Rules for all steps
1. TRANSMUTATIONS (the periodic table) and TRIALS are the reference. Apart from the new words, they must not change by one pixel, nor the shop. Compare pictures before and after.
2. Look first for an Inspector value. Every new text, colour, size and time is a field.
3. Everything that works today keeps working: keyboard, gamepad, mouse, Back on the same button, sounds, auto-pause ("controller disconnected"), QUIT hidden on the web, Flashes off.
4. Menus run with `Time.timeScale = 0`: unscaled time. 0 garbage per frame while a page is open and nothing changes.
5. A builder says what it creates and asks first. Its dialog blocks the CLI: ask the user to click. It must be safe to run again and must keep the values tuned by the user.
6. Saves: they are not precious. Ask the open Editor for `SaveFile.Folder` (under `LocalLow\Binome\EKA-87`), copy it ONCE to `Documents\EKA87_SaveBackups\<date>_M4`, put it back at the end. Never touch the build saves.
7. No Git writes, no packages, no Project / Build Settings, never delete or rename an asset, never leave Play mode on.
8. Start with a short plan (files, objects, risks) and wait for the user's yes.

## The look, in numbers (read from the periodic table page and TRIALS)
| Part | Value |
|---|---|
| Slate | 1480 x 960, centred, `M_UI_Iso_Slate` on an Image 70 bigger on each side. The panel makes its own copy and sends `_FrameSize`, `_MarkGap`, `_RectSize`, `_CardTime`, `_Boot` (see `TrialsPanel`) |
| Behind it | plain dark, `BezelColor`, no teal screen, no `SlateFrame`, no `Scanlines`, no old `Footer` |
| Title | `PC_ArchivoBlack_SDF` 57 + `M_UI_Shop_Title`, then `//` in #5FE3FF and the subtitle in `PC_Rajdhani_SemiBold_SDF` 44. Both centred together, whatever their length |
| Corners | ShareTechMono 18, #8FE3FF: `PLAYER MENU` left, the path right |
| Line under the title | y 133, from x 45 to 1435 |
| Content | from x 45 to 1435, y 156 to 830 |
| Button names | y 907 (centre), Rajdhani 27, `[KEY] ACTION`, follow the device in use (`ButtonPrompt`). In place of the BACK buttons, but still clickable |
| Bottom | same two lab lines as TRANSMUTATIONS |
| Boxes | `T_PC_Frame`, fill and lines like `TrialRow` |
| Selected row | [USER] purple fill, pink border, small `>`, like the list of the shop. White text |

All of it must fit at 16:9, 16:10 and 3:2.

---
# M4

[USER] The level list is already close: make it consistent, do not redesign it. Picture: `menu_8`.
Where this section and the table above differ (full screen, places, colour of the selected row), this section wins.
`SectorMarks.cs` is also used by the pause menu (SECTORS, THIS LEVEL): those pages must not change.
- Keep: full screen, the portal visible behind, the big selected row, the sliding, the places of everything, the world's colour, the change of world, every rule and time of `LevelSelectTerminal`.
- Selected row: the world's colour, not purple. Purple is for the cyan menus.
- Title in `PC_ArchivoBlack_SDF`, near white with a glow in the world's colour. Rows, subtitle, status and keys in `PC_Rajdhani_SemiBold_SDF`. Small texts and times in ShareTechMono.
- Corners and thin frame like the slate, faint grid, plain lines instead of dashes. `//` before the subtitle.
- Keys: `[ENTER] EXECUTE`, `[ESC] BACK`, following the device in use. The travel text of Back stays.
- The selected row is one box around the whole line, not only around the name.
- A world not reached, `[LOCKED]`, `[NO FILE]`, `[ALERT]`, `... more above`: still readable, same rules.
- Same fonts and frame for the texts that are its sisters: arrival title, unlock card, race card. [USER] Yes, all three: same fonts, frame and glow, their places and timings stay.
- Boss alert, power slates and power cards: do not touch.

Names that must fit, never on two lines, never cut: `COOLING SYSTEM`, `KERNEL ERROR`, `BAD SECTORS`, `HARDDRIVE`, `VENTSHAFT`, `C:\$RECYCLE.BIN\01`, `AUTODESTRUCT SEQUENCE ENGAGED`, `OVERHEAT.EXE`, `DEFENDER.BIN`. Keep the auto size made in N1. Check that `$`, `\`, `[`, `]` exist in the new fonts.

Files: `LevelSelectTerminal.cs`, `LevelRow.cs`, `SectorMarks.cs`, `LevelListBuilder.cs`, `TerminalCanvas.prefab`, its materials, `HubUnlockText.cs`, `HubUnlockBuilder.cs`, `HubUnlockShots.prefab`, `HubRaceCard.cs`, `HubRaceBuilder.cs`, `HubRaceHud.prefab`. The `Panel` object is saved switched OFF, so the list is not in the way in the Game view: keep it so, and make the builder save it so.

Also check, because these came after this step was written:
- The level list opens after the reveal of the hub (back from a level): light first, then the list. Its opening time does not change.
- The other windows that use `HubRaceCard`, `HubUnlockText` or their materials: list them in the plan. If one would change look by accident (the window of a secret portal, travel), give it its own material or ask.

Order: plan, my yes, build, STOP with pictures (list in Fire and Air, one world not reached, unlock card, race card, arrival title, next to `menu_8` and SECTORS). The long tests only after my yes.

Done when: pictures of the 6 worlds, reached and not reached, in 3 screen shapes, next to `menu_8` and SECTORS. The unlock card of the 5 worlds (Play Test Shot where one exists), the race card before and after a race, the arrival title. Enter a level, back, change world, travel with Back. Keyboard, gamepad. Console: 0 new errors or warnings, 0 garbage per frame.

## Report (each step)
AGENTS.md format. For each "Done when" point: tested in Play mode, only read, or not tested.