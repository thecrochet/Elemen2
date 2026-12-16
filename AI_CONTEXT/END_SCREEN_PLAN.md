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
- [ ] LevelManager: ShowEndCard, PreviousBestTime, LoadNext/RestartLevel/LoadScene
- [ ] Sfx: new SfxType entries appended
- [ ] LevelEndCard + builder; W0_Tutorial `ShowEndCard = false`; ARCHITECTURE save key
- [ ] 14 acceptance checks (saves backed up and restored), screenshots, report, STOP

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

## Assumptions
- Core loss in tests driven with `LevelManager.AddTimeBonus(-s)` (the malus path), not by waiting 56 s.
- The TimeOrb / TimeOrb_Big / TimeOrb_Malus added to W1_L01.unity (saved 2026-12-16 14:31) are the user's, not this task's.
- In-game Time Orb pickup flight not watched frame by frame (the BonusPulse path was tested through AddTimeBonus).
