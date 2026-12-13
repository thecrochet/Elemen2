# Tutorial Plan & Progress — 00 "The Void" (`W0_Tutorial.unity`)

Source brief: `AI_CONTEXT/TUTORIAL_BRIEF.md`

## Step Checklist (T1 – T4)
- [x] **T1 — BLOCKOUT** (Antigravity, `level`): Created `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity` from `LEVEL_TEMPLATE.unity` (7 root containers), built exact Section 4 grey layout, placed `ElementGate_Base`, `PowerUnlockCeremony` (`Power = None`, `GoldHalo` inactive), `End_Portal` + `LevelExitSequence`, 4 camera zones, 3 inactive signs, `TitleCard_Anchor`; added scene to Build Settings (index 45); verified in Play Mode and ran validator (0 errors, 0 warnings).
- [ ] **T2a — CORE SYSTEMS** (Claude Code, `build`):
  - [ ] 5.1 Wall jump from base gate (`ElementGate.GrantsWallJump`, `CC_ELEMENTO` `runElectricity`)
  - [ ] 5.2 Darkness and light (`NeonGrid.shader` tutorial light model, `TutorialLightDirector`, master prop material group property)
  - [ ] 5.3 Hesitation prompts (`HesitationHint` driving the 3 inactive `TutorialSign`s; HUD toggle off in tutorial scene)
- [ ] **T2b — INTRO, CELEBRATION, TITLE & MUSIC** (Claude Code, `build`):
  - [ ] 5.4 Intro v2 (`INTRO_LOGO.mp4` -> isometric 3D cube pixel-match -> dolly zoom -> shatter with persistent shards)
  - [ ] 5.5 Celebration v2 (extended `PowerUnlockCeremony` charge phase + power profiles + `OnClimax`)
  - [ ] 5.6 World-space title card "EKA-87" at `TitleCard_Anchor` + white flash -> `HUB` fade-in
  - [ ] 5.7 Reactive music (`ElementoMusicEngine` per-layer hit events, `MusicFlash`, cross-scene persistence) + write `CURRENT_TASK_T3.md`
- [ ] **T3 — DRESSING & WIRING** (Antigravity, `level`): Background/midground/foreground props (cold grey tutorial palette), `BG_DistantGuideFrame`, `BG_DataGrid_FloorPlane_B`, music layer triggers, hub fade-in component in `HUB.unity`.
- [ ] **T4 — AUDIT & PERF** (Claude Code, `audit`): Review against brief, Profiler check (0 GC/frame, Batches/SetPass), fix list.

---

## T1 Layout & Placement Decisions
- **7 Root Containers:** Kept `LevelCore`, added `Environment`, `Interactables`, `Hazards`, `Collectibles`, `Checkpoints`, `Flow`. Moved `StartPortal` and `End_Portal` under `Flow`. Removed unused inactive template roots (`LevelFrame_40x14`, `ControlPrompt`). No `KillPit` objects existed in the template.
- **Manager & Player Settings:**
  - `RespawnManager.KillY = -40`
  - `LevelManager.NextSceneName = "HUB"`
  - `Player` at `(0, 1, 0)` (lands on `A_IntroPad` top Y = 0), `StartPortal` at `(0, 0, 0)`
  - `CC_ELEMENTO.StartingPower = Aether`, `CheatElectricity = false`
  - `DebugOverlay.StartVisible = false`
- **NeonBlock CellSize & Whole-Number Sizing (zero root scaling):**
  - `Ground_20x1`, `Ceiling_20x1`, `Wall_1x12` have `CellSize = 1`, `Anchor = TopLeft`.
  - `Ledge_8x1` has `CellSize = 0.5`, `Anchor = TopLeft` — used for all `.5` dimensions (`E3_Tower_AboveCrawl` height 11.5 -> `24x23x4`, `E3_Tower_AboveGateRoom` height 8.5 -> `20x17x4`, `F2_CatchFloor` width 5.5 -> `11x4x4`, `G1_FinaleFloor` width 52.5 -> `105x12x4`).
  - `Slope_45` (`NeonShapeMesh`, Wedge origin at bottom-center) sized with `WedgeSize = (3, 3, 2)` at `(151.5, -3, 0)` for B4 and `(251.5, -1.5, 0)` for B7, with solid base blocks underneath so no underside gaps show.
  - Added `Boundary_Left` (`X: -11..-10`) and `Boundary_Right` (`X: 600..601`) walls so the ball cannot roll off the ends of the level.
- **Right Tower / Crawl Tunnel / Gate Room (E3–E5 + F1):** Decomposed into 5 flush, non-overlapping solid blocks (`E4_E5_TunnelGateFloor`, `E3_Tower_AboveCrawl`, `E3_Tower_AboveGateRoom`, `E5_GateRoom_BackWall`, `F1_RunUpPlatform`) giving exact crawl clearance (`Y: -3..-1.5`), gate room (`X: 506..516`, `Y: -3..+1.5`), and continuous top run-up (`X: 494..540`, `Y: +10`).
- **Interactables & Finale:**
  - `ElementGate_Base` placed at `(511, -1.4, 0)` (bottom at Y = -3.0 on gate room floor, glow visible through the crawl tunnel from the well floor).
  - `End_Portal` at `(590, 12.3, 0)`; `GoldHalo` (`Prefabs/Unused/GoldHalo`) at `(590, 12.3, -0.2)` switched **OFF**.
  - `PowerUnlockCeremony_Trigger` at `(586, 12.0, 0)` (`BoxCollider` trigger `2.5 x 4.5 x 3.0`), `Power = None`, `PortalRoot = GoldHalo`, `PortalCenter = GoldHalo`, `ExitSequence = End_Portal.LevelExitSequence`.
  - `TitleCard_Anchor` placed at `(590, 45, 20)` for T2b.
- **Camera Zones (first-pass tuning):**
  - `CameraZone_Wide_Start` (`CameraZone_Wide`, dist 40): pos `(25, 6, 0)`, size `(70, 16, 10)` covering A..B1.
  - `CameraZone_Tight_Tunnel` (`CameraZone_Tight`, dist 24): pos `(184, 3, 0)`, size `(62, 8, 10)` covering B5.
  - `CameraZone_Climb_Well` (`CameraZone_Climb`, `ChangeDistance = true`, dist 42, offset Y +3): pos `(503, 6, 0)`, size `(30, 20, 10)` covering E1..E5.
  - `CameraZone_Wide_Finale` (`CameraZone_Wide`, dist 40): pos `(573.75, 16, 0)`, size `(52.5, 20, 10)` covering G1..G2.
- **Tutorial Signs (all inactive for T2a `HesitationHint`):**
  - `TutorialSIgn_Jump` at `(329, 3.0, 0)`
  - `TutorialSign_WallJump` (`TutorialSign`, message `"WALL JUMP"`) at `(492, 0.0, 0)`
  - `TutorialSign_Run` at `(538, 11.5, 0)`

## Accepted Risks (from Brief Section 4)
- **Lesson, not lock:** A skilled player can wall-kick off the vertical face of `F3_ReturnStep` from the `F2_CatchFloor` to reach `G1_FinaleFloor` without doing the running jump. Skips only the lesson; accepted.

## T1 Play Mode Verification (Measured Results)
- **Slopes without jumping:** B4 (`150..153`, `-3 -> 0`) walked to `X=158.03, Y=0.01`; B7 (`250..253`, `-1.5 -> +1.5`) walked to `X=258.05, Y=1.51`.
- **First ledge C1 (+1.5 step):** Walking stopped at `X=329.49` (< 330); jumping landed cleanly on C1 at `(337.47, 3.01)`.
- **Catch floors return up:**
  - C2 (`+1.5`) -> C3 (`+3.0`): landed `(380.35, 3.01)`.
  - D1 (`+1.5`) -> C3 (`+3.0` left): landed `(394.42, 3.01)`.
  - D4 (`+4.5`) -> D5 (`+6.0`): landed `(470.65, 6.01)`.
  - F2 (`+6.0`) -> F3 (`+8.0`) -> F1 (`+10.0`): landed F3 `(540.50, 8.01)` then F1 `(536.97, 10.01)`.
- **D5 (`+6.0`) -> Tower top (`+10.0`):** Full running jump peaked at `MaxY = 9.34` (+3.34 u rise < +4.0 needed) — **cannot be jumped**.
- **Well trap (without wall jump, `ElectricitySave` cleared):** Double jump peaked at `MaxY = 3.47` (below D5 `+6.0` and tower `+10.0`) — **trapped in well**.
- **Crawl tunnel E4 & gate room E5:** Rolled cleanly through `1.5 u` crawl tunnel past `ElementGate_Base` (`X=511`) to `X=514.04, Y=-2.99`.
- **Well climb (`CheatElectricity` ticked, then unticked):** 7 alternating wall jumps climbed shaft cleanly (`MaxY = 10.54`, landed on F1 at `(499.57, 10.01)`). `CheatElectricity` confirmed `false` afterward.
- **Running gap 7.5 (F1 `X=540` -> G1 `X=547.5`, `Y=+10`):**
  - Walking jump: peaked at `X=546.26` at `Y=10` (**6.26 u** reach) — fell onto catch floor F2 at `(547.00, 6.04)`.
  - Running jump: landed on G1 at `(548.93, 10.22)` (**9.42 u** distance) — **clears 7.5 gap**.
- **Ceremony & exit:** Crossing `PowerUnlockCeremony_Trigger` activated `GoldHalo`, completed the level, played exit sequence, and loaded `HUB`.
- **Validator (`Elemento > Validate Current Level`):** `0 errors, 0 warnings. All good.`

## Open Taste Questions (Brief Section 8 — track through T2–T4)
1. **Climax tint (DECIDED):** Cold white-cyan, default `ClimaxTint` ~(0.75, 1.0, 1.15) HDR, tune by eye in T2a.
2. **Base gate light boost (+0.10):** Subtle enough? (Check in T2a.)
3. **Title font:** Needs a serif font file from the user (T2b).
4. **Hesitation timings (8 s, 2 fails):** Tune after first playtests (T2a).
