# Tutorial Plan & Progress — 00 "The Void" (`W0_Tutorial.unity`)

Source brief: `AI_CONTEXT/TUTORIAL_BRIEF.md`

## Step Checklist (T1 – T4)
- [x] **T1 — BLOCKOUT** (Antigravity, `level`): Created `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity` from `LEVEL_TEMPLATE.unity` (7 root containers), built initial Section 4 grey layout, placed `ElementGate_Base`, `PowerUnlockCeremony` (`Power = None`, `GoldHalo` inactive), `End_Portal` + `LevelExitSequence`, 4 camera zones, 3 inactive signs, `TitleCard_Anchor`; added scene to Build Settings (index 45); verified in Play Mode and ran validator (0 errors, 0 warnings).
- [x] **T1b — SLOPE REVISION + LOADOUT** (Antigravity, `level`): Replaced old A..B8 flat walk with deep `A_IntroPad` (`Y = -58.5`), one continuous 45° `B1_Slope` (`60x60` `NeonShapeMesh` Wedge, `X: 14..74`, `Y: -58.5 -> +1.5`), sloped `B1c_ConduitCeiling` (`X: 14..44`, 6 u above slope), and `B2_TopFloor` (`X: 74..110`, `Y = +1.5`); shifted everything from `C1` onward left by `220 u`; moved `Player`/`StartPortal` to `(0, -58.5)`, set `RespawnManager.KillY = -80`; added `CameraZone_Climb_Slope` + `CameraZone_Wide_B2`; confirmed `LevelLoadout` blocks all element powers even with `CheatOwnedPowers = AllFour` (and no `PlayerLab` in scene). Verified all checks in Play Mode and ran validator (0 errors, 0 warnings).
- [x] **T2a — CORE SYSTEMS** (Claude Code, `build`):
  - [x] 5.1 Wall jump from base gate (`ElementGate.GrantsWallJump`, `CC_ELEMENTO` `runElectricity`)
  - [x] 5.2 Darkness and light (`NeonGrid.shader` tutorial light model, `TutorialLightDirector`, master prop material group property)
  - [x] 5.3 Hesitation prompts (`HesitationHint` driving the 3 inactive `TutorialSign`s; HUD toggle off in tutorial scene)
- [ ] **T2b — INTRO, CELEBRATION, TITLE & MUSIC** (Claude Code, `build`):
  - [ ] 5.4 Intro v2 (`INTRO_LOGO.mp4` -> isometric 3D cube pixel-match -> dolly zoom -> shatter with persistent shards)
  - [ ] 5.5 Celebration v2 (extended `PowerUnlockCeremony` charge phase + power profiles + `OnClimax`)
  - [ ] 5.6 World-space title card "EKA-87" at `TitleCard_Anchor` + white flash -> `HUB` fade-in
  - [ ] 5.7 Reactive music (`ElementoMusicEngine` per-layer hit events, `MusicFlash`, cross-scene persistence) + write `CURRENT_TASK_T3.md`
- [ ] **T3 — DRESSING & WIRING** (Antigravity, `level`): Background/midground/foreground props (cold grey tutorial palette), `BG_DistantGuideFrame`, `BG_DataGrid_FloorPlane_B`, music layer triggers, hub fade-in component in `HUB.unity`.
- [ ] **T4 — AUDIT & PERF** (Claude Code, `audit`): Review against brief, Profiler check (0 GC/frame, Batches/SetPass), fix list.

---

## T1 / T1b Layout & Placement Decisions
- **7 Root Containers:** Kept `LevelCore`, added `Environment`, `Interactables`, `Hazards`, `Collectibles`, `Checkpoints`, `Flow`. Moved `StartPortal` and `End_Portal` under `Flow`. Removed unused inactive template roots (`LevelFrame_40x14`, `ControlPrompt`). No `KillPit` objects existed in the template.
- **Manager, Loadout & Player Settings:**
  - `RespawnManager.KillY = -80` (below deep `A_IntroPad` at `-58.5`)
  - `LevelManager.NextSceneName = "HUB"`
  - `LevelLoadout` on `LevelManager`: `AllowedPowers = None`, `Mode = Play`, `DebugUnlockAll = false` (no `PlayerLab` in scene)
  - `Player` at `(0, -57.5, 0)` (lands on `A_IntroPad` top `Y = -58.5`), `StartPortal` at `(0, -58.5, 0)`
  - `CC_ELEMENTO.StartingPower = Aether`, `CheatOwnedPowers = None`, `CheatElectricity = false`
  - `DebugOverlay.StartVisible = false`
- **NeonBlock CellSize & Whole-Number Sizing (zero root scaling):**
  - `Ground_20x1`, `Ceiling_20x1`, `Wall_1x12` have `CellSize = 1`, `Anchor = TopLeft`.
  - `Ledge_8x1` has `CellSize = 0.5`, `Anchor = TopLeft` — used for all `.5` dimensions (`E3_Tower_AboveCrawl` height 11.5 -> `24x23x4`, `E3_Tower_AboveGateRoom` height 8.5 -> `20x17x4`, `F2_CatchFloor` width 5.5 -> `11x4x4`, `G1_FinaleFloor` width 52.5 -> `105x12x4`).
  - `B1_Slope` (`Slope_45`, `NeonShapeMesh` Wedge, origin at bottom-center): single seamless `WedgeSize = (60, 60, 2)` at `(44, -58.5, 0)` spanning `X: 14..74`, `Y: -58.5 -> +1.5`, with `B1_SlopeBase` (`60x4x2` at `(14, -58.5, 0)`) underneath matching `A_IntroPad`'s bottom (`Y = -62.5`).
  - `B1c_ConduitCeiling` (`Ceiling_20x1`, `Size = (43, 2, 2)`, `rot = (0, 0, 45)`, `scale = (1, 1, 1)`) at `(12.59, -51.09, 0)` — bottom face runs from `(14, -52.5)` to `(44.41, -22.09)`, exactly 6 u vertically above `B1_Slope`.
  - `B2_TopFloor` (`36x4x2`) at `(74, 1.5, 0)` spanning `X: 74..110`.
  - `Boundary_Left` (`1x18x2` at `(-11, -44.5, 0)`, covering `Y: -62.5..-44.5`) and `Boundary_Right` (`1x20x2` at `(380, 24, 0)`).
- **Shifted C1–G3 Coordinates (`-220 u` in X from T1, same Y):**
  - `C1_FirstLedge`: `X: 110..150, Y: +3`; `C2_CatchFloor`: `150..154, +1.5`; `C3_Floor`: `154..180, +3`
  - `D1_CatchFloor`: `180..185, +1.5`; `D2_Floor`: `185..210, +4.5`; `D3_StepUp`: `210..240, +6`; `D4_CatchFloor`: `240..245, +4.5`; `D5_Floor_WellLeftWall`: `245..270, +6`
  - `E1_WellFloor`: `270..274, -3`; `E2_HangingLeftWall`: `269..270, +8..+13`; `E4_E5_TunnelGateFloor`: `274..296, -3`; `E3_Tower_AboveCrawl`: `274..286, +10`; `E3_Tower_AboveGateRoom`: `286..296, +10`; `E5_GateRoom_BackWall`: `296..300, +10`
  - `F1_RunUpPlatform`: `300..320, +10` (continuous top with E3 from `274..320`); `F3_ReturnStep`: `320..322, +8`; `F2_CatchFloor`: `322..327.5, +6`; `G1_FinaleFloor`: `327.5..380, +10`
- **Interactables & Finale (shifted `-220 u`):**
  - `ElementGate_Base` at `(291, -1.4, 0)` (bottom at `Y = -3.0` on gate room floor, glow visible through crawl tunnel from well floor).
  - `End_Portal` at `(370, 12.3, 0)`; `GoldHalo` (`Prefabs/Unused/GoldHalo`) at `(370, 12.3, -0.2)` switched **OFF**.
  - `PowerUnlockCeremony_Trigger` at `(366, 12.0, 0)` (`BoxCollider` trigger `2.5 x 4.5 x 3.0`), `Power = None`, `PortalRoot = GoldHalo`, `PortalCenter = GoldHalo`, `ExitSequence = End_Portal.LevelExitSequence`.
  - `TitleCard_Anchor` at `(370, 45, 20)` for T2b.
- **Camera Zones:**
  - `CameraZone_Climb_Slope` (dist 38, offset `(4, 5, 0)`, blend 0.8): pos `(44, -28.5, 0)`, size `(64, 68, 10)` covering B1 slope (`X: 12..76`), framing upward.
  - `CameraZone_Wide_B2` (dist 40, blend 0.8): pos `(93, 8, 0)`, size `(34, 16, 10)` covering `B2_TopFloor` (`X: 76..110`).
  - `CameraZone_Climb_Well` (dist 42, offset `(0, 3, 0)`): pos `(283, 6, 0)`, size `(30, 20, 10)` covering `E1..E5`.
  - `CameraZone_Wide_Finale` (dist 40): pos `(353.75, 16, 0)`, size `(52.5, 20, 10)` covering `G1..G2`.
- **Tutorial Signs (all inactive for T2a `HesitationHint`):**
  - `TutorialSIgn_Jump` at `(109, 3.0, 0)`
  - `TutorialSign_WallJump` (`TutorialSign`, message `"WALL JUMP"`) at `(272, 0.0, 0)`
  - `TutorialSign_Run` at `(318, 11.5, 0)`

## Accepted Risks (from Brief Section 4)
- **Lesson, not lock:** A skilled player can wall-kick off the vertical face of `F3_ReturnStep` from the `F2_CatchFloor` to reach `G1_FinaleFloor` without doing the running jump. Skips only the lesson; accepted.

## T1b Play Mode Verification (Measured Results)
- **Loadout lockout (`CheatOwnedPowers = Fire|Air|Earth|Water`):** `HasDoubleJumpPower = false`, `HasDashPower = false`, `HasGroundPoundPower = false`, `HasFlipPower = false`. Mid-air 2nd Space press produced single-jump rise only (`2.88 u`, no double jump). Reset `CheatOwnedPowers = None` afterward.
- **Long 45° slope B1 (`14..74`, `-58.5 -> +1.5`) without jumping:** Walked continuously to `B2_TopFloor` at `(77.43, 1.51, 0.00)` in **9.38 s** on the slope (`10.70 s` from `X = 0`), with zero slide-back (`maxBackX = 0.0000`, `maxBackY = 0.0000`). Stand-still mid-slope (`X = 44`) for 0.8 s: `delta = (0, 0, 0)`.
- **First ledge C1 (`X = 110`, `+1.5` step):** Walking stopped at `(109.49, 1.51)`; jumping landed on C1 at `(120.15, 3.01)`.
- **Catch floors return up:**
  - `C2` (`+1.5`) -> `C3` (`+3.0`): landed `(161.65, 3.01)`.
  - `D1` (`+1.5`) -> `C3` (`+3.0` left): landed `(172.13, 3.01)`.
  - `D4` (`+4.5`) -> `D5` (`+6.0`): landed `(251.65, 6.01)`.
  - `F2` (`+6.0`) -> `F3` (`+8.0`) -> `F1` (`+10.0`): landed F3 `(320.50, 8.01)` then F1 `(312.27, 10.01)`.
- **D5 (`+6.0`) -> Tower top (`+10.0`):** Full running jump (even with `CheatOwnedPowers = AllFour` ON) peaked at `maxY = 9.41` (< `10.0`) — **cannot be jumped**.
- **Well trap (without wall jump):** Single jump peaked at `maxY = 0.41` (< `6.0`) — **trapped in well**.
- **Crawl tunnel E4 & gate room E5:** Rolled cleanly past `ElementGate_Base` (`X = 291`) to `(295.49, -2.99)`.
- **Well climb (`CheatElectricity` ticked, then unticked):** Climbed shaft cleanly (`maxY = 10.29`, landed on F1 at `(282.85, 10.01)`). `CheatElectricity` confirmed `false` afterward.
- **Running gap 7.5 (`F1` `X = 320` -> `G1` `X = 327.5`, `Y = +10`):**
  - Walking jump fell onto catch floor F2 at `(327.00, 6.01)`.
  - Running jump cleared cleanly onto G1 at `(340.97, 10.01)`.
- **Ceremony trigger (`X = 366`):** Activated `GoldHalo` (`false -> true`) and glided ball to portal center `(370.00, 11.72)`.
- **Validator (`Elemento > Validate Current Level`):** `0 errors, 0 warnings. All good.`

## T2a Decisions, Hooks & Results
**Hooks for T2b / T3**
- `ElementGate.OnPowerGiven` (UnityEvent): fires when the gate really gave something. `ElementGate_Base` already calls `TutorialLightDirector.BaseGateCrossed`; add the gold-swell layer (`UnlockNextLayer`) to the same list.
- `TutorialLightDirector` (under `Flow`): `Climax()` = world light to 1 in 3 s with the cold tint. **Not wired to the ceremony yet** (needs the `OnClimax` event of T2b). `Flash(position, radius, strength, seconds)` = one of 8 flash points, for `MusicFlash`. `WorldLight` (0..1) can drive the music filter.
- Prop group property: **`_LightGroup`** ("Light Group", 0 = terrain, 1 = prop). Set to 1 on `M_BG_Wireframe_Master`; `M_BG_Deep_Master` is its child and inherits it (14 materials in total are props). It only does something in a scene with a `TutorialLightDirector`.
- `HesitationHint` (`Hint_Jump`, `Hint_WallJump`, `Hint_Run` under `Flow`): yellow box = waiting zone, green = pass, red = fail. Signs stay inactive in the scene.

**Decisions**
- `B1_Slope` uses the `NeonShape` shader (not in the allowed files, knows nothing about the dark). Its renderer is OFF, its collider is untouched; `B1_SlopeSkin` (plain cube, no collider, 4 u thick, same terrain material) gives the look. Any other `NeonShape` / non-`NeonGrid` object placed in T3 will stay fully lit in the dark.
- `Hint_WallJump` has `NeedsWallJump` ON: no "WALL JUMP" text before the gate gave the move. It counts time only (no catch floor in a well).
- Hints and light are NOT reset by a respawn (on purpose). The lent wall jump is: the gate saves / restores it with the checkpoint.
- World light curve: 0 at X 14, 0.06 at the top of the slope (by height), 0.14 at the well, 0.20 at the portal, +0.10 from the gate.
- No UI: `LevelUI/HUD` off, `LevelHUD` component off, `ElementoMenu/Toast` off, `DebugOverlay` off (its OnGUI also cost 368 B per frame), `LevelManager.EnableStars` off. The pause menu still opens on Esc.
- `BallVisuals.Skins` emptied on this scene's player: an equipped shop skin turned the ball red instead of gold at the gate.
- `StartPortal` `Frame` and `FX_Start` off: the ball must be the only light at the start.
- `CameraZone_Climb_Well`: distance 42 -> 52, offset (0,3,0) -> (4,4,0): the gate glow was outside the screen from the well floor, and the climb did not fit. `TutorialSign_Run` moved to (322, 10.5): it was cut off when seen from the catch floor.

**Play Mode results (virtual gamepad)**
- "Own all four" ON: double jump, dash, pound, flip all false; two jump presses rise 3.33 u.
- Well without the gate: top -0.59, no hint after 12 s. Gate: Aether -> gold, wall jump ON (Cheat Electricity off), light 0.16 -> 0.26; a second crossing adds nothing. Climb out OK.
- Walk X 0 -> 109 in 13.9 s, light never went down. Respawn: wall jump back to OFF, light unchanged.
- Jump hint after waiting at the ledge, run hint on the 2nd fall, both gone for good after the pass. Running jump clears the gap, walking jump falls on the catch floor.
- Memory: 0 B per frame from game code. The Editor still shows 368 B per frame from Cinemachine's own Editor-only OnGUI (not in a build).
- `NeonGrid`: SRP Batcher code 0 (compatible). `W1_L01` and `HUB`: before / after images differ only by the normal noise between two identical renders.

## Open Taste Questions (Brief Section 8 — track through T2–T4)
1. **Climax tint (DECIDED):** Cold white-cyan, default `ClimaxTint` ~(0.75, 1.0, 1.15) HDR, tune by eye in T2a.
2. **Base gate light boost (+0.10):** Subtle enough? (Check in T2a.)
3. **Title font:** Needs a serif font file from the user (T2b).
4. **Hesitation timings (8 s, 2 fails):** Tune after first playtests (T2a).
