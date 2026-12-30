# CURRENT_TASK: One look for every menu, and a hub that wakes up (Claude Code)

Mode: claude-code-build
**M1, M1B and M2 are DONE: do not run them again. Next = M3**, on the branch `title-uniformity` (it must hold the commit of M2), then M4.
Steps M1, M1B, M2, M3, M4, ONE PER SESSION. The user confirms the step in the chat. Do only that step, report, stop.
Start from a `main` that holds the branch `menu-titles-bosses` (the new names, step N1, done) and the corrected `HubPortal.cs`: it must contain `IsTravelling`, `MarkReached` AND `DemoEndCard.TakesPortal`. If one is missing, stop and say so.
World, place and boss names come from `WorldData` (`Title`, `PlaceName`, `BossName`, `Folder`), never typed. The menus already say EKA-87, the 6th power is TEMPORAL REFLUX: keep both.
Written by reading `menu-titles-bosses` at 6d54794 (Dec 30), never tested in Unity. If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`.
Pictures to match, in `AI_CONTEXT/hub_refs/`: `menu_1_title.png`, `menu_2_files.png`, `menu_3_main.png`, `menu_4_powers.png`, `menu_5_options.png`, `menu_6b_grid_reveal.png` (it replaces `menu_6_wake_up.png`), `menu_7_sectors_fire.png`, `menu_7b_sectors_earth.png`, `menu_8_level_list.png`, `menu_9_archive.png`, `menu_10_controls.png`. They show the look and the order. The numbers in them are examples. In `menu_6` and `menu_8` the hub is only a sketch: the light matters, not the shapes.
`[USER]` = decided. `[DEFAULT]` = proposed: ask the user about every one of the step before you start.

## Why (from the user, Dec 29)
- [USER] The pages of the skins (periodic table) and TRIALS look the most professional. Every other menu must look like them.
- [USER] The title and SELECT A FILE must fit that look too. Today the title, the files and the lit hub are all visible at once: a clumsy mess.
- [USER] Behind the title the hub is dark, unlit, like the start of the tutorial. When the player goes in, the sectors opened in his save light up.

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
6. **Saves. During M1B the wrong folder was backed up and an entry of the user was lost.** Before any Play test: ask the open Editor for `SaveFile.Folder` and write this path in the chat. Never guess it: since Dec 29 it is under `LocalLow\Binome\EKA-87`, the old `LocalLow\Alex_G\Elemento` is not used any more and must not be touched. Copy that folder to `Documents\EKA87_SaveBackups\<date and step>`, not to a temp folder. Check that a test save changes a file in it: this proves it is the right one. At the end put the copy back, read the path again, and prove file by file (hash) that it is identical.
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

All of it must fit at 16:9, 16:10 and 3:2. Today POWERS sticks out of its frame at 3:2 because its list ends at x 860 from the middle, and SECTORS and CONTROLS are 1720 wide: staying inside 1390 fixes all three.

---------------------------------------------------------------------------------------------------
# STEP M1: the dark hub, the title, the files

## 1. Unlit behind the title
Why it is lit today: `HubLightDirector > Title Minimum Alive` 0.35 (`HubDark.prefab`), plus the opened worlds, which `HubSocketGlow` and `HubBgQuadrantGlow` light at `Start` from the save.
- `Title Minimum Alive` = 0. New field: how much of `Lobby Light` stays during the title, start at 0.3. Ball halo off while the ball is hidden. The title's floor grid (`TitleFloorGrid`) almost invisible.
- While the title is up, every opened world is HELD dark, as if it were closed. `HubLock.IsRevealed` and the save never change.
- Check what reads `IsRevealed` or `ShowOnReveal` directly and may still shine: portals, CPU faces, race hatch, travel rings, aurora, motes, signs, shop, diamonds. Nothing may be brighter than a faint outline.
- Goal: at first look the screen is black with a title. The shapes are only guessed.

## 2. Waking up (REPLACED by step M1B: do not build this)
Only when the player goes in from the title: `TitleScreen.Dive`, which is also used after another file was chosen (`RequestDive`).
| Time | What happens |
|---|---|
| 0.0 | A file is chosen. The slate fades away, the hub is black |
| 0 to 0.8 | The ball appears, its halo grows with it, the lobby rises to its real light |
| from 1.0 | The opened worlds light up one after the other: Fire, Earth, Air, Water, Aether, 0.35 s apart, with their own rise and spread |
| 2.5 | The player has control. The last worlds may still be rising: never make him wait longer than today |
- Closed worlds stay dark. No world open = only the ball and the lobby.
- It is a quiet effect: no unlock camera, no unlock text, no burst, no lock sound, no progress saved. [DEFAULT] no new sound.
- Coming back from a level, a race or the shop: no title, so everything is lit at once, like today.
- `OpenFlash` is at 0.8 and already off with Flashes off: check that several worlds in a row do not flash too hard.
- All times are fields on `HubLightDirector`. If the title is interrupted or destroyed, nothing may stay held.
- `MarketingCam` and the Test Shots use `HubSocketGlow.Lit` and `ResetLit`: they must work as before.

## 3. The title
- Frame = the slate: `M_Title_Frame` `_HalfSize` (0.685, 0.444), outside almost black, inside veil even from top to bottom (today it lets the lowest third through), one thin line with bright corners, no crosshair, no ruler ticks. Use the material first; change the shader only for what it cannot do (corners, faint grid).
- This material is shared with the end of the tutorial (`TitleReveal`, `TitleTrace`, mode Title Over World in `W0_Tutorial`), where the lines are traced onto the frame. The traced lines must still land exactly on it and the change of scene must stay invisible. Move the texts of that scene too. If the tutorial needs its own values, stop and ask.
- [USER] The logo keeps its Cinzel letters and cyan glow (`menu_1`).
- `TitleCanvas` scales on the height, `TitleMenu` on 0.5: they no longer line up at 3:2. Make them agree.

## 4. The files
- [USER] A save is an ENTRY. Title `SAVES // SELECT AN ENTRY`, rows `ENTRY 1`, `COPY WHICH ENTRY?`, `COPY ENTRY 1 TO...`, `ERASE WHICH ENTRY?`, the questions, `ENTRY_01 CORRUPTED. BACKUP RESTORED.` Some of these words are typed in `MainMenu.cs` and `FileRow.cs`: make them fields.
- (CHANGED by M1B: the hub now shows faintly through) Full slate, opaque: neither the hub nor the logo behind it (`Menu Title Strength` is 0.35 today, it goes to 0). This replaces the older choice "EKA-87 stays behind, fainter". `FilesBackdrop` is not needed any more.
- Same rows as today (ball with its skin, bar, %, chips, diamonds, atoms, `NEW GAME`), same buttons WITH their icons. Diamonds are always losanges, atoms white.
- Erasing stays red and copying stays amber: title, selected row, tint. The messages about a restored file keep their place.
- `OPTIONS` and the question page of the title get the same slate. Corners: `EKA-87` left; right `C:\SAVES` on the saves page, `C:\EKA-87` on the options and question pages.

## Files you may touch
`HubLightDirector.cs`, `HubSocketGlow.cs`, `HubBgQuadrantGlow.cs`, `TitleScreen.cs`, `TitleFrame.cs`, `TitleLayout.cs`, `TitleTrace.cs`, `TitleReveal.cs`, `MainMenu.cs`, `FileRow.cs`, `FileActionButton.cs`, `ElementoFileSlotsBuilder.cs`, `TitleFrame.shader` (the one in `Shaders/Title`), the materials of `Materials/Title`, `HubDark.prefab`, `TitleScreen 1.prefab`, `W0_Tutorial.unity` (title texts only).
New: `Assets/Scripts/UI/MenuSlate.cs`, `Assets/Scripts/UI/Editor/MenuSlateBuilder.cs` (the shared slate; M2 and M3 use it again, plan for that). `HUB.unity`: only if a value is overridden there, list it.
The Options lines made at Play by `StickSensitivityRow`, `VibrationRow` and `CameraShakeRow` copy `FlashButton`: these 3 files may change too.

## Done when
1. Pictures of the title and the files with a save that has 0, 2 and all worlds open: the title looks the same in the 3 cases.
2. Pictures at 0, 0.8, 1.4 and 2.5 s, next to `menu_6`. Same file, another file, new file: right each time, 5 times each.
3. The real end of the tutorial: traced lines, title, dive. No jump.
4. SAVE & RETURN TO MENU from a level, then in again. Back from a level: lit at once.
5. Copy, erase, cancel, damaged file message, web build (no QUIT): nothing cut.
6. 16:9, 16:10, 3:2. Frame time during the wake-up with all worlds open, against today. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
# STEP M1B: the ball reveals the hub

## Why
M1 lights the lobby, then fades the worlds up one by one. The user wanted something else: "dark, ball initialize, world awakes and is revealed by light". [USER] A circle of light bursts out of the ball and uncovers the hub: the ground grid first, then the blocks. It replaces the slow rise and the turns of M1. The dark hub behind the title stays.
Picture: `menu_6b_grid_reveal.png`, 8 moments of the entry from the title (0, 0.25, 0.55, 0.85, 1.2, 1.6, 2.4 and 3.6 s). The hub in it is a sketch, the light, the camera and the order are what matters.

## A. Entering from the title: ONE CONTINUOUS SHOT, 3.6 s [USER]
| Time | What happens |
|---|---|
| 0 | An entry is chosen. The camera starts to move at once |
| 0 to 1.0 | It flies THROUGH the window: the whole page grows around it, texts and boxes get thinner as they come close, the frame leaves by the edges of the screen. Behind it: the faint hub, always there |
| 0.2 to 1.0 | [USER] The ball appears in the dark hub, far ahead, in the middle of the window, with sparks around it. The small ball on the row does not move: it fades with the page |
| to 1.15 | The camera comes down to the ball |
| 1.15 | BURST, when the camera is close: the circle leaves the ball |
| 1.15 to 3.2 | Without stopping, the camera goes back up to the gameplay view. The circle runs on the ground, slow at first, then faster: the lobby, then the worlds |
| 3.2 | The camera lands: the player has control [USER]. If the landing time changes, control follows it |
| 3.6 | The last far blocks are lit |
- **NO fade to black, no cut, no jump, at any moment [USER].** The user liked the old dive and the end of the tutorial because they feel like one long take: keep that feeling. The screen is dark because the hub is dark, never because a black layer covers it.
- **[USER] The hub is ALWAYS there behind the menu, even if faintly lit**: title, saves, options, question page, and during the whole flight. One hub, one light, from the title to the burst: no dip to black in between. This replaces "Full slate, opaque" of M1. The logo stays hidden behind the pages.
  - Faint = the shapes of the lobby and of the worlds can be recognized, but the page is read first. Same look with 0, 2 or 5 worlds open. [USER] He chose the DARKEST of the 3 versions shown: the hub is barely there, seen on a second look, but never gone. Match the first pictures of `menu_6b`. Start from `HubLightDirector > Title Lobby` around 0.17 (0.3 today) and `Title Background` 0.05; if the far worlds are completely invisible, add one field for them.
  - The slate lets it through: a new field on `MenuSlate`, `Screen Opacity`, sent to its own copy of the material (`_ScreenAlpha`, 0.996 today). Start around 0.35 for the title menu, default 0.996 for any other slate. NEVER change `M_UI_Iso_Slate` itself: the shop and the periodic table use it. The rows not selected (`Row Back`, alpha 0.85) also become lighter, around 0.4.
  - Every text must stay easy to read over it. If not, make the hub fainter, not the page darker.
- The camera path is one smooth curve (down, then up): no stop between the two halves, no sudden change of direction or speed.
- What is left of the slate's background thins out with its texts and boxes, while they grow with the frame (`TitleFrame.SetPass`).
- No skip [USER].

**The three ways in**
1. Same entry as the loaded hub: as above.
2. Another entry (`RequestDive`): the hub must load again. Today it fades to black. Instead, freeze the last picture of the saves page on the screen during the load, the way `TitleReveal` does (`Freeze`, `Frozen`, `DontDestroyOnLoad`, wait for smooth frames), then start the same shot from it. The faint hub is in that picture too: the hub loaded under it must have the same light and the same view, so that the change is not seen. The music must not be cut harder than today. Measure how long the picture stays still.
3. End of the tutorial: keep its shot exactly as it is up to the hand-over, then the same dive. No fade added.
A NEW entry goes to the tutorial: unchanged.

## B. Back from a level: short version, about 1.3 s [USER]
- The hub opens with the same faint light as behind the menu, the ball is already there at its return point, whole. The burst starts at once from the ball, normal camera, the circle about 3 times faster.
- [USER] Light first, THEN the level list opens (`HubArrival`, `ReopenLevelSelect`). The ball cannot move and the menu cannot open until then. Nothing may be left locked if the scene changes in the middle.
- NOT after a fall into the void, a hub race, the shop, a travel ring or a travel between portals.
- Other things that may start at an arrival (white fade of `HubFadeIn`, a world opening cinematic, a trial card, the demo end card): the reveal must never play over them. Say in the plan what happens in each case.

## C. The circle
- **Grid first, then blocks [USER].** At the front of the circle, the grid lines of the floors appear. The outlines and faces of the blocks appear a bit behind it (about 16 to 26 u on the sketch).
- What is behind the front has its real light AT ONCE: no slow rise, no turn, no waiting. Discovered worlds simply light up when the circle reaches them.
- **Closed worlds [USER]:** glimpsed while the bright front passes, then dark again as today. Faint: a promise, not a view.
- Colour: the cyan of the menus (#8FE3FF family) [USER]. One value.
- Sound: `SfxType.PowerOnWave`, reused, clearly quieter than in the ceremony, even quieter in the short version [USER]. `Sfx.Play` has no volume today: find the cleanest small way and say it. Check that it does not shake the camera (`CameraShake.OnSound`).
- Flashes off: no burst flash and no bright front, only a soft edge that uncovers the hub. Same duration.

## How (a suggestion, find better if you can)
- `NeonGrid.shader` already has the wave of the ceremony (`_ElementoWave`, `PowerOnWave.cs`). It cannot be used as it is: it ADDS light, so it would light the closed worlds too, for good. What is needed is a MASK: outside the circle the faint light of the menu, unchanged, inside it the real light of the hub, plus the front.
- So at the burst every world can take its real state in one go (zone light, `ShowOnReveal`, background), hidden by the mask, and the circle does the rest. This should remove most of the turn code of M1.
- What has no zone light (rings, signs, portals, shop, diamonds...) is given back when the circle reaches its position, with the blocks.
- Lava, motes, aurora, background props, ball glow: outside the circle nothing may be brighter than it was behind the menu.
- The mask only exists in the hub, only during the reveal. Off = the shader gives exactly the picture of today, in the hub, in the levels, in the tutorial. The ceremony wave, the hub race and MarketingCam do not change.
- Turns of M1 that nothing uses any more (`FirstWorldTime`, `WorldGap`, `WorldOrder`, `WakeFlash`...): remove the fields and the code. The user tuned them for the old version, the values are not needed.
- Camera fields on `TitleScreen` (how close it comes, time of the lowest point, landing time). Fields on `HubLightDirector`, with tooltips: time of the burst, length of the reveal, speed-up, delay of the blocks, front length and strength, colour, strength of the glimpse, volume, and the same for the short version. A context menu "Test reveal (long / short)" in Play mode, to tune it without going through the title.

## Files you may touch
`HubLightDirector.cs`, `HubSocketGlow.cs`, `HubBgQuadrantGlow.cs`, `HubArrival.cs`, `HubMotes.cs`, `HubAurora.cs`, `TitleScreen.cs`, `TitleFrame.cs`, `TitleReveal.cs` (only to share its freeze), `MainMenu.cs`, `MenuSlate.cs`, `FileRow.cs`, `Sfx.cs` (volume only), `NeonGrid.shader`, `Lava.shader`, `HubDark.prefab`, `TitleScreen 1.prefab`. Anything else: ask first.

## Done when
1. Pictures at 0, 0.25, 0.55, 0.85, 1.2, 1.6, 2.4 and 3.6 s, next to `menu_6b`, with 0, 2 and 5 worlds open. With 0: only the lobby.
2. For each of the three ways in: 12 pictures in a row between 0 and 1.3 s, and the position and speed of the camera frame by frame. The hub is visible in every one of them. No black picture, no cut, no jump, the speed never drops to 0.
3. Back from a level of World 1: short version, then the list, 5 times, with buttons mashed. Then void fall, race, shop, ring: no reveal.
4. Closed worlds: seen for a moment, dark after. Nothing brighter outside the circle than behind the menu.
5. Reveal off: pictures of the hub, one level of World 1 and the tutorial identical to before. The ceremony wave still works.
6. Flashes off. Alt-tab and pad unplugged in the middle: nothing stuck.
7. Title, saves, options and question page at 16:9 and 3:2: the hub is there, every text is easy to read. The shop and the periodic table did not change.
8. CPU frame time during the reveal against a normal hub view. 0 garbage per frame. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
# STEP M2: the pause menu, part 1

One shared slate behind the pages of `CabinetMenu`, with a list in the Inspector: page, title, subtitle, path, button names. TRANSMUTATIONS and TRIALS keep their own.
`CabinetMenu.ApplyLook` and `SetInk` paint every text and button in one colour and one font at Play: change that for the pages you convert, or the new look disappears.

| Page | Title // subtitle | Path | Content |
|---|---|---|---|
| Main | `PAUSED // HEATSINK 04` (`PlaceName` + number), or `HUB` | `C:\HEATSINK\04` (`Folder` + number), `C:\HUB` | `menu_3`: the list on the left, totals on the right, this level under them (hidden in the hub) |
| Isotopes (the 6 powers) | `ISOTOPES // 5 OF 6 STABILIZED` | `C:\ISOTOPES` | `menu_4`: the ball at the left with no visible square around it. All the states of `PowersPanel` stay. [USER] SEISMIC DROP is green like its world (#4DFF6E: `Powers > Element 2 > Accent`), its ball stays brown rock |
| Options | `OPTIONS // SYSTEM SETTINGS` | `C:\OPTIONS` | `menu_5`: 9 lines, a bar for the numbers |
| Question | `WARNING // ARE YOU SURE?` | like its page | the question, YES, NO (NO selected) |

- [USER] **No EKA-87 / PRESS START page during the game.** Start or Esc opens the main page at once, in the hub and in levels: `CabinetMenu > Press Start Screen` = Never. The title at the launch of the game keeps its PRESS START.
  `AutoPause` writes CONTROLLER DISCONNECTED on that page: it must now show on the main page, in amber, in place of the subtitle, and go away like today. The old Boot page stays in the prefab, unused.
- [USER] **No chip counter in the lower left of the hub** (`CoreCounter` in `HUB.unity`): switched off, not deleted. The totals of the menu are enough. Check the travel map, the shop, the unlock shots and `MarketingCam`, which look for it.
- **The new words** in the list (`RESUME, ARCHIVE, ISOTOPES, TRANSMUTATIONS, SECTORS, TRIALS...`), the periodic table page, the shop, the builders and the default values of the scripts. Longer words, so check:
  `TRANSMUTATIONS` is about 597 wide at 57 (the box is 330): title and subtitle must be centred together again. `TRANSMUTE.EXE` is about 596 wide at 62 (the box is 480, the money starts at 635): make the box wider and the text about 54. The 3D sign must stay on the building.
  Trial COLLECTOR: `Own {0} isotopes` would now mean powers. [USER] `Own {0} samples`, like the counter STABLE SAMPLES.
  [DEFAULT] The gate card keeps `// NEW POWER`.
- 11 lines in a level, 9 in the hub, one less on the web: no hole, no overlap.
- The `FILE RECOVERED` message gets the same colours and fonts.
- The power card opened from ISOTOPES still opens and closes over it.
- The menu exists in the hub and in every level through `ElementoMenu.prefab`: list the scenes that override it.

Files: `CabinetMenu.cs`, `PowersPanel.cs`, `MenuTotals.cs`, `LevelStrip.cs`, `SectorMarks.cs`, the 3 option rows, the shared slate and its builder, `ElementoMenu.prefab`, `AutoPause.cs`. For the words and the counter only: `IsotopesPanel.cs`, `ShopTerminal.cs`, `SkinShopBuilder.cs`, `IsotopesPageBuilder.cs`, `TrialsPageBuilder.cs`, `TrialCatalog.asset`, `SkinShop.prefab`, `HUB.unity`. Never run the shop builder for this: change the texts. Also `ElementoCabinetMenuBuilder.cs`, `ElementoMenuUpgradeBuilder.cs`, `ElementoPowersPanelBuilder.cs`: they would bring the old look back, only make them refuse, with a message.

Done when: every page in the hub and in 2 levels, next to its picture and next to TRIALS. Keyboard, gamepad, mouse. Unplug the pad. 3 screen shapes. Pages of M3 still usable. Console clean, frame time of the open menu.

---------------------------------------------------------------------------------------------------
# STEP M3: the pause menu, part 2

| Page | Title // subtitle | Path | Content |
|---|---|---|---|
| Sectors | `SECTORS // ` world name | the world's `Folder` | [USER] in the world's colour, see below |
| Archive | `ARCHIVE // 1 OF 30 FILES` | `C:\ARCHIVE` | `menu_9`, see below |
| Reader | `FILE_01 // ` its title | `C:\ARCHIVE` | the text in one box, previous / next in the button names |
| Media window | same title | `C:\ARCHIVE` | same frame and fonts. Picture, voice line, replay: as today |
| Controls | `CONTROLS // GAMEPAD AND KEYS` | `C:\CONTROLS` | `menu_10`, see below |

**Left from M2, do them first (small):**
- The question page of the title still says `[A] SELECT`: it must say `[ENTER] CONFIRM` / `[A] CONFIRM`, like the one of the pause menu (value on `MainMenu` or `TitleScreen 1.prefab`).
- After the pad is unplugged, the button names stay `[A]` / `[B]` until a key is pressed: they must switch to the keyboard names at once, in every menu.
- Not tested in M2: a power that is offline in a level, a power partly charged, the Media window, the menu without QUIT (web). Test them here.

**Sectors** (`menu_7`, `menu_7b`). Same slate as everywhere, but this page wears the colour of its world (`WorldData.Color`): frame, corners, title glow, lines, icons, small texts, and a very dark tint of it in the background. World name, played levels and times stay white. Atoms stay white.
- Rows are boxes like in TRIALS, 2 columns of 10, up to 20 levels. All 3 chips = brighter box. Not played = dim. The boss row also shows its `BossName`.
- Totals on the left above the rows, the 5 worlds as small squares on the right, `[Q] [E]` / `[LB] [RB]` to change. No PREV, BACK, NEXT buttons any more, but the mouse can still click the key names.
- Today the outer border stays cyan around an orange page: gone. Check it with the pale Air colour too: it must not look like the normal cyan pages.
- The colour is set on the slate's own copies of the materials: leaving the page gives the cyan back.

**Archive** (`menu_9`, picture given by the user) [USER].
- Left: one tall box with the atom, and under it a line, then the text of the selected file. Right: 6 x 5 squares, all inside the content area.
- The atom stays `AtomGraphic`: recovered pieces bright, missing ones clearly visible but dim (more than `Missing Alpha` 0.14 today), the piece of the selected file white and thicker.
- Text: `FILE_07 [CORRUPTED]` with the bracket in pink, `LOCATION: HARDDRIVE`. A recovered file: its name with its extension, then its title.
- [DEFAULT] The small bar at the bottom = recovered files out of 30.
- Squares: missing = dark, dim, `??`; recovered = blue, white border, its number. Selected = purple fill, pink border, small `>`, white text. The text (`07` or `??`) still says whether it is recovered.
- Subtitle in white like the other pages, even if the picture has it in cyan. 30 found: `ATOM COMPLETE`, as today.

**Controls** (`menu_10`, picture given by the user) [USER].
- Same drawn gamepad, richer: `GamepadGraphic` draws the double outline, the shoulder shapes, the double rings of the sticks, the small panel lines and a soft glow. By code, no picture imported. The pink curve under the pad too.
- The used buttons are filled and bright, the others are dim. The colour of a power is on its button, its line and its text (DASH orange; GROUND POUND green #4DFF6E). `???` stays for what is not discovered.
- The lines never cross a button or a letter. Texts in the fonts of the slate (the picture has another one): label in Rajdhani, key in ShareTechMono.
- Same slate as every page (1480 x 960), not the wider frame of the picture, and simple corners. Title `CONTROLS // GAMEPAD AND KEYS`. Nothing can be selected here: only `[ESC] BACK` in the button names.
- The buttons are still READ from the Input Actions: changing a binding moves the line. Everything is redrawn only when the page opens.

**Sectors, a world with no built level** [DEFAULT, the answer of the user in the session wins]: `NO SECTOR FOUND`, `Count Only Built Levels` stays on.

Files: `MainMenu.cs`, `ButtonPrompt.cs`, `TitleScreen 1.prefab` (only for the points left from M2), `CabinetMenu.cs`, `SectorsPanel.cs`, `ControlsPanel.cs`, `GamepadGraphic.cs`, `ArchiveMediaWindow.cs`, `OscilloscopeGraphic.cs`, `AtomGraphic.cs`, the shared slate and its builder, `ElementoMenu.prefab`.

Done when: same list as M2 for these pages, with an empty save and a full one. Then one picture of all the menus side by side: they must look like one family.
List the old parts nothing uses any more. Do not delete them.

---------------------------------------------------------------------------------------------------
# STEP M4: the level list joins the family

[USER] The level list is already close: make it consistent, do not redesign it. Picture: `menu_8`.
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

Done when: pictures of the 6 worlds, reached and not reached, in 3 screen shapes, next to `menu_8` and SECTORS. The unlock card of the 5 worlds (Play Test Shot where one exists), the race card before and after a race, the arrival title. Enter a level, back, change world, travel with Back. Keyboard, gamepad. Console: 0 new errors or warnings, 0 garbage per frame.

## Report (each step)
AGENTS.md format. For each "Done when" point: tested in Play mode, only read, or not tested.