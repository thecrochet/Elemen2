# CURRENT_TASK: BAD SECTORS, the run and its rewards (Claude Code)

Mode: claude-code-build
Three steps, R1 (the run and the slates), R2 (the rewards in the hub), R3 (the powers), ONE PER SESSION. The user names the step in the chat. Do only that step, report, stop.
Needs steps L1B and L2 of `SECRET_LOOK_AND_DIVE_TASK.md`, done and committed. If `HubSecretDive.cs` is not in the project, stop and say so.
Written by reading `main` at d89d588 (Jan 2 2027), before L1 was pushed, never tested in Unity. If the project disagrees with this file, trust the project and say so.
`[USER]` = decided, do not change a letter. `[DEFAULT]` = proposed: ask the user about every one of the step before you start.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`. Pictures in `AI_CONTEXT/refs/`: `Secret_Slates_Final.png`, `Slate_4_Above_The_Portal.png`, `Secret_Lives_Final.png`.
Permission: only the files listed in the step. No Git writes, no packages, no Project / Build Settings, no build profiles, never delete or rename assets, never leave Play mode on. No `multi_compile`.
Scenes, prefabs and data are changed through the Unity Editor (`unity-pipeline`), never as text. Builders say what they create and ask first: ask the user to click.
Saves: before any Play test ask the open Editor for `SaveFile.Folder`, copy that folder away, put it back at the end and prove it is identical.
Start with a short plan (files, objects, risks) and wait for the user's yes.

## The rules [USER]
- A secret portal = 3 levels played in a row with 3 lives for the three. No checkpoint, no level list, no help items.
- A death costs a life. Restart costs a life. Last life lost: `FILE DELETED` for about 1 s, then the hub, beside the portal. Leaving loses the run. The next DESCEND starts again at level 1 with 3 lives.
- NO TIMER: the void eats it. No chip for speed.
- Chips belong to the PORTAL: lives left after level 3 = chips (3, 2 or 1). The best result is kept.
- 3 diamonds per level. The diamonds of a finished level are kept, even if the run is lost later. They add up over several runs.
- A finished level with its 3 diamonds: its grave shows its element, and the player gets the skin of that element.
- The portal won for the first time: the player gets its atom, whatever the chips and diamonds.
- 3 chips + 9 diamonds (also over several runs): the portal is calm and purple. It can still be played. 6 purple portals = the super rare skin.
- Atoms of the portals A to F: 22, 14, 7, 6, 10, 23.

---------------------------------------------------------------------------------------------------
# STEP R1: the run and the slates

## 1. The run: new `SecretRun` (static, in memory only, nothing saved)
- World, level, lives. Starts at DESCEND. Lives through the 3 scenes. Ends at a win, a lost run, a leave, the title.
- A secret level played directly in the Editor: a run starts by itself at that level with 3 lives.
- Lives: `RespawnManager.PlayerKilled` and `RespawnManager.RestartPressed`. Restart pressed while the ball is already dead must NOT cost a second life.
- The last life: the ball must not come back. `RespawnManager` needs one small hook asked just before a respawn (like `RestartOverride`). Off everywhere else: normal levels and the hub stay exactly as they are.
- Pause menu in a run: RESTART = the same as the Restart key, with the question `THIS COSTS A BACKUP`. RETURN TO HUB asks `THIS RUN WILL BE LOST`. [DEFAULT] both sentences.

## 2. The lives on screen
- `Secret_Lives_Final.png`: 3 backup files, lower left corner, a file with the purple ball inside. A death: that file breaks into squares, then stays empty with a red X. Last life: the file is red.
- Drawn by code (a `MaskableGraphic`, like `HelpItemGraphic`). Only in secret levels. The help items use the same corner, but they are off there.

## 3. The void eats the timer
- Arrival in level 1 of a run: the timer is there, at 00:00.00. Once the ball has landed, the frame and the numbers break into pixels that fall into the black hole. About 0.8 s. The player already has the controls.
- Then no timer, no chip icons and no best time anywhere in these levels: HUD, pause menu, end slate. Levels 2 and 3: never shown.
- `GameSettings.ShowTimer` off: nothing to eat, no animation.
- The clock of `LevelManager` keeps running, hidden: saws, jets, lasers and platforms only move while it runs. `BestTime_<scene>` is still saved: it is how the game knows a level is finished.
- `EnableStars = false` in the 3 levels and in `LEVEL_TEMPLATE_SECRET`, also in the template builder.

## 4. Saving the chips
- One number per portal. `LevelManager.GetTotalSavedStars` adds `Stars_<scene>` over the scenes of the build: save the portal's chips on its THIRD scene only, best result kept. Then the chip total and the prices need no change.
- `WorldData` gets a tick `Chips For The Whole World` (off by default). When on, `LevelProgress` counts 3 chips for the world, not 3 per level, in the totals and the percent. Check every screen that reads `LevelProgress.ChipsPerLevel` or `Level.Chips`.
- A portal is WON when that number is 1 or more.

## 5. The slates: `Secret_Slates_Final.png` [USER: approved]
Same family as the pause menu (`MenuSlate`, `HubSlateLook`): frame 1480 x 960, corners, `PC_ArchivoBlack_SDF` title with glow, `//`, Rajdhani, ShareTechMono, selected button filled in purple, `[ENTER]` names that follow the device. Violet. Behind: the black hole with its rays, turning very slowly, drawn by shader, no picture.
- The name of the secret world is on every slate. Put it in `WorldData.PlaceName`: `DEAD HEATSINK` for `World_SecretA`. `Title` stays `BAD SECTORS`. Path: `C:\$RECYCLE.BIN\HEATSINK`, and `\01` for a level. Nothing typed in the code.
- **Portal window.** `BAD SECTORS // DEAD HEATSINK`, under it `WARNING: CORE REBOOT`, small and dim. 3 graves. `DESCEND`, `ABORT`.
  - [USER] Never won: no BEST RUN, no chips, and NO atom, not even grey: it is a surprise. Won: best run with its chips, and the atom.
  - [DEFAULT] The diamonds under a grave, and a named grave, show as soon as that level has been finished once, even in a lost run.
  - Not enough chips: `ACCESS DENIED` as today, in this frame.
- **After levels 1 and 2.** `SECTOR 1 / 3 // DEFRAGMENTED` [USER]. 3 graves (the level just finished, and the ones already finished in this run), diamonds under each, the backup files in ONE row, `2 BACKUPS LEFT`. `NEXT SECTOR`, `LEAVE` (`THE RUN IS LOST`).
- **After level 3.** `DEAD HEATSINK // RECOVERED`. Each file left breaks into squares that build a chip, one after the other, about 0.35 s each, a press skips it. `2 BACKUPS LEFT = 2 CHIPS`. `BACK TO THE HUB` starts the way back of step L2. It says NOTHING about the atom.
- **Graves** (one shared graphic, drawn by code): number, symbol, name, and the line with the colors of its powers. 3 states: not finished = dashed and dim `?`; finished = white line and `?`; finished with 3 diamonds = the element. The name of an element is never shown before that, anywhere.
- New data on `WorldData`, a list of 3: element number, and its powers. Symbol and name come from `PeriodicTable`. World_SecretA: 43 (none), 3 (Fire + Electricity), 16 (Fire + Earth).
- These slates replace `LevelEndCard` in secret levels only. The normal end card is not touched.

## Files
New: `SecretRun.cs`, `SecretLivesHud.cs`, `SecretEndSlate.cs`, `GraveGraphic.cs`, `SecretTimerEaten.cs`, the shader of the slate background, their prefabs and one builder (`Elemento > Secret > Build Slates`).
Edit: `RespawnManager.cs` (the hook only), `HubSecretCard.cs` and its prefab and builder, `LevelHUD.cs`, `CabinetMenu.cs` (the two questions, no time), `LevelProgress.cs`, `WorldData.cs`, `World_SecretA.asset`, `SectorsPanel.cs` (the chip maximum only), `LevelEndCard.cs` (only: leave the place in a secret level), `SecretTemplateBuilder.cs`, the template and the 3 levels.

## Done when
1. A full run with 0, 1 and 2 deaths: 3, 2, 1 chips. A worse run after: the best stays.
2. Game over in each level. Restart as the last life. Restart pressed while dead. Two hazards in the same moment. Crushed. Fall in the void.
3. Diamonds taken in a lost run are kept. Diamonds taken in a level that was not finished are not.
4. Empty save: the window shows no atom, no best run, no name. After a win: both.
5. A normal level, the tutorial, a boss, the hub and a race: deaths, restart, end card, HUD and totals as before.
6. Pictures of every slate next to the reference, 16:9, 16:10, 3:2. Keyboard, gamepad, mouse. Flashes off.
7. Chip and diamond totals in the pause menu, the file screen and the star gates: right before and after a win.
8. 0 garbage per frame while playing. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
# STEP R2: the rewards in the hub

## 1. The atom [USER: in the hub, a celebration, like catching a star in the 3D Mario games]
- Right after the way back of a FIRST win: the hole throws the ball out, and a moment later the atom. It rises, white, turns, and waits about 3 u in front of the portal, above solid floor. A soft column of light. The player has the controls and goes to take it.
- He touches it: controls off, the music goes down. The camera comes close and turns around the ball. The ball rises a little, the atom turns above it, its 3 orbits open wide, a ring of light runs over the floor. `FILE_22 RECOVERED`, and under it `1 / 6` [DEFAULT]. About 3 s, a press skips the end.
- `HubRace` did this for its big spark (`BeginShot`, `TickShot`, `TakeCamera`): same way to take and give back the camera. Use the look of `Atom.prefab`. Atoms are always white.
- Saved the moment it is touched (`NoteLibrary.Recover`), once.
- Nothing new in the save: if the portal is won and its atom is not recovered, the atom waits beside the portal each time the hub loads. So closing the game before taking it loses nothing.
- It must not start during a race, a ring trip, a world opening or the light reveal: it waits.

## 2. Keep it a surprise
- `NoteLibrary.Place` gets a new value at the END: `Secret`. Notes 22, 14, 7, 6, 10 and 23 use it.
- In the Archive, a missing note of this kind says `LOCATION: UNKNOWN` [DEFAULT]. No screen shows a grey atom for a secret world.
- Check that `AtomGraphic.cs` has the `Nucleus` list (22, 14, 7, 6, 10, 23). If not, stop and ask the user for the file.

## 3. Above the portal: `Slate_4_Above_The_Portal.png`
- The 3 graves, same states as the slates. [USER] Seen only when the ball comes near: nothing from far, they grow like the travel rings (`HubRing`: starts at 12 u, full at 6 u). They face the camera.
- The chip label of a locked portal stays. Graves and label never overlap.
- 3 chips + 9 diamonds: the portal becomes calm: no rays, dark violet inside, thin violet ring, slow breath. The first time, it changes in front of the player, after the atom if there is one.

## 4. Skins
- `SkinCatalog`: Secret Level = the level is finished with its 3 diamonds (no chips, no atom any more). All Secret Levels = the 6 secret worlds are purple: a list of worlds instead of `Secret Skins Needed`. A list that is not complete gives nothing.
- The skins themselves are NOT part of this task. [DEFAULT] When one exists, a small line under the grave says `SAMPLE STABLE`.

## Files
New: `SecretAtomReward.cs`, `SecretGraves.cs`, the calm material, their builder.
Edit: `SecretPortal.prefab`, `HUB.unity` (the secret portal only), `HubPortalVisual.cs` if needed, `NoteLibrary.cs` and its asset (the place of the 6 notes only), `SkinCatalog.cs` and its asset, `CabinetMenu.cs` (the location word).
NOT here: a page of the secret worlds in SECTORS. It has no design yet.

## Done when
1. First win: way back, atom, celebration, saved. Second win: no atom. Quit before taking it, load: it is there.
2. The atom can always be reached, also if the ball rolls off the tower. It never falls and never blocks the way.
3. Graves from far, near, moving in and out 10 times. Portal calm with a save that has 3 chips and 9 diamonds, in the two orders (chips last, diamonds last).
4. Archive with 0, 1 and 6 secret atoms. File screen and pause menu totals.
5. Pictures of each moment. Flashes off. Interrupted in the middle (focus lost, Stop Play): nothing stuck.
6. Race, rings, world portals: as before. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
# STEP R3: the powers

## Decided [USER]
- The ball arrives with roll, jump and run ONLY. No wall jump, even if the player owns it.
- A fused gate gives 2 powers at once, sometimes 3, each on its own button. Electricity counts: it gives the wall jump. Two normal gates never add up. The next fused gate replaces the whole set.
- The ball stays the dark purple ball. It wears the skin of an element only during its move.
- Look of the gate = the existing gates drawn on top of each other. No new look.

## Work
1. `LevelLoadout`: tick `Allow Wall Jump`, ON by default: no existing level changes. Off in the secret template. `CC_ELEMENTO.OwnsElectricity` is also read by menus: give the loadout its own test, do not lie to them.
2. `CC_ELEMENTO`: a set of powers lent by a gate, separate from `CurrentPower`, which stays the look. Empty set = exactly the behaviour of today. Read every use of `CurrentPower` in the project first and list them in the plan.
3. `ElementGate`: `Fused Powers` (a list, empty by default) and the existing `Grants Wall Jump`. The flash reaches every quad. No NEW POWER card for a fused gate.
4. `RespawnManager`: saves and gives back the whole set with the return point. These levels have no checkpoint, but a retry must be right.
5. A wall jump on the purple ball has no morph today (it sends no `MoveStarted`): in these levels it flashes the electricity look.
6. Prefab `ElementGate_Fused`: one trigger, one quad per element, each with its own `M_Gate_*`. The powers are chosen on the gate.
7. `PowersPanel`, the HUD cross and `TrailerReplayManager` read the set.

## Done when
1. Each pair: Fire + Electricity, Fire + Earth, Earth + Electricity, Water + Electricity, Air + Electricity, Fire + Air, Fire + Water, Earth + Air, Earth + Water, and one triple. Both moves, in both orders, in the same jump. Die, come back: no power left.
2. Two fused gates in a row: only the second set.
3. Touching and leaving the gate 10 times, dash through it, two gates close to each other.
4. W1_L04, W1_L13, the boss, the tutorial gate, the hub, a race: exactly as before. Say how you compared.
5. 0 garbage. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
## Report (each step)
AGENTS.md format. For each "Done when" point: tested in Play mode, only read, or not tested. What the user should try with his own hands.
