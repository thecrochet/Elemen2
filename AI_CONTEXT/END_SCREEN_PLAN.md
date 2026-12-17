# END1 — Level End Card + Core Chip HUD (checklist)
Spec: `END_SCREEN_TASK.md`. Two steps, STOP for the user after each. Tick items as they finish.

## Step A — Core Chip triangle + HUD
- [x] `UI/CoreChipGraphic.cs` (mesh drawn by code: chip, traces, ring ticks, glow)
- [x] `UI/CoreChipTriangle.cs` (display API: SetCores, SetChipFill, Connect/Disconnect, CircuitComplete, BonusPulse, PunchChip)
- [x] `UI/LevelHUD.cs` drives the chip (pace drain, Core lost/back, StarLost sound)
- [x] `UI/TimeBonusHud.cs` targets `ChipCore` (old `StarCore` kept as fallback)
- [x] Builder `UI/Editor/CoreChipBuilder.cs` (`Elemento > UI > Build Core Chip`) — compiled 2026-12-16, Console 0/0
- [x] Builder run on `LevelUI.prefab` (user OK 2026-12-16; re-run twice: CanvasRenderer fix, round glow)
- [x] Play checks in W1_L01 (2026-12-16): 3/2/1/0 + disconnect + bonus relight screenshots in `Recordings/END1/hud_*.png`;
      GC 0 B (200 HUD frames with animations + 50 forced mesh rebuilds); Flashes ON flicker / OFF smooth fade;
      Tutorial: whole HUD off during the intro, chip hidden by `EnableStars = false`; Console 0/0
- [x] Report, STOPPED for the user. Step B starts here.

## Step B — End Card
- [x] LevelManager: ShowEndCard, PreviousBestTime, PreviousSavedStars, LoadNext/RestartLevel/LoadScene (2026-12-16)
- [x] Sfx: 8 SfxType entries appended + fallbacks in `FallbackOf` (user request 2026-12-16)
- [x] `CoreChipTriangle.SetChipLevel` / `SetRingColor`; LevelHUD skips the old FinishPanel when ShowEndCard
- [x] `UI/LevelEndCard.cs` + builder `UI/Editor/LevelEndCardBuilder.cs` written, compiled 0/0 (2026-12-16)
- [x] Builder run on LevelUI.prefab (user OK 2026-12-16; re-run twice for layout: backdrop, stamp places, footer)
- [x] W0_Tutorial `ShowEndCard = false` (one override); ARCHITECTURE save key `Stars_<sceneName>`
- [x] Checks in W1_L01 / W0_Tutorial / HUB (2026-12-16), saves backed up and restored (all keys read back OK).
      Screenshots `Recordings/END1/card_*.png`, `menu_*.png`, `next_level_to_hub.png`, `tutorial_end_title.png`.
      GC 0 B over 298 frames of a full 0->3 reveal (card + big chip Update). Console 0/0.
- [x] Report, STOPPED for the user.

## END1b — Card polish + Cores renamed Chips (2026-12-16, Claude Code)
- [x] `LevelEndCard.cs`: timeline flipped (0 chips left -> 3 right, fill from the left), stamp/shake/flash/chip punch
      ~30 % slower, PostSkipLock 0.5, Next/Attempt/Atom/Diamond words removed, diamonds right-aligned. Compiled 0/0.
- [x] `LevelEndCardBuilder.cs`: same layout, atom 60 px top-left, diamonds 32 px (spacing 46, user request) top-right, Fill bar, CHIP labels.
- [x] Rename in code: LevelSelectTerminal `[CHIP:n]`, HubStarCounter, StarGate, CabinetMenu, MainMenu, LevelHUD old panel.
- [x] Prefab texts (user OK in chat): CoreCounter Label, SecretPortal LockedText, ElementoMenu CoresButton label.
- [x] DESIGN.md naming line.
- [x] Builder run on LevelUI.prefab (user OK 2026-12-16, diamonds 32 px / spacing 46 first)
- [x] Screenshots `Recordings/END1b/card_*.png` (W1_L01 0/1/2/3 chips + NEW BEST, COLLECTIBLES_SCENE atom, W1_L20 none)
- [x] END1 checks 2, 3, 11, 12, 14 pass; GC 0 B over 306 frames; Console 0/0; saves restored (registry identical)
- [x] Report

END1b decisions:
- Timeline fill colour = colour of the chips it has reached (0 grey-red ... 3 blue), changes as it passes each mark.
- The pointer label shows the run time from the start (a count from the slow end would run backwards).
- Atom icon at (-765, 345) under the Corner label; Diamond row ends at (790, 410), 32 px, spacing 46 (user, 2026-12-16). Timeline y 228 -> 175,
  buttons y -205 -> -185 (fills the room the removed lines left). Checked on the screenshots.
- `ChipPunchTime` is copied into the card chip's `PulseTime` at open; the HUD chip keeps 0.25.

Open points (not this task's files):
- HUB `HubArrival.Returns` is empty: NEXT LEVEL / BACK TO HUB land at the normal spawn, not at the world portal.
- No boss level has a PowerUnlockCeremony yet: check 8 was done with a held `HoldFinishPanel` + `NextSceneName = HUB`
  set at runtime in W1_L01, and with the real portal dive (`LevelExitSequence`).
- `NeonStarCore.cs` is still referenced (inactive StarCore in LevelUI, TimeBonusHud fallback, 2 builders): not deletable yet.

## Decisions
- 2026-12-16 (user): builders edit `Assets/Prefabs/UI/LevelUI.prefab` directly (the HUD lives there,
  nested in LevelCore; LevelCore is its only user). Through Unity's prefab API only.
- The chip art is a generated UI mesh (`CoreChipGraphic`), no textures: crisp at HUD and card size.
- `CoreChipTriangle` is display only; `LevelHUD` reads the LevelManager and drives it (the card will too).
- The old `StarCore` object is deactivated, not deleted. `NeonStarCore.cs` stays until the user deletes it.

- `LevelHUD.PaceStarIcons` is still used by `ElementoNeonHudBuilder` / `ElementoStarHudTools`, so the field stays;
  the builder hides the 3 `PaceStar1*` icons (still active in LevelUI) and empties the list.
- Chip indexes: 0 bottom-left = Core 1, 1 bottom-right = Core 2, 2 top = Core 3. Traces: 0 bottom, 1 right, 2 left.
  Ring arcs sit next to their chip; Core 3 (top) drains first, sweeping clockwise.
- HUD icon 132 px (old StarCore 120 px), same top-left centre (90, -90).

- `CoreChipBuilder.BuildAfterUserOk()` = the same build without the dialog, only for agent runs after the user
  read the list in the chat (a dialog blocks the CLI). The menu always asks.

Step B decisions (2026-12-16):
- Look = the CINE3 title menu of the HUB (user request): frame = `M_UI_EndCard_Frame` (copy of `M_Title_Frame`,
  half size 0.8 x 0.44, crosshairs 0.1, darker inside), Rajdhani SemiBold cyan `(0, 0.898, 1)`, solid cyan bar +
  "> " on the selected button, Montserrat corner label = scene name. No new grid shader (the frame shader has it all).
- Layout in 2 columns split by the frame's centre axis: left = run time, BEST, big chip (HUD chip copy x2.4), CORES;
  right = timeline, next-Core line, Atom + Diamonds, attempt, 5 buttons. Footer with the keys.
- Card open = `Time.timeScale 0` (world frozen behind, music muffles through the engine's existing pause muffle).
- Count-up and ring drain run together (total about 2.5 s). Chips = Cores of THIS run; saved ones dim then bright.
- Next-Core line = best time vs the limit of (best Cores + 1). Timeline: equal quarters 3|2|1|0, so labels never overlap.
- SFX fallbacks (by name, not listened to): CoreChipLight->ChargeGain, CoreStamp->PowerUp, CircuitComplete->GateCross,
  NewBestStamp->Checkpoint, TimeDecrypt->TimeOrbCollect, EndCardOpen->RechargeReturn, MenuMove->LaneEnter,
  MenuConfirm->RechargeUse (the title menu has no sounds of its own).
- Free mode (not ranked): chips show this run's Cores without stamps, no NEW BEST.

## Assumptions
- Core loss in tests driven with `LevelManager.AddTimeBonus(-s)` (the malus path), not by waiting 56 s.
- The TimeOrb / TimeOrb_Big / TimeOrb_Malus added to W1_L01.unity (saved 2026-12-16 14:31) are the user's, not this task's.
- In-game Time Orb pickup flight not watched frame by frame (the BonusPulse path was tested through AddTimeBonus).
