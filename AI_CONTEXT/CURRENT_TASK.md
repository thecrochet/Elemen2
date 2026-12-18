# CURRENT_TASK: Power Card style pass (Ion Surge) + Thermal Burst (Fire) card

Mode: build

One chat for this task, in TWO PHASES with a stop between them. Never leave the Editor in Play mode.
The Power Card system already exists and the user has wired part of it by hand: before each step, CHECK what is already done. Keep it, don't rebuild.
Checklist file: `AI_CONTEXT/POWERCARD_CHECKLIST.md` (create it at the start, tick items as they finish).

Docs to read: AI_CONTEXT/CODING_RULES.md, and only the "UI cards" section of AI_CONTEXT/ARCHITECTURE.md.

Analysis budget for this task: about 20 project lookups (it is a visual task with several style references). The references are listed below, so you don't need to search for them.

## Goal
The user's verdict on the first build: **the fonts look weird, the ball is a flat bright yellow sphere instead of the base skin, the left side doesn't look like a secret blueprint, the card doesn't match our grid menus, and the texts are in the wrong places.**
1. Phase 1: restyle the Ion Surge card (tutorial Base gate) to match `AI_CONTEXT/refs/powercard_ion_ref.webp`.
2. Phase 2 (only after the user approves Phase 1): make the Thermal Burst (Fire) card from `AI_CONTEXT/refs/powercard_fire_ref.webp`.
The images set the LOOK. Their texts are not final: use the texts below.

## Files you may touch
- `Assets/Scripts/UI/PowerCard/` (all files: PowerCard, PowerCardData, PowerCardRow, PowerCardSave, PowerDiagramRig, DiagramArc, DiagramSpinner, DiagramCrosshair, PowerCardBuilder). New scripts go here too.
- `Assets/Prefabs/UI/PowerCard/` (PowerCard.prefab, Rig_IonSurge.prefab, new Rig_ThermalBurst.prefab, RT_PowerDiagram, Art/)
- `Assets/Data/PowerCards/` (PowerCard_IonSurge.asset, new PowerCard_ThermalBurst.asset)
- New shaders: `Assets/ART/Shaders/UI/PowerCardGrid.shader`, `Assets/ART/Shaders/Ball/Ball_BaseSpark_Diagram.shader`, `Assets/ART/Shaders/Ball/Ball_Fire_Diagram.shader`
- New materials: `Assets/ART/Materials/UI/M_UI_PowerCardGrid*.mat`, `Assets/ART/Materials/Ball/M_PC_Ball_*.mat`
- Scenes (instance values only): `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity`, and for Phase 2 `Assets/Scenes/Levels/World1_Fire/test.unity` (put a Fire ElementGate there for the test)
- TMP font assets (the user's Archivo Black / Rajdhani / Share Tech Mono): **ONLY with the user's OK** (step 1.1)
- New: `AI_CONTEXT/POWERCARD_CHECKLIST.md`
Read only (never edit): `Ball_BaseSpark.shader`, `Ball_Fire.shader`, `M_Ball_BaseSpark.mat`, `M_Ball_Fire.mat`, `AlertGrid.shader`, `SystemAlertCard.cs`, `CabinetMenu.cs`, `TitleGrid.shader`, `TitleScreen.cs`, `InputSystem_Player.inputactions`, `ElementGate.cs`, `LevelManager.cs`.

## Style references (read these, don't search for others)
- Arcade cabinet menu: `Assets/Scripts/UI/CabinetMenu.cs` (terminal colours TextColor (0.35, 0.95, 1), ScreenColor (0.01, 0.04, 0.09, 0.97)).
- Tutorial title screen: `Assets/ART/Shaders/Title/TitleGrid.shader`, `M_Title_Grid.mat`, `Assets/Scripts/Flow/Title/TitleScreen.cs`.
- Staying animated while frozen, and drawing glow without bloom: `Assets/ART/Shaders/UI/AlertGrid.shader` + `SystemAlertCard.cs`.

## Rules for this task
- Inspector first: texts, colours, sizes, rig positions and timings are fields or material properties, never code constants.
- Builders: dialog first, only touch their own root, safe to run again.
- The diagram camera renders only while the card is open. Zero allocations per frame.
- Keep the gameplay rules: once per save file per power, game + level clock frozen, Jump closes after SkipAfter, unfreeze in LateUpdate.

---------------------------------------------------------------------------------------------------
## PHASE 1: Ion Surge

### 1.0 Inventory (report it, then continue)
Open W0_Tutorial. List what is linked / empty on PowerCard, Rig_IonSurge and PowerCard_IonSurge (short), and the Console errors/warnings from the PowerCard files.

### 1.1 Fonts: diagnose first
Find out why they look wrong: wrong asset matched by the builder? LiberationSans fallback? bad SDF atlas or padding? bevel/glow too strong? Report the cause.
Targets:
- Title: **Archivo Black**, caps, characterSpacing -1..0, face #FFF8D6, bevel + outer glow #FFE97A ~60 %.
- Subtitle and body: **Rajdhani SemiBold**, caps. `// NEW POWER` spacing 20 and about 70 % of the title size; body labels spacing 12; hint words spacing 8.
- Tiny labels: **Share Tech Mono**, caps (the note is sentence case), spacing 6..10, cyan #8FE3FF at 85 %; the charge % uses the accent colour.
If a font asset must be regenerated (SDF, padding big enough for bevel + glow, ASCII + `/ — → % ©`): ASK the user first.

### 1.2 Layout (1920 x 1080 canvas, match the reference)
- Header: `LAB // ARCADE_02` top-left with a small square bullet; `FILE: PW-01 / UNSTABLE` top-right. Title + subtitle centred on one line; a long rule under them with a centre diamond and end ticks.
- Left half: `FIG.01 — POWER DIAGRAM` (underlined); the diagram fills the left half **with no visible box** (drawn on the card, not a window); `SCALE 1:1` with a small ruler.
- A thin vertical divider.
- Right half: panel title (underlined), the status panel (charge row: % right-aligned, bar under it; then rows with a left icon, a right pill and thin separators), then the NOTE box.
- Bottom: a rule with ticks; a centred hint box with bracket corners; a small `CONTROL HINT` label left of it on a leader line; footer `NEON ARCADE LAB — EXPERIMENTAL DIVISION` left and `© LAB SYSTEM v2.4 // STABLE` right; 3 page dots in the middle. The blinking "JUMP TO CONTINUE" must stay: your choice where, as long as it reads well.
- Outer frame: thin cyan border, bright L corners, small `+` registration marks.

### 1.3 Background = our grid menus
New UI shader `PowerCardGrid` + material, in the family of the cabinet screen and the title grid: dark navy, faint cyan major/minor grid, subtle scanlines/flicker, vignette, glow drawn in the shader. PowerCard sends it an unscaled clock (like SystemAlertCard → AlertGrid). Colours, opacity and spacing are material properties.

### 1.4 Left diagram = secret blueprint (rework Rig_IonSurge)
- **All thin cyan line art** (wire edges, dashed construction lines, dimension ticks, scattered `+` marks, faint grid) **except the ball and the main trajectory**, which use the power's colour.
- **Ball = the base skin**: a diagram copy of `Ball_BaseSpark` (it uses `_Time`, which stops while frozen) driven by an unscaled time sent from the rig → `M_PC_Ball_Base`. No flat yellow sphere.
- Rings: thin, partly dashed, with ticks; `JUMP` and `CHARGE` labels on leader lines (rings turn, labels stay upright).
- Wall: wireframe blueprint block (edges + inner hatching + height ticks); `WALL CONTACT` (leader line) and a vertical `WALL // SURFACE`.
- Arcs: 3 dashed + 1 solid, with arrowheads, drawn in sequence (DiagramArc). A scanning crosshair (DiagramCrosshair).
- Optional, if cheap: sparks on the ball (particles with useUnscaledTime).
- No visible rectangle around the render: the camera background is transparent or the same as the card.

### 1.5 New data fields (defaults keep Ion working)
On `PowerCardData`: `StatusTitle` (default `DATA // STATUS`), `TitleMaterial` override (empty = the PowerCard's material), and footer texts if you move them into data.
Ion Surge data: `ION SURGE` / `// NEW POWER` / `NEUTRON CHARGE`, Fixed Charge 50; rows `E-SHELL` / `UNSTABLE` (warning) and `SURFACE ADHESION` / `ON`; note `Maintains charge on conductive surfaces.`; hint `HOLD [→] + [Jump] JUMP ON WALL`; accent #FFD966.

### 1.6 Check and STOP
Compile (0 new errors / warnings). Play W0_Tutorial with PowerCard > Always Show ON, cross the Base gate, screenshot the card next to the reference, exit Play mode, set Always Show back OFF.
Report, write "Phase 1 done - waiting for user approval" in the checklist, and wait until the user says "Phase 2".

---------------------------------------------------------------------------------------------------
## PHASE 2: Thermal Burst (Fire), after approval

### 2.1 Data `PowerCard_ThermalBurst.asset`
| Field | Value |
|---|---|
| Element | Fire |
| Title / Subtitle | `THERMAL BURST` / `// NEW POWER` |
| StatusTitle | `WALL // BREACH` |
| ChargeLabel | `COMBUSTION CHARGE` |
| UseFixedCharge | OFF (LevelManager rule: level 1 of a world → MinCharge 10 %) |
| Status rows | `CORE IGNITED` / `UNSTABLE` (warning). Nothing else: no meltdown, no weakness. |
| Note | `Creates openings through weakened walls.` |
| Hint | (None) `PRESS` → (Dash) `DASH` = PRESS [X] DASH. The key text comes from the Dash binding (keyboard X, gamepad X/West). |
| Accent | fire orange (about #FF7A2E); the bar can go orange → yellow if cheap |
| TitleMaterial | new `M_PC_Title_Fire` (warm face, orange glow) |
The frame, grid and labels stay cyan, like the reference.
Input check: read `InputSystem_Player.inputactions` and report whether gamepad West is now on both Dash and GroudPound. Do NOT change bindings.

### 2.2 Rig `Rig_ThermalBurst.prefab` (start from the approved Ion rig)
- Ball on the left with the Fire skin look (diagram copy of `Ball_Fire`, same unscaled-time method), fiery rings, label `BALL // IGNITION CORE`.
- Almost straight dash lines (DiagramArc Height ≈ 0, small spread): 2 dashed + 1 solid with a `DASH` label. They go THROUGH the wall and continue on the other side with arrowheads.
- Wall: a blueprint wireframe shaped like the breakable `DashWall` (`Assets/Prefabs/Level/Interactables/`, never the Platforms copy). Labels `WALL // BREACH` on top (with a leader line) and vertical.
- A looping breach burst where the solid line hits the wall: sparks, embers and a crack flash, on unscaled time, in sync with the solid arc's draw.

### 2.3 Wire and test
Add the data to PowerCard > Cards (the prefab). In `test.unity`: make sure it has the PowerCard prefab, set LevelManager > Level Number In World = 1, place a Fire ElementGate on the path. Play with Always Show ON, screenshot, exit Play mode, set Always Show OFF. Save.

## Done when
Both cards match their references in look and layout, Ion keeps all its rules, Thermal Burst shows 10 % in test.unity, 0 new errors / warnings, Editor not in Play mode.

## Report (each phase, AGENTS.md format)
1. Files changed (`git status` first). 2. How to verify. 3. Inspector slots the user must wire by hand. 4. Assumptions; the font diagnosis; the input check; anything surprising.