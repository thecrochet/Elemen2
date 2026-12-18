# Tutorial Plan & Progress — 00 "The Void" (`W0_Tutorial.unity`)

Source brief: `AI_CONTEXT/TUTORIAL_BRIEF.md`

## Step Checklist (T1 – T4)
- [x] **T1 — BLOCKOUT** (Antigravity, `level`): Created `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity` from `LEVEL_TEMPLATE.unity` (7 root containers), built initial Section 4 grey layout, placed `ElementGate_Base`, `PowerUnlockCeremony` (`Power = None`, `GoldHalo` inactive), `End_Portal` + `LevelExitSequence`, 4 camera zones, 3 inactive signs, `TitleCard_Anchor`; added scene to Build Settings (index 45); verified in Play Mode and ran validator (0 errors, 0 warnings).
- [x] **T1b — SLOPE REVISION + LOADOUT** (Antigravity, `level`): Replaced old A..B8 flat walk with deep `A_IntroPad` (`Y = -58.5`), one continuous 45° `B1_Slope` (`60x60` `NeonShapeMesh` Wedge, `X: 14..74`, `Y: -58.5 -> +1.5`), sloped `B1c_ConduitCeiling` (`X: 14..44`, 6 u above slope), and `B2_TopFloor` (`X: 74..110`, `Y = +1.5`); shifted everything from `C1` onward left by `220 u`; moved `Player`/`StartPortal` to `(0, -58.5)`, set `RespawnManager.KillY = -80`; added `CameraZone_Climb_Slope` + `CameraZone_Wide_B2`; confirmed `LevelLoadout` blocks all element powers even with `CheatOwnedPowers = AllFour` (and no `PlayerLab` in scene). Verified all checks in Play Mode and ran validator (0 errors, 0 warnings).
- [x] **T2a — CORE SYSTEMS** (Claude Code, `build`):
  - [x] 5.1 Wall jump from base gate (`ElementGate.GrantsWallJump`, `CC_ELEMENTO` `runElectricity`)
  - [x] 5.2 Darkness and light (`NeonGrid.shader` tutorial light model, `TutorialLightDirector`, master prop material group property)
  - [x] 5.3 Hesitation prompts (`HesitationHint` driving the 3 inactive `TutorialSign`s; HUD toggle off in tutorial scene)
- [x] **T1c — SHAFT REVISION** (Antigravity, `level`): Kept `A`..`C3`; deleted old `D1_CatchFloor`, `D2_Floor`, `D3_StepUp`, `D4_CatchFloor`; built `D1_StepUp` (`180..195, +4.5`), `S2_Slope` (`195..225, +4.5 -> +34.5`, 45° `NeonShapeMesh` Wedge `30x30x2`, `MeshRenderer` off + `S2_SlopeSkin` dark look-alike + `S2_SlopeBase`), and 3-segment sloped `S2c` ceiling 6 u above S2 with 2 windows (~3 u around X 205 and X 216); shifted everything from D5 onward by `(-20, +28.5, 0)`; added `CameraZone_Climb_S2`; updated `TutorialLightDirector.LightByX` and shifted `Hint_WallJump`/`Hint_Run`. Verified full route in Play Mode and validator (0 errors, 0 warnings).
- [x] **T2c — PITCH BLACK, SIGNS, BROKEN BALL** (Claude Code, `build`): near-black defaults, climax test fixed, device-aware signs, `Ball_Broken.shader` + 2 materials wired in `W0_Tutorial` only. Details: "T2c" section below.
- [x] **T2b — CELEBRATION & TITLE** (Claude Code, `build`): step 0 (`UseSavedPowers` off), 5.5 celebration v3, 5.6 title card + white flash -> `HUB`, hub fade-in component (not placed). Details: "T2b" section below.
- [x] **T2d — INTRO & MUSIC** (Claude Code, `build`): details in the "T2d" section below.
  - [x] 5.4 Intro v2 (`INTRO_LOGO.mp4` -> isometric 3D cube pixel-match -> dolly zoom -> shatter with persistent shards)
  - [x] 5.7 Reactive music (`ElementoMusicEngine` per-layer hit events, `MusicFlash`, cross-scene persistence) + write `CURRENT_TASK_T3.md`
- [x] **T3 — DRESSING & WIRING** (Antigravity, `level`): 49 props placed under `Environment` (`Props_B1`, `Props_B2_Parkour`, `Props_S2`, `Props_Well`, `Props_Finale`, `Props_Floor`), cold-grey Tutorial palette, `BG_DistantGuideFrame`, `BG_DataGrid_FloorPlane_B`, `HubFadeIn_White` + root `Music` (`ElementoMusicEngine`) in `HUB.unity`. Details in "T3" section below.
- [x] **T3b — FAR LAYER** (Antigravity, `level`): 21 far background props placed under `Environment/Props_Far` (`Z = 68..138`, uniform scale `1.5..2.8`, `M_BG_Deep_Tutorial`, irregular heights/tilts/overlaps, zero `LineRenderer`/`FG_`/static flags). Verified in Play Mode at `X 0, 30, 120, 210, 250, 330` + Title View dark/climax (100% empty), validator 0/0, Console 0/0. Details in "T3b" section below.
- [x] **T4 — AUDIT & PERF** (Claude Code, `audit`): 3 MUST fixes + nice-to-have list in the "T4 Audit" section below. Build measurements not done (stopped by the user).
- [ ] **CINE1 — SPLASH -> CUBE** (Claude Code, `build`): done in the Editor, build made; waiting for the user to watch the build (checklist in the "CINE1" section below).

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

## T1c Shaft Revision Coordinates & Verification (2026-12-13)
- **Kept unchanged:** `Boundary_Left`, `A_IntroPad`, `B1_Slope`, `B1_SlopeBase`, `B1_SlopeSkin`, `B1c_ConduitCeiling`, `B2_TopFloor`, `C1_FirstLedge`, `C2_CatchFloor`, `C3_Floor`, `CameraZone_Climb_Slope`, `CameraZone_Wide_B2`, `TutorialSIgn_Jump`, `Hint_Jump`.
- **Deleted:** `D1_CatchFloor`, `D2_Floor`, `D3_StepUp`, `D4_CatchFloor`.
- **New D1 & S2 Shaft:**
  - `D1_StepUp` (`Ground_20x1`, `Size = (15, 8, 2)`): pos `(180, 4.5, 0)` -> `X: 180..195, Y: +4.5` (jump 3, 1.5 step).
  - `S2_Slope` (`Slope_45`, `NeonShapeMesh` `WedgeSize = (30, 30, 2)`, `MeshRenderer` OFF): pos `(210, 4.5, 0)` -> `X: 195..225, Y: +4.5 -> +34.5`.
  - `S2_SlopeBase` (`Ground_20x1`, `Size = (30, 8, 2)`): pos `(195, 4.5, 0)` (solid underneath `S2_Slope`).
  - `S2_SlopeSkin` (plain cube, no collider, same dark `NeonGrid` terrain material as `B1_SlopeSkin`): pos `(211.41, 18.09, 0)`, rot `(0, 0, 45)`, scale `(42.43, 4, 2)`.
  - `S2c` sloped shaft ceiling (`Ceiling_20x1`, `rot = (0, 0, 45)`, `scale = (1, 1, 1)`, bottom face 6 u vertically above S2):
    - `S2c_Ceiling_1`: pos `(193.59, 11.91, 0)`, `Size = (12, 2, 2)` -> bottom `X: 195.00..203.49`
    - **Window 1:** `X: 203.49..206.50` (`3.01 u` wide, center `205.00`)
    - `S2c_Ceiling_2`: pos `(205.09, 23.41, 0)`, `Size = (11, 2, 2)` -> bottom `X: 206.50..214.28`
    - **Window 2:** `X: 214.28..217.30` (`3.02 u` wide, center `215.79`)
    - `S2c_Ceiling_3`: pos `(215.89, 34.21, 0)`, `Size = (11, 2, 2)` -> bottom `X: 217.30..225.08`
  - `CameraZone_Climb_S2`: pos `(210, 22.5, 0)`, size `(34, 42, 10)`, `CameraDistance = 36`, `TargetOffset = (4, 5, 0)`, `BlendTime = 0.8`.
- **Shifted D5–G3 (`-20` in X, `+28.5` in Y):**
  - `D5_Floor_WellLeftWall`: `(225, 34.5, 0)` (`225..250, +34.5`)
  - `E1_WellFloor`: `(250, 25.5, 0)` (`250..254, +25.5`); `E2_HangingLeftWall`: `(249, 41.5, 0)` (`+36.5..+41.5`); `E4_E5_TunnelGateFloor`: `(254, 25.5, 0)`
  - `E3_Tower_AboveCrawl`: `(254, 38.5, 0)`; `E3_Tower_AboveGateRoom`: `(266, 38.5, 0)`; `E5_GateRoom_BackWall`: `(276, 38.5, 0)`
  - `F1_RunUpPlatform`: `(280, 38.5, 0)`; `F3_ReturnStep`: `(300, 36.5, 0)`; `F2_CatchFloor`: `(302, 34.5, 0)`; `G1_FinaleFloor`: `(307.5, 38.5, 0)`; `Boundary_Right`: `(360, 52.5, 0)`
  - `ElementGate_Base`: `(271, 27.1, 0)`; `End_Portal`: `(350, 40.8, 0)`; `GoldHalo`: `(350, 40.8, -0.2)`; `PowerUnlockCeremony_Trigger`: `(346, 40.5, 0)`; `TitleCard_Anchor`: `(350, 73.5, 20)`
  - `CameraZone_Climb_Well`: `(263, 34.5, 0)`; `CameraZone_Wide_Finale`: `(333.75, 44.5, 0)`
  - `TutorialSign_WallJump`: `(252, 28.5, 0)`; `TutorialSign_Run`: `(302, 39.0, 0)`
  - `Hint_WallJump`: `Zone (252, 32.0, 0)`, `Pass (259.3, 41.0, 0)`
  - `Hint_Run`: `Zone (296.75, 39.0, 0)`, `Pass (312.05, 41.5, 0)`, `Fail_CatchFloor (304.75, 35.1, 0)`
  - `TutorialLightDirector.LightByX`: `(14 -> 0.00), (44 -> 0.02), (74 -> 0.06), (225 -> 0.14), (346 -> 0.20)`.
- **T1c Play Mode Verification (virtual gamepad, `CheatElectricity = false`):**
  - Full route from pad `(0, -58.5)` to ceremony `(350, 40.34)` played cleanly: B1 walk (`10.90 s`), Jump 1 `C1` (`Hint_Jump` appeared on wait, hid on pass), Jump 2 `C2 -> C3`, Jump 3 `D1`.
  - **S2 (`195..225`, no jump):** walked up in **4.68 s** with zero slide-back (`maxBackX = 0.0000`, `maxBackY = 0.0000`), settling on `D5` at `Y = 34.51`.
  - **D5 -> Tower top:** running jump peaked at `maxY = 35.48` (`< 38.5`, not jumpable).
  - **Well trap:** single jump without gate peaked at `maxY = 28.92` (`< 34.5`), `TutorialSign_WallJump` stayed inactive.
  - **Base gate (`X = 271`):** crossed with `CheatElectricity = false`, light boosted (`0.148 -> 0.208+`), `Hint_WallJump` appeared in well after waiting, wall-jump climb reached `F1` (`Y = 38.51`, `maxY = 40.55`) and hid `TutorialSign_WallJump`.
  - **Running gap 7.5 (`300..307.5`):** walking jump fell onto `F2_CatchFloor` (`Y = 34.51`); 2nd fall showed `TutorialSign_Run`; return via `F3` (`+36.5`) -> `F1` (`+38.5`) worked; running jump cleared onto `G1` (`319.13, 38.51`) and hid `TutorialSign_Run`.
  - **Ceremony (`X = 346`):** `GoldHalo` activated (`false -> true`), ball glided to `(350.00, 40.34, 0.00)`, `WorldLight = 0.300`.
  - **Validator & Console:** `0 errors, 0 warnings`.

## T2c Decisions, Hooks & Results (2026-12-13)
**Hooks for T2b**
- `Player > BallVisuals` (scene override): `AetherMaterial` = `M_Ball_BrokenAether`, `NoPowerMaterial` = `M_Ball_BrokenSpark`. The ceremony must put `NoPowerMaterial` back to `Assets/ART/Materials/Ball/M_Ball_BaseSpark.mat`, then call `RefreshSkin()`.
- `Elemento/Ball/Broken` (one shader, two materials): `_Electric` 0..1 = dead to electrified, `_SputterOn` 0..1 = share of the time with power. The "charge" step can raise both.
- `TutorialLightDirector.Climax()` is still not wired to the ceremony (needs `OnClimax`).
- `NeonGrid` fades out between 60 and 140 u from the camera: the far pull-back of 5.5 step 5 must deal with it.

**Why the climax test showed nothing**
- The code ran (world light 0 -> 1), but the old "dark" (outline 0.06 of an HDR color + bloom) was already easy to see, the halo around the ball was already at 100 %, and the lit state was only a normal level with a tint. In Edit mode a click did nothing, silently.
- Fix: darker start, new `ClimaxBrightness` (2) on top of `ClimaxTint`, and the three "Test in Play mode" lines are grey outside Play mode.

**Values**
- `FaintOutline` 0.015, `PropFaintOutline` 0, halo 2 / 5 u x 0.6, gold halo 2.5 / 6.5 u.
- New `PropsFollowWorldLight` (0): props stay black until the climax, except in a flash or in the ball's halo. Shader: the unused `w` of `_ElementoDarkWorld`.
- `LightByX`: 0 at X 14, 0.002 at 44, 0.006 at 74, 0.02 at 225, 0.03 at 346. Gate boost still +0.10.
- `Player Camera` background (scene override): navy -> (0.002, 0.003, 0.007). On navy, the black blocks showed as silhouettes.
- Signs: `TutorialSign.Button` (an action) replaces `{button}` in `Message`. Empty = the sign works as before. `ButtonPrompt` (static) follows the last device used; the mouse does not count.

**Measured (Play mode, virtual devices)**
- Route from the pad to G1 played: walk, 3 jumps, S2, well, gate, wall-jump climb (2.4 s), running gap. World light 0.023 in the well, 0.125 after the gate.
- Signs: "Press Space / A to Jump", "Press Space / A on a Wall", "Hold Shift / RT to Run", swapped live.
- B1 lit pixels: 1.4 % dark -> 24.9 % at the climax. HUB and W1_L01 before / after: only render noise.
- 0 B per frame from game code (368 B = Cinemachine's Editor-only OnGUI). SRP Batcher code 0 for both shaders. Console 0 / 0.
- **Not tested: the well without the wall jump.** The dev save already owns it (an earlier run reached the ceremony), so the well can be climbed before the gate on this PC. `Elemento > Clear Saved Powers` gives a new player's start, but it clears ALL saved powers.

## T2b Decisions, Hooks & Results (2026-12-13)
Screenshots: `Recordings/T2b/` (not in git). Intro (5.4) and music (5.7) moved to T2d: `AI_CONTEXT/CURRENT_TASK_T2D.md`.

**How it is built**
- `PowerUnlockCeremony` has a new slot `Profile` (a `CeremonyProfile` asset). Empty = the old simple ceremony, untouched. Filled = rise, charge, break free, wave, reveal, title.
- `Assets/Data/Ceremony/`: `Ceremony_Base` (finished), `Ceremony_Fire / Earth / Water / Air` (placeholders: own color, own charge and burst particles). Their effects are the prefabs `Assets/Prefabs/Tutorial/CeremonyFX_*`, created when the scene loads.
- `PowerOnWave` (`Flow/PowerOnWave`): the light wave. Shader globals `_ElementoWave` (xyz start, w radius), `_ElementoWaveLook` (on, front length, front strength, seen from far), `_ElementoWaveTint` (rgb, a = prop delay). Never set = 0 = nothing runs, so other levels are unchanged.
- The distance fade (60 to 140 u) is ignored only by what the wave has lit: that is how the machine stays visible from 300 u. No material was changed.
- `TutorialLightDirector.Wave`: when filled, the climax does not light everything at once, the wave does it. `WorldLight` still goes to 1 (for the music).
- `ShellShatter`: the sphere is cut into 26 pieces once at load; the shader moves them. One draw call.
- `HubFadeIn` + prefab `HubFadeIn_White`: drop it in `HUB.unity` in T3, nothing to wire. It plays only when coming from the title card (`AlwaysPlay` to test it).

**Hooks for T2d / T3**
- `PowerUnlockCeremony.OnClimax` (UnityEvent, at the break): already calls `TutorialLightDirector.Climax`. Add the music to the same list.
- Seconds from the trigger: portal wakes 0.8, charge 2.0, break and SAVE 4.8, wave 5.2 to 10.0, camera leaves 5.5 and arrives 8.3, title move 10.2, title lit about 12.7, white 14.9, HUB loads 15.7.
- Props wake up as one object, each up to 25 u late (`PropDelay`), only if their material is `NeonGrid` with `_LightGroup` = 1. Seen with 24 temporary props: parts with another shader (a cable and a small light) stay lit in the dark. T3 must check those.

**Decisions**
- Step 0: `CC_ELEMENTO.UseSavedPowers` = false (scene override). The ceremony still saves the wall jump.
- The reveal is a low 3/4 view (`CeremonyView_Reveal`: (411.5, -13, -198.4), rot (-6, -40, 0), FOV 42), not flat: the machine rises as a diagonal and fills the screen. The title view keeps the ball and the lit floor in frame (`CeremonyView_Title`: (345, 45, -62), rot (-10, 2, 0), FOV 46). Select the ceremony to see both frustums.
- The green `End_Portal` shrinks away when the gold halo wakes up (`PortalToHide`): no dive here, and green killed the gold. It is still the beacon before that.
- `GoldHalo` uses a copy of its material (`M_Ceremony_GoldHalo`), scale 2.5 -> 6.4: the ring was hidden behind the ball and the glow was cut in a square.
- The Player Camera is a "physical" camera: FOV is the height of a 21.95 x 16 sensor fitted on the screen WIDTH. Half width seen = tan(FOV / 2) x 1.3715 x distance.
- The white flash follows the menu option Flashes; the last white screen does not (it hides the loading).
- Title font: no font file in the project, so the default TMP font (LiberationSans) is used.

**Measured (Play mode, virtual gamepad)**
- Well without the gate: top 28.38 (needs 34.5), trapped, with a save that owns the wall jump. After the gate: climbed out in 3.8 s.
- Save erased just before, then played: wall jump saved at the break, ball = `M_Ball_BaseSpark`, HUB loaded, wave and dark globals back to 0 there.
- Simple version (no Profile): saves and exits to HUB as before.
- 0 B per frame from our code during charge, wave and title; one small one-off allocation (about 600 B) at the break. Median frame 7 to 9 ms in the Editor, worst single frame 54 ms around the break.
- SRP Batcher code 0 for `NeonGrid` and the 4 new shaders. Validator 0 / 0, Console 0 / 0.

**Problem found, not fixed (shared prefab)**
- In `LevelCore.prefab`, `Player > MeshRoot > Sphere` is at height 0, but the middle of the capsule is at 0.51. So the ball is DRAWN half inside the floor, in every level with that prefab. Likely fix: `MeshRoot` local Y = 0.5. The ceremony already centers the ball you see, before or after that fix.

## T2d Decisions, Hooks & Results (2026-12-13)
Screenshots: `Recordings/T2d/` (not in git).

**How it is built**
- `Flow/Intro`: `IntroSequence` + `IntroCube` + `LandingPoint` + `IntroCamera` + `IntroVideo` (black image and video over the screen). Everything new in `IntroSequence` is off by default.
- `IntroCube`: the cube is cut into 26 solid pieces once, at load. `IntroCube.shader` moves them from one number (`_Age`). One draw call, no physics. Landed pieces never move again; they dim to 10 % and light up near the ball or in a flash.
- The logo is a true isometric cube with the same drawing on its 3 sides, so the shader draws it by math (no texture, no model).
- Cube side = 2 u: the pad is only 2 u deep, and a 2 u cube is as wide in the gameplay view (175 px) as the logo (176 px). So it keeps its size during the dolly zoom.
- `Music` (root object): `ElementoMusicEngine`, Play On Start OFF. `Flow/TutorialMusic`: start, flow, layers by X, swell, climax, hub track. `MusicFlash` (same object): ticks and notes to flash points.
- Title: `TitleCard.FillViewOf` = the ceremony. The frame takes the size of the screen when it appears, on any screen shape. `CeremonyView_Title` now looks straight at it: (350, 73.5, -7.5), no rotation.
- `CameraView`: shared helper. The game camera has no `MainCamera` tag: `Camera.main` is null in the levels.

**Hooks**
- `IntroSequence.OnLogoGone` -> `TutorialMusic.StartMusic` (also fires when the intro is skipped or already seen).
- `ElementGate_Base.OnPowerGiven` -> `engine.UnlockNextLayer`. `OnCeremonyStart` (new) -> `TutorialMusic.CeremonyStart`. `OnClimax` -> `TutorialMusic.Climax`.
- `ElementoMusicEngine`: `OnLayerHit(layer)`, `FadeTo(volume, seconds)`, `CarryIntoNextScene()`, `FollowMusicOption`.
- `MusicFlash` finds the props by itself at the start: every active MeshRenderer whose material has `_LightGroup` = 1. No prop nearby = it lights the floor.

**Decisions**
- `CarryIntoNextScene()` instead of a `PersistAcrossScenes` tick: the music travels once, then belongs to the hub and stops with it. A permanent one would play over every level.
- No trigger volumes: `TutorialMusic.LayerAtX` = 44 and 110.
- Title sizes: one font file was needed out of the four, Bold.
- The video is shown at 211/255 white, because the game cannot draw a brighter white (see "Found").

**Measured (Play mode)**
- Cube against the last picture of the video, 1920 x 1080: 640 pixels differ, 12 by more than 1 px, 1 by more than 2 px (2.24, the tip of a corner).
- Impact: bottom of the drawn ball at -56.500 = top of the cube, with `MeshRoot` at 0.505. Camera step when the gameplay camera takes over: 0.0000.
- Ticks on at X 44, notes at X 110, gold at the gate, each on the next bar. HUB: the same engine plays the hub track, longest silence 0.10 s.
- Allocations: 0 in every new Update and on the audio thread (3000 blocks, all layers); 1 in 1000 ticks. Sound: 1.2 ms per 21 ms block in the Editor.
- `Old_Tutorial` plays as before. `W1_L04` has no `IntroSequence`. SRP Batcher code 0, validator 0 / 0.

**Not verified**
- The video at normal speed. Unity pauses videos while its window is in the background, so it was stepped picture by picture. Its sound was not heard.
- The route was done by teleport, not played. Nobody has listened to the mix yet.
- `AudioSampleProvider buffer overflow` (1 warning) came while a video was blocked like this. Check that it does not come back in a normal run.

**Found, not changed**
- **White is capped at 211/255 in the whole game:** Neutral tonemapping + color grading in Low Dynamic Range (`PC_RPAsset`). Grading Mode = High Dynamic Range would give real whites and stronger neon, but it changes the look of every level. If it is changed: set `Intro/IntroVideo/Video` color to white and check the swap again.
- The music engine had: the duplicate destroying its whole object, the reset of `_BeatPulse`, the MUSIC option ignored, a scene search every frame without a player. All fixed. `LoadTrack` still creates garbage (used only at the start and behind the white screen).
- Going back to the hub from a level: no music, HUB has no engine of its own (see T3).

## FIX1 Ball sinks + camera loses the ball (2026-12-13)
Measured in Play mode, every rendered frame, with a virtual gamepad.

**A. Ball in the floor: cause**
- It IS a constant offset. On flat floors the ball is drawn 0.490 u inside the floor, all the time, even standing still (W1_L01 start block, W0_Tutorial pad). Up to 0.35 u on the 45 degree slopes.
- Why: the middle of the capsule is 0.505 above the feet, but `MeshRoot` is at 0. It was at 0.505 until commit `93be145` (4 Dec), which changed `Player.prefab` to 0. The parachute (0.32) is still placed for 0.505.
- Why it looks like "sometimes" (explanation, not measured): the bottom half is only hidden where the front of a block is drawn over it.
- Not the cause: `B1_SlopeSkin` and `S2_SlopeSkin` match their colliders exactly (gap 0.0000). Not touched.

**B. Camera loses the ball: cause**
- Tutorial route before the fix: middle of the ball off-screen in **958 of 11355 frames**, down to 19 % of the screen height below the bottom edge.

| Part of the route | Cut by the edge | Middle off-screen |
|---|---|---|
| B1, running down | 279 | 271 |
| B1, turning back up (to B2) | 105 | 97 |
| S2, running up | 271 | 188 |
| S2, running down | 274 | 267 |
| S2, turning back up (to D5) | 112 | 104 |
| Drop into the well | 52 | 31 |

- **Cause 1 (downhill and falls):** Cinemachine's Hard Limits protect the OFFSET point, not the ball. In the two slope zones the offset is (4, 5, 0), so the ball sits about 6 u below the protected point.
- It is made worse by the lens: the camera is physical with Gate Fit Horizontal, so Cinemachine believes the view is 16 u high at distance 32, but the screen shows 12.3 u. `CameraBoundsClamp` used the same wrong height.
- **Cause 2 (S2 uphill, ball stuck near the left edge):** `Lookahead.Time` is 1 in the scenes, 0.1 in the prefab. The camera runs up to 12.9 u ahead. Same route with 0.1: 787 frames off-screen instead of 958, S2 uphill 188 -> 0, downhill unchanged.
- The camera shake fix is probably commit `742dc8a` (12 Dec): brain Smart -> Late Update, look-ahead 0.25 / 8 -> 0.1 / 15 in the prefab, `CameraBoundsClamp` added, and the scenes saved with `Lookahead.Time` = 1. Cause 1 is older than that commit.

**Fix**
- `CameraBoundsClamp.cs`: uses the height the screen really shows, and has a new option `KeepBallOnScreen` (OFF by default, so HUB does not change). When ON, the camera moves with the ball if the ball would pass `ScreenMargin` (10 % left / right, 15 % bottom / top).
- Why code and not the Inspector: Hard Limits can only protect the offset point, and each Camera Zone has another offset. No single value works for all of them.
- `BallVisuals.cs`: the small "pop" of a skin change now grows up from the floor. It pushed the ball 0.055 u into the floor (limit 0.05). Only when `IsSideScroller` is on.
- `LevelCore.prefab`, two values: `Player > MeshRoot` Y = 0.505, and `Cinemachine Camera > Camera Bounds Clamp > Keep Ball On Screen` = ON. **NOT SAVED YET: without them both bugs are still there.** The tests below used these values in Play mode only.

**Check after the fix (one run per level)**

| Level | Frames | Middle off-screen | Ball cut by the edge | Deepest in the floor |
|---|---|---|---|---|
| W1_L01 | 2258 | 0 | 0 | none (0.004 above) |
| W1_L04 | 5261 | 0 | 0 | none (0.006 above) |
| W1_L11 | 3562 | 0 | 0 | none (0.015 above) |
| W0_Tutorial | 11089 | 0 | 0 | none (0.004 above) |

- Quick left / right taps in the three W1 levels: 0 back-and-forth camera moves. Includes a temporary `CrumblingBlock` in W1_L11.
- The upper parts of the W1 levels and the well climb were flown along a path by script, not played with jumps.

**Not verified**
- Ball on a `MovingPlatform`: in the test the ball missed the platform.
- 0 memory per frame: the measurement was spoiled by the test tool (16 KB per frame). The new code creates nothing per frame by reading it.

**Still open**
- `Lookahead.Time` = 1 is saved in W0_Tutorial, W1_L01, L02, L03, L04, L05, L08, `LEVEL_TEMPLATE` and 3 test scenes. The ball no longer leaves the screen, but when running right it stays 10 % from the left edge, and the camera still swings far when turning. Right-click > Revert on that field gives 0.1. Those scenes were not in the allowed files.
- `W1_L20` has its own `MeshRoot` Y = 0 saved in the scene: its ball will still sink until that value is reverted.
- HUB uses `Player.prefab` directly, where `MeshRoot` is still 0. Not touched, not checked.

## FIX2 Electric flickers on the beat (2026-12-13)
Screenshots: `Recordings/FIX2/` (not in git).

**Why it did not work**
- **Props invisible:** the old flash MULTIPLIED the prop material (line color 0.02 to 0.07) by 0.5, then by the distance fade. Result: about 0.001 of light.
- **Not on the beat:** the old flash fired when the sound was COMPUTED. It is heard about 140 ms later, so the light was early, not late.
- The `FX_SparkArc` of the loose cables ran on their own random timer (3.5 to 9 s), never with the music.

**How it works now**
- `ElementoSynthDsp` dates every hit to the sample. `ElementoMusicEngine.OnLayerHeard(layer, heardAt)` and `OnBarHeard(heardAt)` fire on the frame closest to the moment it is heard. `OnLayerHit` is unchanged.
- `TutorialLightDirector`: `ReserveFlash()` + `SetFlash()` = a light driven every frame. `FlickerColor` / `FlickerFaces` = the light itself, sent to `NeonGrid` as `_ElementoDarkFlashTint`. The shader ADDS it to the one prop inside the box, without the distance fade. Skipped when `_ElementoDark` is 0.
- `MusicFlash`: note = `Neon`, tick = `Crackle`, some bars = `Shine`. It groups the pieces by `PropPaletteTarget`, and switches the random timer of the cables off while playing.
- Safety: 3 bright pulses in any second, a quarter of the screen. A hit over the limit is a dim glimmer (`DimGlimmer`). So a tick less than 1 s after a 3-pulse note is dim. Flashes OFF = one soft fade of 1.4 s, no sparks.

**Measured**
- Real sound (Windows loopback) against the light, 60 s at X 120: ticks within 2 ms. Notes: the light is 15 to 49 ms before the note gets loud, because the note swells over 0.25 s. `NoteDelay` (0) moves it.
- Sound delay = 138 ms on this PC, in the Editor (1024 x 4 blocks). The recorder has its own delay of 155 ms, found with a test click and the clock of the sound card, and removed from the results.
- X 66, 96, 100, 120, 330: every note lights a prop that is on the screen, never the same twice in a row. Dark between events.
- 0 allocations (5000 frames, 1000 notes, 1000 ticks). SRP Batcher code 0. Console 0 / 0. HUB: music plays, dark mode off.

**Not verified**
- The sound delay in a build, or on another PC. If the lights feel early: `Music` > `ElementoMusicEngine` > `ExtraLatencyMs`.
- The well (X 250), and the route really played.

## FIX3 Filaments + prop glow (2026-12-14)
Screenshots: `Recordings/FIX3/` (not in git).

**Why `PropFaintOutline` did nothing**
- Same bug as the FIX2 flash: it MULTIPLIED a prop line color of 0.02 to 0.07. On top of that, the prop materials fade out much sooner than the terrain: `M_BG_Wireframe_Tutorial` 30 to 60 u, `M_BG_Deep_Tutorial` 40 to 85 u (not 60 to 140).

**How it works now**
- `NeonGrid`: the faint glow of a prop is ADDED (`PropGlowColor` x `PropFaintOutline`), with its own fade (`PropFadeStart` / `PropFadeEnd`, 150 / 300 u). Inside the `_ElementoDark` block, so other levels never run it. The fade is only for this glow: the halo, the climax and the wave on props are unchanged.
- `ElectricArcs` (object `Flow/ElectricArcs`) + `ElectricArc.shader` + `M_Tutorial_ElectricArc`: 3 ribbons made once. Queue `Transparent-1`: the level blocks are opaque but drawn in the Transparent queue, so the arcs must be drawn just before them to stay behind.
- A tick can become an arc INSTEAD of a crackle (one pulse, not two). Arcs on their own wait for the first tick of the music, so the start stays dead.
- Pulses, screen share, list of props: all asked from `MusicFlash`. The screen share of an arc = its box + its two props.
- `TutorialLightDirector.ReserveFlash()` now gives up to 7 of the 8 flash points (3 for `MusicFlash`, 4 for the arcs). `Flash()` keeps one. Nothing in the game calls `Flash()` today. A third arc at the same moment would not light its props.

**Values**
- Scene: `FaintOutline` 0.006 (user), `PropFaintOutline` 0.006. Arcs: `ArcOnTickChance` 0.35, `IdleArcsPerMinute` 10, `Distance` 6 to 25, `Life` 0.08 to 0.3, `Width` 0.03, `Jag` 0.12, `Brightness` 1, `PropLight` 0.05.
- Halo BEFORE the gate = `HaloInner` 2, `HaloOuter` 5, `HaloStrength` 0.6. `GoldHaloInner` / `GoldHaloOuter` only count after the gate. `HaloStrength` is used for both.

**Measured (Play mode)**
- X 0 black. X 60, 120, 250, 330: faint outlines, 3 arcs caught at each, in 9 to 30 s (the well is the slowest: few props on the screen).
- An arc tried on every frame for 12 s: never more than 3 pulses in a second, never over a quarter of the screen. Flashes OFF: a living arc stops at once, 0 new arcs in 10 s.
- 0 allocations (1000 frames, 299 arcs). SRP Batcher code 0 for both shaders. Console 0 / 0. W1_L01 and HUB before / after: only render noise.

**Not verified**
- Arcs during the ceremony and the title card, the route really played, and a prop farther than 150 u (T3b).

## FIX4 Dust plumes (2026-12-14)
Screenshots: `Recordings/FIX4/` (not in git).

**How it works**
- `DustPlumes` (object `Flow/DustPlumes`) decides when, which prop, how many specks, what color, and sends ONE event per plume. `VFX_DustPlume.vfx` moves everything on the graphics card: event `OnPlume` -> Initialize -> Update -> two outputs (`Specks`, `Haze`). The event goes straight to Initialize (no Spawn block), so several plumes can start in the same frame.
- `DustColumn.hlsl` / `DustLaunch.hlsl` = the two small Custom HLSL blocks. One file per block: each stage compiles the whole file and does not know the same attributes.
- The numbers of the graph (`Life`, `SpeckSize`, `Height`...) are set by the script: tune them on `Flow/DustPlumes`, not on the Visual Effect.
- Place: far props are often taller than the screen or half hidden, so a plume tries 6 heights on its prop and keeps the one we see best. Colliders with their own renderer off (the slopes) do not count as walls.
- Draw order: `Transparent-1`, like the arcs, so the level blocks stay in front (`NeonGrid` writes no depth).
- Shared: `MusicFlash.FindProps(maxSize)` is now public, `MusicFlash.FreeScreen()` also counts the plumes. Plumes use no pulse (they rise softly).
- Flash points: still 8, shader not changed. `ReserveFlash()` can now give all 8 (3 + 4 + 1). So `Flash()` does nothing in the tutorial; no script calls it.

**Decisions**
- `FirstPlumeX` 20: the lonely notes only join the music at X 110, the ticks at X 44. Before that only the bars make plumes. The start pad stays dead.
- `MaxPropSize` 70 (MusicFlash keeps 40): 7 of the 21 far props are taller than 40.
- At the climax the 20000 specks are shared between all the far props, and they are 3 times bigger (`ClimaxSpeckScale`) because the camera is 300 u away.
- `Haze` 0.015 = an extra, very faint soft cloud around the specks.

**Measured (Play mode, 1920 x 1080, RTX 4070 Laptop)**
- A plume from the music caught at X 30, 120, 210, 250, 330.
- Plume against its sound (same clock as FIX2): -2 to +3.5 ms, 18 plumes. The specks exist one frame later, then light up softly.
- GPU (profiler, VFX markers): about 0.06 ms with 1200 to 2800 specks, 0.25 ms with about 17000. One choice of prop = 0.26 ms of CPU, only on the frame of a plume.
- 0 bytes: 3000 frames + 44 plumes, and 520 frames of the climax wave + 24 plumes. Same prop twice in a row: 0.
- Flashes OFF: brightness 0.5, speed 0.5. Same plume: average light 27 -> 12.
- Real ceremony: 51 of 51 props done before the title, 19005 specks reserved at most (14382 alive), 12 % of the screen. Title: brightness 0, no new plume, 0 alive.
- Walk: 3120 specks and 19 % of the screen at most. Console 0 / 0. SRP Batcher code 0.

**Not verified**
- The route really played from start to end, a build, a weaker graphics card.

## T3 Dressing & HUB Results (2026-12-13)
- **Props in `W0_Tutorial.unity` (49 total under `Environment`):**
  - `Props_B1` (7): `BG_DeadRack_Unlit`, `BG_ChipMonolith`, `BG_RAMStick_Tower`, `BG_BrokenBusLine`, `BG_ServerRack_Tall`, `BG_QFPChip`, `BG_HeatsinkWall` (none in conduit `X 14..44` or start pad `X -10..14`).
  - `Props_B2_Parkour` (15): Far skyline (`BG_CapacitorPillar`, `BG_DeadRack_Unlit`, `BG_ChipMonolith`, `BG_RAMStick_Tower`, `BG_HeatsinkWall`), Mid (`BG_BrokenBusLine`, `BG_LooseCable_Spark`, `BG_ServerRack_Tall`, `BG_QFPChip`), FG (`FG_ChassisPost` at `(88, -2, -5.5)` on flat B2; `FG_CableSwoop` at `(130, 12.5, -6)` switched OFF after Play mode check).
  - `Props_S2` (4): `BG_QFPChip`, `BG_CapacitorPillar`, `BG_BrokenBusLine`, `BG_RAMStick_Tower` positioned behind the two 3 u shaft windows (`X ~ 205` and `X ~ 216`).
  - `Props_Well` (9): `BG_DeadRack_Unlit`, `FG_ChassisPost` at `(236, 30, -5.5)`, 3x `BG_ElementVein_A`, `BG_ServerRack_Tall`, `BG_LooseCable_Spark`, `BG_ChipMonolith`, `BG_HeatsinkWall`.
  - `Props_Finale` (10): `BG_QFPChip` (x2), `BG_RAMStick_Tower`, `BG_BrokenBusLine`, `BG_CapacitorPillar`, `BG_ServerRack_Tall`, `FG_CableSwoop` at `(326, 49.5, -6)` (switched OFF), `BG_DeadRack_Unlit`, `BG_DistantGuideFrame` at `(350, 48, 28)` scale `(1.4, 1.4, 1)` (top `Y 54.2 < 60`), `BG_HeatsinkWall`.
  - `Props_Floor` (4): `BG_DataGrid_FloorPlane_B` at `(50, -82, 26)`, `(150, -82, 26)`, `(250, -12, 26)`, `(350, -12, 26)`.
- **Scene-instance overrides (no prefab or shared material edited, no static batching):**
  - Swapped Far/Floor props to `M_BG_Deep_Tutorial`, Mid props to `M_BG_Wireframe_Tutorial` (`Elemento/NeonGrid`, `_LightGroup = 1`).
  - Disabled non-`NeonGrid` accent parts: `BG_CapacitorPillar` (`VentCross_X`, `VentCross_Z`, `PolarityStripe`) and `BG_ElementVein_A` (`ElementVein_Pulse`).
  - Disabled all `LineRenderer`-based props/parts that bloomed into white blobs under `M_BG_Wireframe_Tutorial` in Play mode: all 5 `BG_BrokenBusLine` instances disabled, all 3 `BG_ElementVein_A` instances disabled, and `LooseCable` disabled on all 3 `BG_LooseCable_Spark` instances (keeping their `FX_SparkArc` spark bursts active). Verified in Play mode (`TestWave()`) via Game View screenshots at `X 60`, `X 120`, `X 250` (well), and `X 330`: zero white glow blobs.
  - Kept default `M_FG_Silhouette` / `M_FG_Line` on FG props (`ForegroundFade` compatibility). In Play mode dark checks, `FG_CableSwoop` (`M_FG_Line`, `NeonLine` shader) stayed visibly lit in the dark -> switched both `FG_CableSwoop` instances OFF. `FG_ChassisPost` (`M_FG_Silhouette`) stayed dark except a subtle silhouette inside the ball halo -> kept ON.
- **Play mode & validator checks (`W0_Tutorial.unity`):**
  - `MusicFlash` auto-discovered **492** prop renderers (`_LightGroup = 1`).
  - `Environment` looping `ParticleSystem`s: **0** (spark bursts are non-looping).
  - Title view `(350, 73.5, -7.5)` looking at `(350, 73.5, 20)` verified 100% empty even when fully lit by `TestWave()`.
  - `Elemento > Validate Current Level`: **0 errors, 0 warnings**; Console: **0 errors, 0 warnings**.
- **`HUB.unity`:**
  - Added root `HubFadeIn_White` (`Assets/Prefabs/Tutorial/HubFadeIn_White.prefab`). Tested in Play mode with `AlwaysPlay = true` (faded in and cleaned up), then reset `AlwaysPlay = false` and saved.
  - Added root `Music` with `ElementoMusicEngine` (`Track = 01_Hub_Motherboard_5Quadrants_80bpm`, `PlayOnStart = true`, `PlayerTransform = Player`). Verified `AudioSource.isPlaying == true` in Play mode.

## T3b Far Layer Results (2026-12-14)
- **21 far props added under `Environment/Props_Far` in `W0_Tutorial.unity`:**
  - All instances use `M_BG_Deep_Tutorial` (scene-instance override), uniform root scale `1.5..2.8`, `Z = 68..138`, irregular heights/tilts/overlaps, zero Static flags, zero active `LineRenderer`s, and `BG_CapacitorPillar` accent children (`VentCross_X`, `VentCross_Z`, `PolarityStripe`) disabled.
  - **B1 slope (4):** `Far_B1_ChipMonolith` `(58, -56, 86)` scale `2.2`, `Far_B1_CapacitorPillar` `(62, -28, 72)` scale `1.6`, `Far_B1_HeatsinkWall` `(70, -48, 128)` scale `2.6`, `Far_B1_QFPChip` `(80, -18, 108)` scale `2.4`.
  - **B2/C parkour (5):** `Far_B2_RAMTower` `(96, -24, 92)` scale `2.4`, `Far_B2_QFPChip` `(112, 18, 76)` scale `1.9`, `Far_B2_ChipMonolith` `(126, -34, 138)` scale `2.8`, `Far_B2_HeatsinkWall` `(152, -16, 110)` scale `2.1`, `Far_B2_DeadRack` `(176, -8, 68)` scale `1.8`.
  - **S2 shaft (4):** `Far_S2_QFPChip` `(192, 28, 118)` scale `2.0`, `Far_S2_ChipMonolith` `(202, -4, 96)` scale `2.3`, `Far_S2_CapacitorPillar` `(214, 6, 74)` scale `1.9`, `Far_S2_HeatsinkWall` `(224, 14, 136)` scale `2.5`.
  - **Well (4):** `Far_Well_RAMTower` `(242, 8, 84)` scale `2.3`, `Far_Well_ChipMonolith` `(256, 2, 124)` scale `2.6`, `Far_Well_QFPChip` `(266, 48, 72)` scale `1.8`, `Far_Well_ServerRack` `(272, 18, 96)` scale `2.2`.
  - **Finale (4, adjusted for Title View clearance):** `Far_Finale_ChipMonolith` `(278, 18, 86)` scale `1.8` (shifted left from `X = 284`), `Far_Finale_HeatsinkWall` `(312, 18, 68)` scale `1.5` (lowered from `Y = 22`), `Far_Finale_RAMTower` `(336, 6, 76)` scale `2.0` (lowered from `Y = 10`), `Far_Finale_QFPChip` `(358, 34, 72)` scale `2.2`.
- **Play Mode & validator verification:**
  - Screenshots at `X 30, 120, 210, 250, 330` show faint far silhouettes behind near props with screens mostly black (`lit > 8`: `6.1%–14.8%`; `lit > 20`: `2.4%–8.6%`); `X 0` remains dark behind the start pad.
  - `TutorialLightDirector`: `PropFadeStart = 150`, `PropFadeEnd = 300` left unchanged (farthest props at `Z = 138` remained clearly visible).
  - Flickers/arcs: no far prop caught a flicker or arc (expected because `MusicFlash` picks props 12–40 u from the ball; `MusicFlash` and `ElectricArcs` were not changed).
  - Title view `(350, 73.5, -7.5)` -> `(350, 73.5, 20)` at FOV `46°`: 0 frustum intersections (16:9 and 16:10 with 1.5 u margin) and `0.0%` lit pixels (`maxLum = 1`) in both dark and `Climax()` Play Mode captures.
  - `Elemento > Validate Current Level`: `0 errors, 0 warnings`; Console: `0 errors, 0 warnings`.

## T4 Audit (2026-12-14)
Played in the Editor with a virtual gamepad from the intro to HUB, not teleported: once straight through, once with waiting, falls, running back down both slopes and Flashes OFF. Two short extra runs (event cost, ceremony) used a teleport.
The build part was cut short by the user: only the stuck controls were studied there. Editor numbers are from a 980 x 551 Game view, RTX 4070 Laptop.

### MUST fix before the capture
1. **In a build the controls never work: the ball stays on the first pad after the intro.** Real game bug, not the test tool (same result with no test tool attached).
   - File: `Assets/Scripts/Flow/Tutorial/ButtonPrompt.cs`, lines 23-24 (added in T2c, commit `70d160a`).
   - Who switches the controls on: no script of the game does. Unity's Input System does it alone at start-up. `IntroSequence` only gives back what was on before it locked (`_wasEnabled`); in the build all 7 actions were already off.
   - Cause: `ButtonPrompt.Init` runs at `SubsystemRegistration`, the earliest moment, and touches `InputSystem`. That wakes the Input System too early: it switches the actions on, then its own reset (`InputActionState.InitializeGlobalActionState`, just before the first scene) switches them all off. The package skips this reset in the Editor, so the Editor never shows the bug.
   - Proof in the build: actions off, and the listener of `ButtonPrompt` erased too (0 left; 1 in the Editor). With the actions switched on by hand, the ball moved normally. So the signs would not follow the device in a build either.
   - It should hit every level of any build made since that commit (read in the code, only W0_Tutorial was tried).
   - Smallest fix (code, no Inspector field can do it): move the two `InputSystem.onActionChange` lines to a second method with `RuntimeInitializeLoadType.AfterSceneLoad`. Leave the two resets where they are. Fix NOT tested: make a build and walk.
2. **Flashes OFF does not calm the ceremony or the title.** The walk is fine (no arc, soft fades only).
   - Break (4.8 s after the trigger): the average light of the screen goes from 10 % to 87 %, almost all white. `FlashGroup` follows the option, the rest does not. File: `CeremonyEffects.cs`, `Break()` (shell, sparks, shockwave; which one makes the white was not isolated).
   - Charge (3 to 4.5 s): more than 3 flashes in one second on 12 to 14 % of the screen (ball pulse, ring and arcs; part of it is movement). `Ceremony_Base` > `PulseEnd` = 7 per second.
   - Title: the letters blink about 2 times in 0.6 s while they light up. `TitleCard.cs` line 123 never reads the option.
   - Smallest fix (code, 3 small tests of `GameSettings.Flashes`): OFF = no shockwave and no burst in `Break()`, pulse limited to 2 per second, `light = k` in `TitleCard`.
3. **The camera half of FIX1 is off again.** `Keep Ball On Screen` is OFF in W0_Tutorial, W1_L01, W1_L20 (checked).
   - File: `Assets/Prefabs/Camera/CameraRig.prefab`. Commit `e7703e7` ("intro glow") put it back to 0 and also moved the camera in the prefab: it looks like an accidental Apply.
   - Seen: at the bottom of S2 (X 195 to 205) the ball is cut by the left edge for about 0.6 s, in both runs. Its middle never left the screen (0 of 19819 frames).
   - Smallest fix (Inspector): `CameraRig` prefab > `Cinemachine Camera` > `Camera Bounds Clamp` > `Keep Ball On Screen` = ON. HUB has its own OFF, it will not change. In W0_Tutorial also right-click > Revert on `Lookahead > Time` (1 -> 0.1).

### Nice to have
4. **Small hitch when the ceremony starts:** one frame of 50 ms and 970 KB of garbage, then one of 34 ms at the break. Cause not isolated. Look at `PowerUnlockCeremony.RunBig` and `LevelManager.CompleteLevel` with the Profiler first.
5. **10 of the 70 props are switched off** (5 `BG_BrokenBusLine`, 3 `BG_ElementVein_A`, 2 `FG_CableSwoop`): 39 near + 21 far are really there. Delete them or give them a `NeonGrid` material.
6. **Arcs are rare:** 6 in the whole walk (48 s without waiting). Inspector: `Flow/ElectricArcs` > `IdleArcsPerMinute` (10) or `ArcOnTickChance` (0.35).
7. **Intro video:** the build log says "Unexpected timestamp values, H.264 not baseline". Export `INTRO_LOGO.mp4` again as H.264 Baseline.
8. **V-Sync is off** (`PC` quality level): the build draws as fast as it can (heat, possible tearing in a capture). The user decides: Quality Settings.
9. **4:3 screens only:** the top of `Far_Finale_HeatsinkWall` enters the title view. Nothing at 16:9, 16:10 or 21:9.
10. `Lookahead.Time` = 1 is still saved in W0_Tutorial, W1_L01, L03, L04, L05, L066, L08, W2_L05, `LEVEL_TEMPLATE` and 3 test scenes. Revert each one, the template first.

### Brief section 2, rule by rule
| Rule | Result |
|---|---|
| Nobody can die | OK. 0 hazards, `KillY` -80, two falls in the gap, no death |
| No UI | OK. HUD, `LevelHUD`, `DebugOverlay` off; only the title card on the title picture. Esc still opens the pause menu (T2a decision) |
| No powers except the gate wall jump | OK. Loadout empty, `UseSavedPowers` off, cheats off |
| No checkpoint | OK. 0 |
| Hints only on hesitation | OK. None in the direct run; jump and wall jump after about 8 s, run on the 2nd fall |
| Wall jump tried before the gate | OK. Wall jump = false, highest point 28.85 (34.5 needed). After the gate: out in 2.0 s |

Fresh start: nothing was erased. This scene ignores the save, and the ball had no wall jump before the gate although this PC's save owns it. A copy of both saves was made first.

### Performance in the Editor (milliseconds, median / worst)
| Part | CPU | GPU | Batches | SetPass |
|---|---|---|---|---|
| Dark, X < 44 | 5.4 / 14.9 | 1.3 / 2.0 | 58 / 135 | 28 / 33 |
| Walk, X 44 to 250 | 5.3 / 31.0 | 1.2 / 1.5 | 196 / 252 | 29 / 33 |
| Well and gate | 5.4 / 13.7 | 1.2 / 1.5 | 238 / 260 | 30 / 39 |
| At least two systems together | 5.2 / 8.9 | 1.3 / 1.5 | 152 / 207 | 30 / 33 |
| Climax wave | 5.7 / 10.7 | 1.3 / 1.5 | 762 / 934 | 73 / 89 |
| Title | 5.0 / 10.4 | 1.2 / 1.4 | 27 / 29 | 27 / 29 |

- Direct walk: 2 frames of 8500 over 16.6 ms (31 ms at X 71, 21 ms at the ceremony).
- **All three systems in the same frame never happened**, even when forced: a tick gives an arc OR a crackle, and they share the pulses and the screen.
- Memory: 0 B per frame in the scripts checked (`MusicFlash`, `ElectricArcs`, `DustPlumes`, `TutorialLightDirector`, `ElementoMusicEngine`, `CC_ELEMENTO`, `BallVisuals`, Cinemachine), 249 frames. The 16 KB per frame seen in Play mode come from the Editor's own windows.
- Cost of one event (average / worst): flicker 0.08 / 0.16 ms, arc 0.30 / 1.79 ms, plume 0.19 / 0.23 ms, an arc that finds no place 0.09 ms. Every frame, the three together: 0.04 ms.
- Flash points: all 8 reserved (3 flickers, 4 arcs, 1 plumes). Nothing is starved: only a third arc at the same moment would stay without light, and there were 6 arcs in the whole walk.

### Props
All props use `NeonGrid` with `_LightGroup` 1, except 2 `FG_ChassisPost` (dark silhouette) and the 3 spark effects (short bursts). None lit by itself, none over a jump, no collider, no static flag, no active line.

### Open items of this plan
| Item | Now |
|---|---|
| `MeshRoot` Y 0.505 (prefab, W1_L20, HUB) | Done |
| `Keep Ball On Screen` saved in the prefab | **Undone by `e7703e7`** (fix 3) |
| `Lookahead.Time` = 1 in the scenes | Open (fix 10) |
| HUB has its own music engine | Done |
| The route really played, the well without the wall jump | Done |
| Light on the sound, played | Done in the Editor: usually -3 to +4 ms, twice 12 and 23 ms |
| Arcs during the title | Not looked at |
| White capped at 211/255 | Open, the user decides |
| Ball on a `MovingPlatform` | Open, not in this level |

### Leftovers
No test object, no missing script, `AlwaysPlay` off, cheats off. No Editor-only code outside `#if UNITY_EDITOR` (the build compiled with 0 errors). The Editor "auto tick" belongs to the Unity Pipeline tool: on by default, not in the project or in builds.

### Not verified
- In the build (stopped by the user): frame times, video, music into HUB, plumes, `AudioSampleProvider`, sound delay. So no advice on `ExtraLatencyMs`: keep 0.
- The music level from the ceremony to HUB was recorded in the Editor and never went silent; nobody listened to it.
- **`ProjectSettings.asset` shows one changed line (`preloadedAssets`).** Unity's Input System adds it during a build and removes it after, but the file kept it. Discard that change in Git, do not commit it.

## FIX5 T4 must fixes (2026-12-15)
Measured in the Editor (980 x 551 Game view): the ceremony started by placing the ball in its trigger, every frame captured, brightness = average luma of the screen (0 to 100 %), and of each twelfth of the screen (4 x 3 areas). A "change" = a swing of at least 10 % up or down.

**1. Controls dead in builds** — `ButtonPrompt`: the two `InputSystem.onActionChange` lines moved to a new `Listen()` at `AfterSceneLoad`; the static resets stay at `SubsystemRegistration`. Searched every `SubsystemRegistration` / `BeforeSceneLoad` method (`GridReveal`, `IntroSequence`, `HubFadeIn`, `PowerOnWave`, `TutorialLightDirector`, `PowerMask`, `HubMemory`): none touches `InputSystem`. Must be confirmed in the build (user checklist).

**2. Flashes OFF** — the white of the break comes from the **shockwave** (hidden alone: 99 % -> 27 %; shell or sparks hidden: no change).
- `CeremonyEffects.Break()`, OFF: no shockwave ring, no burst particles; the shell still flies. Instead the shockwave quad shows a soft round glow that rises and falls once in `SoftGlowTime` 1 s (`SoftGlowStrength` 0.12; 0.3 already gave 62 %: very non-linear). Arcs jump `ArcRateFlashesOff` 2 times per second instead of 16.
- `CeremonyProfile`: `PulseEnd` is now a property: the saved value (7, kept by `FormerlySerializedAs`) when ON, capped by `PulseMaxFlashesOff` (2) when OFF. `PowerUnlockCeremony` reads it as before, unchanged.
- `TitleCard`: OFF = the letters light up with one smooth fade (option read once in `Show()`).

| Flashes | Charge: screen max / worst area | Break: screen max / worst area | Title: worst area |
|---|---|---|---|
| ON before | 21 % / 7 changes per s | 100 % / 3 | 5 changes per s |
| ON after | 20 % / 5 | 100 % / 3 | 5 (unchanged) |
| OFF before | 20 % / 6 | 99 % / 3 | not measured (TitleCard was already fixed; T4: 2 blinks in 0.6 s) |
| OFF after | 23 % / 2 | **28 %** / 3 | **1** |

- Left as is (user decision): in OFF one twelfth of the screen still changes 3 times in about 1 s around the break. It stays with every ceremony effect hidden (3 changes), so it comes from the ball reveal, the camera shake and the climax sparks of `PowerUnlockCeremony.Climax` (not in the allowed files). The last white screen (15.5 s, 100 %) is the slow 0.5 s fade that hides the loading: it ignores the option, as decided in T2b.

**3. Hitch** (Profiler, 3 windows)
- Break: `Sfx.Play` read the sound from the disk (`SoundManager.LoadFMODSound` > `File.Open`, 8-9 ms of a 20.5 ms frame): the ceremony sounds have "Preload Audio Data" OFF. Fixed: `PowerUnlockCeremony.Start()` loads the clips of `GateCross`, `BlockBreak`, `PowerUp` once. After: no frame over 15 ms at the break.
- Start: 25.7 ms frame = `Mono.JIT` 5.6 ms (first run of `RunBig`) + `CameraZone.OnTriggerEnter` 3.6 ms. The 970 KB of garbage of T4 was not seen again (probably the Editor's first run).
- About 1.3 s into the charge (3.5 s after the trigger): `ElementoMusicEngine.Update` `Mono.JIT` 5.3 ms, then the next frame waits 37.7 ms for the graphics card (`WaitForLastPresentation`) right after `VFX.ParticleSystem.BatchInit`: first use of a VFX graph. Not fixed: outside the allowed files (music engine, VFX). Check it in the build.

**4. Shards pushed by the ball** — `IntroCube` + `IntroCube.shader`: one pixel per piece in a small float texture (slide X, slide Z, turn); the shader moves the landed piece by it. One push per touch, in the rolling direction, then friction. No collider, no Rigidbody, nothing created after Awake. Inspector: `PushRadius` 0.5, `PushStrength` 0.3, `Friction` 8, `SpinStrength` 0.6. Measured, ball moved over the pad at walk speed 11 (`MaxGroundSpeed` of the scene): 25 of 26 pieces moved 0.1 to 0.73 u (mean 0.63), turned up to 15 degrees, 0 left the pad, the ball's height never changed. The speed of the ball is smoothed for the pieces only (one uneven frame threw pieces 1.7 u).

**5. `DustPlumes.Width`** (default 0.6) multiplies the X and Z of the prop size sent to the graph. The number of specks still follows the real prop width, so plumes are narrower and denser.

## FIX6 Depth: horizon + light motes + warm-up (2026-12-15)
Screenshots: `Recordings/FIX6/` (not in git). Game view set to 1920 x 1080 for the GPU numbers.

**How it works**
- `Flow/AmbientMotes` (`AmbientMotes.cs` + `VFX_AmbientMotes.vfx`). System 1 = 4000 motes spawned once (event `OnMotes`), world box X -30..430, Y -95..95, Z 15..150, wrap-around, twinkle, soft edges of the box. System 2 = 8 wisp slots (event `OnWisps`), positions sent by the script each frame (`Wisp0..7`), soft halo texture `T_SoftGlow.png` (made for it). All blocks are Custom HLSL inline in the graph.
- Motes are in WORLD space, not around the camera: so the reveal view and the climax wave work (the wave makes the specks it passes `WaveBoost` x brighter).
- Wisps wander from prop to prop (props with middle Z 15..150) inside a window around the camera (`Ahead` 60, `Behind` 40), fade out when left behind, come back ahead.
- **Light path choice:** NOT the flash points (still 8, all used). New globals `_ElementoDarkWisp[8]`, `_ElementoDarkWispLook`, `_ElementoDarkWispShape` in `NeonGrid.shader`, ADDED to props only, inside the `_ElementoDark` block (other levels never run it). Soft round falloff.
- Screen budget: the lit circle of each wisp counts (x pi/4) in `MusicFlash.FreeScreen()` (new field `MusicFlash.Motes`); the wisps take at most `MaxScreenShare` 0.08 and only what is free.
- `Environment/Horizon_Tutorial` (`HorizonGlow.cs`): 3 quads at Z 260 / 330 / 400 with `M_Tutorial_HorizonGlow` (copy of `M_HorizonGlow_Fire`, cyan, opacity 1). Each band gets a runtime material copy; only the color is scaled. Level = `Brightness` 0.03 x `MotesByX` x (1 + 10 x WorldLight); rises to the full `ClimaxColor` when the light wave reaches the band; off (renderer disabled) at the title.
- Start pitch black: `MotesByX` 0 until X 20 (only goes up). Title: motes, wisps and horizon fade in `TitleFade` 0.8 s (same timing sum as DustPlumes). Flashes OFF: no change (nothing flashes).
- `Flow/SceneWarmUp` (`SceneWarmUp.cs`): at load, 1 invisible `OnPlume` event to `VFX_DustPlume`; compiles the methods of 13 scripts (incl. nested coroutine classes; `CeremonyEffects` / `ShellShatter` read from the ceremony prefabs, nothing changed there); plays `GateCross`, `BlockBreak`, `PowerUp` once at volume 0; switches `GoldHalo` (the portal) on for one frame then off.

**Measured (Editor, RTX 4070 Laptop)**
- GPU at 1920 x 1080, X 210, all on vs all off (300 frames each, 2 rounds): 0.648 / 0.618 vs 0.618 / 0.663 ms. No measurable cost (noise +-0.04 ms).
- Wisp on a prop, same frozen frame with `LightStrength` 0.04 vs 0: up to +47/255 on the prop lines, a soft round pool, 1 % of the screen.
- Charge, cold scripts, Profiler on (from the trigger):
  - Warm-up off: trigger frame 22-24 ms (`RunBig`: sound opened from disk 8 ms + JIT 2.7-5 ms), plume graph set-up 6.8-8.1 ms at its first plume, one frame 30.8 ms at 1.2 s in one run (none in another).
  - Warm-up on: trigger frame 18.5 ms (`RunBig` 2.9 ms, no disk load), no graph set-up in the charge. One frame of 55 ms at 1.2 s in one run = culling taking in new renderers (`QueuePrepareIntegrateMainThreadObjects` 48 ms), the moment `PortalRoot` (GoldHalo) switches on. Confirmation run with the GoldHalo wake-up: trigger frame 15.5 ms, but the 1.2 s frame is still there (36.2 ms, no JIT, no graph set-up). So waking GoldHalo at load does NOT remove it: cause measured as culling in that frame, root not found.
  - `RuntimeHelpers.PrepareMethod` alone did nothing in Mono (JIT still seen in `ElementoMusicEngine.Update`, 4 ms); `GetFunctionPointer()` added, effect not confirmed.

**Not verified**
- Screenshots of the climax and the title (title 0 % lit is by code, not measured). X 0, 60, 120, 210, 250, 330 taken.
- 0 GC of the new scripts (written without allocations; not profiled). SRP Batcher of the changed shader (globals only, CBUFFER untouched; not checked in the Frame Debugger). W1_L01 and HUB before/after.
- The charge target (no frame over 20 ms) is NOT proven.

## CINE1 Splash -> cube (2026-12-15)
Screenshots: `Recordings/CINE1/` (not in git). Agent tools: `AgentScripts/` (SetupCine1, TuneCine1, MakeBoot, FixMenu, SplashMeasure, MotionProbe, BreakProbe, HandoverProbe, BootTest/BootRead, BuildCine1).

**How it works**
- `Intro/IntroVideo` switched off; `IntroSequence.IntroVideo`, `VideoGroup`, `VideoImage` emptied. `INTRO_LOGO.mp4` kept.
- `IntroSequence.MatchSplash` (new, default off): no video, first frame black, the cube fades in (`SplashFadeIn` 0.25 s) on the pixels of the splash cube, `LogoHold` 0.8 s, then the orbit + dolly zoom of T2d (`OrbitTime` 3.5 s) to the gameplay view. Size = share of the screen HEIGHT (`SplashCubeHeight`), offset from the middle in screen heights (`SplashCubeCenter` measured on `SplashAspect` 16:9), so other 16:9 sizes match.
- Pure black during the logo: `SplashBlackBackground` (camera colour black, back to the scene colour during the move) and `SplashNoBloom` (a temporary global Volume made in code, Bloom intensity 0, weight 1 -> 0 during the move, destroyed at the end; no profile asset changed).
- `IntroCube.FloorBelow` (new, default 0): gap between the cube and the floor; pieces land on the floor. `UseLogoColor` + `LogoColor` (new, default off): the grey of the logo on the runtime material copy. `SetFade()` + shader `_Fade` (default 1).
- `Boot.cs` + `Assets/Scenes/Boot.unity` (build index 0): one camera (black, draws nothing, no post) + `Boot`. No save -> `NewGameSceneName` `W0_Tutorial`; save -> `TitleSceneName` `MainMenu`. Save = same test as MainMenu CONTINUE (`Save_Started`, a power, a recovered note, a best time of any build scene).
- `MainMenu` > `NewGameSceneName` and `ExtraSceneNames`: `00_Tutorial` -> `W0_Tutorial`.

**Decisions (scene values)**
- Cube centre (0, -53, 0): bottom 4.5 u above the pad top (-58.5), `FloorBelow` 4.5, `CubeTopY` -52. `EndLookOffset` (0, -1.096, 0.167) = the same end look point as before (old 3.404 - 4.5); the build has (0, -1.1, 0.17), 0.004 u off, set after the build, so the gameplay view is unchanged.
- Calibrated against the splash at 1920 x 1080 (the slits of the drawing cut the top corner, so the drawn box is not the full cube): `LogoPitch` 34 (was 35.264: the splash cube is a little flatter than isometric), `SplashCubeHeight` 0.1539, `SplashCubeCenter` (0.4746, 0.4999), `LogoColor` 0.91 grey (= 203/255 on screen after tone mapping).
- The fade steps are at most 1/30 s: the long first frame after loading (0.14 s in the Editor) must not eat it.

**Measured (Editor, Game view 1920 x 1080)**
- Hold frame vs `unity_splash_frame.png`: x 839..984, y 460..623, 145 x 163 px = the same box (0 px). Side corners within 1.4 px. Grey 203. Outside the cube: 0 non-black pixels.
- First frame: fade 0 (black). Camera start: the cube moves 0.03 px in the first frames of the move, then smoothly (no jump).
- Break at t 5.64 s, ball centre -51.71 (cube top -52): the ball falls through the cube. Ball rests at -57.99; 26 pieces on the pad. Gameplay camera hand-over: step 0.000.
- 16:10 (1920 x 1200): cube 161 x 181 px = 0.151 of the height (same share), y 0.4258..0.5767 (same), x 0.4297..0.5135 of the width (the offset from the middle is kept in screen heights). Black outside. How the Unity splash itself looks at 16:10 was NOT measured.
- Boot with the Editor's save -> `MainMenu`. Console 0 / 0.

**Not verified**
- The build (user checklist below). The no-save path of Boot (the Editor's save was not erased).
- The frame grab in the build vs the splash (done in the Editor only).

**Build checklist (user)**
1. Run `Builds/CINE1/Element2.exe` (Development Build, full screen 1920 x 1080). First run = no save: splash -> black -> grey cube where the splash cube was -> 0.8 s -> camera moves out, cube becomes 3D and floats above the pad -> ball falls through it -> pieces on the pad.
2. The cube must not jump when the splash ends or when the camera starts moving.
3. Roll on the pad: the pieces get pushed and stay. Controls work.
4. Quit, start again: Boot -> `MainMenu` if the game has saved something (NEW GAME there loads `W0_Tutorial`).
5. Optional: Print Screen just after the splash, compare with `unity_splash_frame.png` (box x 839..984, y 460..623 at 1080p).

## Open Taste Questions (Brief Section 8 — track through T2–T4)
1. **Climax tint (DECIDED):** Cold white-cyan, default `ClimaxTint` ~(0.75, 1.0, 1.15) HDR, tune by eye in T2a.
2. **Base gate light boost (+0.10):** Subtle enough? (Check in T2a.)
3. **Title font (DONE, T2d):** TeX Gyre Adventor Bold.
4. **Hesitation timings (8 s, 2 fails):** Tune after first playtests (T2a).

## CINE2 Power slate + charge hitch (2026-12-15)
Checklist (tick as done, resume here):
- [x] Code: `PowerSlateProfile.cs`, `PowerSlate.cs` (Flow/Tutorial), `CeremonyProfile.Slate`, `PowerUnlockCeremony.SlateHold` + pause after the break + portal kept ON (shrunk to 0.0001) instead of SetActive. Compiles 0/0.
- [x] Shader `Assets/ART/Shaders/Tutorial/PowerSlateGlow.shader` (additive, line/dot, `_Fade`, UnityPerMaterial).
- [x] Hitch: 1 cold run (ChargeTiming 7 s, no slate yet): charge frames all under 12 ms; over 20 ms only the trigger frame (24.4) and the break (25.3).
- [x] Assets via `AgentScripts/BuildSlate.cs` (run with the user OK): 3 TMP fonts, 10 `M_Slate_*` materials, `PowerSlate.prefab`, `PowerSlate_Base/Fire/Earth/Water/Air` (colour = rim colour of each ball skin), wired to the 5 `Ceremony_*`; `SlateHold` 4.9 in W0_Tutorial.
- [x] Screenshots `Recordings/CINE2/` (in 5.3 s, full 7.4 s, out 9.47 s after the trigger; Flashes OFF series 9.25-9.73: screen luma 32.1, 32.0, 31.1, 27.2, 23.7 %, only down). SRP Batcher code 0 (PowerSlateGlow, ElectricArc). GC: our code 0 B; Editor-only 62 B per new counter number inside TMP `SetCharArray` (`#if UNITY_EDITOR` string copy), none in builds. Ceremony saves the wall jump and loads HUB at 20.9 s. Console 0/0.
- [ ] Not done (stopped by the user): cold hitch run WITH the slate in the scene; build check.

## CINE3 World reveal -> title frame -> press start -> dive (2026-12-15)
Checklist (tick as done, resume here):
- [x] Code: `Flow/Title/` (`TitleLayout`, `TitleTrace`, `TitleFrame`, `TitleReveal`, `TitleScreen`), `TitleCard.Reveal` (forwards Show), `HubFadeIn.AnnounceLeave`, `MainMenu` (pulse, enter-hub event, no fade-in option), `Boot` (TitleSceneName HUB + title request). Compiles 0/0.
- [x] Shaders `Assets/ART/Shaders/Title/`: `TitleCommon.hlsl`, `TitleFrame`, `TitleTrace`, `TitleGrid`, `TitleBallGlitch`.
- [x] Builder `AgentScripts/BuildCine3.cs` run with the user OK (2026-12-15; corner "87" = Montserrat SemiBold SDF, the font was added): Cinzel SDF font, `M_Title_*` materials, HUB `TitleScreen` objects (+ restyled copy of the MainMenu pages), W0_Tutorial `TitleReveal` + `CeremonyView_Aerial` + ceremony title values, Boot `TitleSceneName`, build list (MainMenu out).
- [x] Reveal redone as a DRAW-ON (user request 2026-12-15, replaces trace+morph): straight axis-aligned lines from `Flow/RevealAnchor_Start` (-10,-58.5,-1) and `Flow/RevealAnchor_End` (360,38.5,-1), outer frame -> inner frame -> crosshairs/overshoots/ticks -> title. Screenshots `Recordings/CINE3/d1b_leaving, d2_corners, d3_closed, d6_full, d7_title`.
- [x] Title camera (0,3,-52) rot (-3.4,0,0) FOV 30 (`AgentScripts/Cine3TuneHub.cs`), frame look (`Cine3TuneMats.cs`). Aerial view kept (292.49,295.46,-552.74) rot (28,-12,0): the whole route reads in it.
- [x] Tutorial -> HUB -> PRESS START -> dive -> control: measured, camera ends on the gameplay pose (0,4.5,-35) FOV 55, Console 0/0.
- [x] Checks (Editor, 2026-12-15): Boot with save -> title -> Enter -> main page (Continue selected) -> Options: FLASHING EFFECTS toggles OFF and back -> Back -> Continue -> dive -> control at (0,4.51,-35) FOV 55. PRESS START alpha 0.30..1.00 with Flashes ON, 1.00..1.00 with Flashes OFF. GC: the Editor allocates 16.6 KB every frame in plain HUB gameplay too (no title code running); title and dive add nothing on top. True 0 B only measurable in the build (Profiler). Console 0/0. Screenshots `Recordings/CINE3/01..08`, `d1..d7`.
- [ ] In the build (user): tutorial end -> HUB without a visible cut, Boot with save, Profiler GC Alloc 0 B on title + dive.
- [x] One build: `Builds/CINE3/EKA87.exe` (2026-12-15, Succeeded, 0 errors, 153 MB, 40 scenes). STOPPED for the user.

**How it works**
- Tutorial: the ceremony's Title step travels (4 s) to `CeremonyView_Aerial`; `TitleCard.Show` forwards to `TitleReveal` (`Flow/Title`), which loads HUB in the background from the start of the pull-back, freezes the last image, draws the frame ON from the 2 anchors (Speed 1500 canvas units/s, StepDelay 0.15 s, HeadGlow 1.5, HeadSize 10: all in its Inspector). The HUB is activated when the outer frame closes, under the frozen image; the line clock waits for the HUB (hitch hidden), then the frozen image and the lead-in lines fade while the inner frame draws. The lines copy width/glow/colours from `M_Title_Frame`, so the HUB frame takes over with a 0.15 s cross-fade. `TitleHoldTime` is long only as a fallback (LevelManager loads HUB if the reveal fails).
- HUB: `TitleScreen` runs only when asked (`TitleScreen.RequestTitle`, from Boot or the reveal; `TestInEditor` to try it with Play). Own Cinemachine camera (`TitleCamera`), ball hidden (scale 0) and input locked, `MainMenu` copy inside the frame. Dive = the title camera moves to the gameplay camera's own pose, then a cut to it (same pose).
- Frame geometry lives in ONE material (`M_Title_Frame`: centre, half size, inset in screen heights) read by both scenes, so the lines of the reveal land exactly on the frame of the HUB.

**Decisions**
- Corner "87" uses Montserrat SemiBold SDF (font added by the user before the builder ran).
- The TitleCamera copies the gameplay camera OutputChannel (the brain listens to Channel01 only).
- `PowerUnlockCeremony.cs` (outside the allowed folders) is not changed: only scene values of the ceremony.

## POLISH1 Video intro, no skip, small chunks, dark ball (started 2026-12-18)
Agent tools: `AgentScripts/P1_*.cs` (P1_Play = rehearsal with temporary values, P1_Apply = writes the final values). Screenshots: `Recordings/POLISH1/`.

- [x] Code: `IntroSequence` (black + no bloom also with the video, fade without the dark dip, pause menu locked when `AllowSkip` is off), `IntroCube` + shader (small chunks), `Ball_Broken` (`_RimCover`, default 0)
- [x] Rehearsal in Play mode (values not saved): video -> cube centre 0.08 px off, 5 px more than 1 px off, no non-black frame before the video
- [x] `INTRO.unity` is out of the build list (was already removed in commit 0d29767)
- [x] User OK, then `P1_Apply.Run` (scene, two ball materials, render texture)
- [x] Checked with the saved values: chunks, ball on the pad and in the well, ceremony, 0 bytes in IntroCube.Update, SRP Batcher code 0
- [x] Video run frame by frame with the saved values (`frames_saved_values.csv`): Boot -> video -> cube, every frame is black, video or cube; no flash
- [x] One build: `Builds/POLISH1/EKA87.exe` (2026-12-18, Succeeded, 0 errors, 1 old warning). The first try failed on `GlideSailBuilder.cs` (Editor code without guard): `#if UNITY_EDITOR` added with the user OK. STOPPED for the user.

**Found**
- `IntroVideo` used `Assets/Video/INTRO_LOGO.mp4` (old file), not the replaced `Assets/Cinematics/INTRO_LOGO.mp4`.
- `IntroVideo/Video`: the Aspect Ratio Fitter was saved at 1000 (should be 1.7778): the video was a line 2 pixels high.
- `IntroRenderTexture` is 256 x 256: the old `INTRO.unity` really is low resolution. The tutorial does not use it: its video texture is 1920 x 1080, bilinear, no mipmaps.
- The Editor Game view was 1527 x 859: the picture is scaled there, not 1:1.
- "Already seen" rule: the intro plays once per launch of the game (a static flag, not saved). Loading the tutorial again in the same session shows the pieces on the floor. Not changed.
- Unity pauses every VideoPlayer while the Editor window is in the background (tested with a bare player too): keep Unity in front to see the video.
- Spark ball: `_ElectricColor` (1.5, 1.1, 0.25) = half, `_RimStrength` 2.2 (was 0.8) keeps the gold on the rim; `_GlassAlpha` 0.08, `_RimPower` 7, `_RimCover` 0.9, `_CoreStrength` 0.1. Aether: the same with `_RimStrength` 1.4.
- `Assets/Video/INTRO_LOGO.mp4` (old copy) is no longer used by any scene. Kept.

## POLISH2 Callout prompts, PRESS START keys, fade through black (started 2026-12-18)
Agent tools: `AgentScripts/P2_*.cs` (`P2_Callout.Run` / `P2_Title.Run` = Play mode rehearsals, nothing saved; `P2_Callout.Apply` / `ApplyHub` = write the prefab and the scenes). Screenshots: `Recordings/POLISH2/`.

- [x] Code: `CalloutPrompt` + shader `CalloutLine`, `HesitationHint` (Callout slots), `ButtonPrompt.SetDevice`, `MainMenu` (Start Action), `TitleReveal` (End Mode, 3 times), `TitleScreen.ShowComplete`. Compiles 0/0
- [x] Callout rehearsal (not saved): 3 hints, gamepad + keyboard, 5 screen edges, hides for good after the pass, 0 bytes in LateUpdate
- [x] Font: real `[` `]` glyphs added to `ShareTechMono_SDF.asset` (it was a Static atlas of 74 characters without them). No shader brackets
- [x] Title rehearsal: fade through black, PRESS START keys
- [x] User OK (2026-12-18), then `P2_Font.Apply`, `P2_Callout.Apply`, `P2_Callout.ApplyHub`
- [x] One check with the saved values, screenshots `Recordings/POLISH2/final_*`
- [ ] User test in Play mode, with the real ceremony and a real gamepad
- [ ] Build `Builds/POLISH2/`: skipped for now (user, 2026-12-18)

**How it works**
- One `Flow/CalloutPrompt` (prefab) is shared by the 3 `HesitationHint`. Filled `Callout` slot = callout, empty = the old sign. Timing of the hints unchanged.
- `MainMenu.StartAction` (Gameplay/PauseGame) = the only way out of PRESS START. Empty = any button, as before. The text follows the last device: PRESS START / PRESS ESC; with a pad plugged in and nothing touched yet: PRESS START.
- `TitleReveal.EndMode` FadeToBlack: the frame goes to black with the picture and the lines; the HUB is activated behind the black; the whole title fades in as one picture, without the neon light-up (Boot keeps the light-up).

**Measured (Editor, saved values, virtual devices)**
- Label 32 units high in all, font size 28. 0 bytes in 200 `CalloutPrompt.LateUpdate` and 200 `MainMenu.Update`. Label on screen at 5 edges, 126 units from the middle of the ball.
- 116 keys, 15 pad buttons / triggers and 2 mouse buttons do nothing; only Esc and Start open it. On the menu pages Esc still means "back".
- Black: brightest pixel 0/255, about 1.3 s in the Editor instead of 0.3 (it waits for the HUB to load; screenshots slow it too).

**Found**
- The HUB has no pause menu (no `PauseMenu`, no `CabinetMenu`), so Esc / Start clash with nothing on the title. If a `CabinetMenu` is added to the HUB, `TitleScreen` must switch it off during the title: it opens on the same buttons.
- Binding clash (not changed): gamepad West = Dash and Attack. GroudPound is on East.
- Saving HUB also wrote default values of newer script fields (music settings) into the scene.

## POLISH3 Title over the tutorial world, HUB only after Start (started 2026-12-18)
Agent tools: `AgentScripts/P3_*.cs` (`P3_Build.Fresh` = builds the title in the open scene, never saves; `P3_Rehearse` = Play mode rehearsals). Screenshots and frame lists: `Recordings/POLISH3/`.

- [x] Code (user OK 2026-12-18): `TitleReveal` (End Mode TitleOverWorld), `TitleScreen.ShowComplete` (straight to the dive), `TitleFrame.SetEmphasis` + shader `_DetailAlpha`, `MainMenu` (PRESS START keeps pulsing while the HUB loads). Compiles 0/0
- [x] Rehearsal, Flashes OFF, every frame around Start read: no black frame, the name does not move
- [x] Rehearsal, Flashes ON, the real ceremony from its trigger: the title stays after the old exit timer, the HUB opens after Start
- [x] User OK (2026-12-18), World Dim 0.4, `W0_Tutorial.unity` saved (`P3_Build.BuildAndSave`)
- [x] One check with the saved values: real ceremony, Flashes OFF (`Recordings/POLISH3/final_flashes_off_*`)
- [ ] Build: not asked

**How it works**
- The world stays live: a black layer (`TitleReveal/Dim`) under the lines dims it, so motes and arcs are dimmed too. `TitleReveal/Title` and `TitleReveal/PressStart` are copies of the HUB objects.
- Frame closed: the reveal stops the ceremony (its timer would turn the screen white and load the HUB) and the cabinet menu (same Esc / Start).
- Start: the picture is frozen with the title in it, the HUB is activated under it, shows the same frame and name, then the frozen picture dissolves.

**Measured (Editor, 1280 x 720)**
- Worst frame at the hand-over 951 ms (rehearsal) and 2240 ms (saved scene), under the frozen picture (nothing moves). During the dissolve: 10.6 ms at most. 0 bytes in 200 `TitleReveal.Update` and 200 `MainMenu.Update`.

**Found**
- Opening HUB.unity logs a missing prefab: `HubDark` (guid 084ba300db214cd4eabe8f855426f16f). It was there before this task. Not changed.
