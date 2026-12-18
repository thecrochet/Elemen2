# POWERCARD_STYLE_TASK — Power Card style pass (Ion Surge), then Thermal Burst (Fire)

You are Claude Code working in the local EKA-87 / Elemento Unity project (Unity 6, URP 17.3, New Input System, TMP from ugui 2.0).
Follow `AI_CONTEXT/CODING_RULES.md` and `AGENTS.md`. Use Unity Pipeline (if connected) to open scenes, enter Play mode and take screenshots.

## 0. Before you touch anything
1. The Power Card system already exists locally and the user has **already done part of the wiring by hand**. Read the current state first, do not rebuild from scratch:
   - Scripts: `Assets/Scripts/UI/PowerCard/` → `PowerCard.cs`, `PowerCardData.cs`, `PowerCardRow.cs`, `PowerCardSave.cs`, `PowerDiagramRig.cs`, `DiagramArc.cs`, `DiagramSpinner.cs`, `DiagramCrosshair.cs`, `PowerCardBuilder.cs` (Editor).
   - Hooks: `ElementGate.NewPowerCrossed` (static event) and `LevelManager.LevelNumberInWorld` / `LevelsInWorld`.
   - Assets: `Assets/Prefabs/UI/PowerCard/` (PowerCard.prefab, Rig_IonSurge.prefab, RT_PowerDiagram, Art/), `Assets/Data/PowerCards/PowerCard_IonSurge.asset`.
   - Open the tutorial scene, list what is linked/unlinked on the PowerCard, the rig and the data asset, and **report it to the user before changing anything**.
2. Reference images: `AI_CONTEXT/refs/powercard_ion_ref.webp` (Ion Surge) and `AI_CONTEXT/refs/powercard_fire_ref.webp` (Pyro Dash mockup used for Thermal Burst). Look at them. They are the target look; texts on them are NOT the final texts (see below).
3. Style references already in the project (match their family, reuse their ideas):
   - **Arcade cabinet menu**: `Assets/Scripts/UI/CabinetMenu.cs` (+ its builder): terminal colours `TextColor (0.35, 0.95, 1)`, `ScreenColor (0.01, 0.04, 0.09, 0.97)`.
   - **Tutorial title screen**: `Assets/ART/Shaders/Title/TitleGrid.shader`, `M_Title_Grid.mat`, `Assets/Scripts/Flow/Title/TitleScreen.cs`.
   - **How a UI shader stays alive while the game is frozen**: `Assets/ART/Shaders/UI/AlertGrid.shader` + `SystemAlertCard.cs` (own clock sent as material values, because `_Time` stops at `Time.timeScale = 0`, and NO bloom on overlay canvases, so glows are drawn in the shader).

## Rules
- Builders/tools: list what they will create and **ask first**. Never overwrite user-made assets without asking.
- Everything the user may want to tweak must be an Inspector field or a material property, not a code constant (texts, colours, sizes, positions in the rig, timings).
- Zero allocations per frame. The diagram camera renders ONLY while the card is open.
- Never edit the game's ball shaders/materials for the card. Make diagram copies.
- Hand-written HLSL for URP, SRP Batcher compatible (CODING_RULES). No Shader Graph.
- Keep the game rules intact: card shows once per save file per power, game + level clock frozen, Jump closes after `SkipAfter`, unfreeze in LateUpdate.
- When done with each phase: compile with zero errors/warnings from these files, Play-test, take screenshots, compare to the reference, then stop and show the user.

---

## PHASE 1 — Ion Surge style pass (base electricity, tutorial Base gate)

The user's feedback on the first build: **fonts look weird, the ball is a flat bright yellow sphere instead of the base skin, the left side does not look like a secret blueprint, it does not look like our grid menus, texts are misplaced.**

### 1.1 Fonts
- Find out why they look wrong (wrong asset matched by the builder? LiberationSans fallback? bad SDF atlas? bevel/glow material too strong?). Report the cause.
- Targets:
  - Title: **Archivo Black**, all caps, tracking -10..0 (TMP characterSpacing -1..0). Face #FFF8D6, bevel + outer glow #FFE97A ~60 %. Element tint comes from the data (see 1.5).
  - Subtitle and body: **Rajdhani SemiBold**, all caps. `// NEW POWER` tracking +200 (TMP 20), about 70 % of the title size. Body labels (NEUTRON CHARGE…) tracking +120 (TMP 12). Hint words tracking +80 (TMP 8).
  - Tiny labels: **Share Tech Mono**, caps for labels, sentence case for the note, tracking +60..+100 (TMP 6..10), cyan #8FE3FF at 85 %; charge numbers use the accent colour.
- If a TMP font asset needs regenerating (SDF, padding high enough for bevel + glow, ASCII + `/ — → % ©`), tell the user and do it only with their OK.

### 1.2 Layout (match the reference, 1920x1080 canvas)
Place every element like the reference image:
- Header: `LAB // ARCADE_02` top-left with a small square bullet; `FILE: PW-01 / UNSTABLE` top-right. Title + subtitle centred on one line, a long rule under it with a centre diamond tick and small end ticks.
- Left half: `FIG.01 — POWER DIAGRAM` (underlined), the diagram filling the left half **with no visible box border** (it should feel drawn on the card, not pasted in a window), `SCALE 1:1` with a ruler under the diagram.
- Thin vertical divider between halves.
- Right half: panel title (`DATA // STATUS`, underlined), status panel (charge row with % right-aligned and bar under it, then rows with a left icon and right pill badge, thin separators between rows), then the NOTE box.
- Bottom: rule with ticks, centred hint box with bracket corners, small `CONTROL HINT` label left of it with a leader line, footer `NEON ARCADE LAB — EXPERIMENTAL DIVISION` left, `© LAB SYSTEM v2.4 // STABLE` right, three page dots in the centre. The "JUMP TO CONTINUE" prompt must still exist (blinking, after SkipAfter); place it where it reads well (e.g. right footer swaps to it, or under the hint box). Ask the user if unsure.
- Outer frame: thin cyan border, bright L corners, small `+` registration marks, faint large grid behind the whole card like the cabinet menu / title screen.

### 1.3 Card background = our grid menus
Make a UI shader `Assets/ART/Shaders/UI/PowerCardGrid.shader` (+ `M_UI_PowerCardGrid.mat`) in the same family as AlertGrid / TitleGrid / the cabinet screen: dark navy screen colour, faint cyan grid (major + minor lines), subtle scanlines/flicker, vignette, corner brackets and tick rulers can be drawn by the shader or by UI images (your choice, explain it). Drive it with its own clock from `PowerCard` (unscaled), like SystemAlertCard drives AlertGrid. Colours/opacity/line spacing as material properties.

### 1.4 Left diagram = secret blueprint
Rework `Rig_IonSurge` so it reads like a classified engineering blueprint:
- **Everything is thin cyan line art** (wire edges, construction/dashed lines, dimension ticks, small `+` crosshair marks scattered, a faint grid) **except the ball and the main trajectory**, which use the power's colour.
- **Ball = the base skin**: use the look of `Assets/ART/Materials/Ball/M_Ball_BaseSpark.mat` (shader `Ball_BaseSpark`). That shader uses `_Time`, which stops while the game is frozen → make a diagram copy (e.g. `Ball_BaseSpark_Diagram` + `M_PC_Ball_Base`) driven by an unscaled time property sent by the rig. No flat yellow sphere.
- Rings around the ball: thin, partly dashed, with tick marks, `JUMP` and `CHARGE` labels on leader lines (rotating, labels stay upright).
- Wall: wireframe blueprint block (edges + inner hatch/grid lines, height ticks), labels `WALL CONTACT` (with leader) and vertical `WALL // SURFACE`.
- Arcs: 3 dashed + 1 solid with arrowheads, drawn in sequence (already `DiagramArc`). Crosshair scanning (already `DiagramCrosshair`).
- Optional, if cheap: electric sparks on the ball (particles with `useUnscaledTime = true`, or in the shader).
- Make the rig camera background transparent or matching the card background so there is no visible rectangle.

### 1.5 Data needs (add fields, keep the existing ones)
Add to `PowerCardData` (defaults = current behaviour, so Ion keeps working):
- `StatusTitle` (default `DATA // STATUS`).
- `TitleMaterial` override (empty = the PowerCard's default title material) so Fire can glow orange.
- `FooterLeft` / `FooterRight` texts if you move them into data.
Ion Surge data stays: Title `ION SURGE`, `// NEW POWER`, `NEUTRON CHARGE` fixed 50 %, rows `E-SHELL / UNSTABLE` (warning) and `SURFACE ADHESION / ON`, note `Maintains charge on conductive surfaces.`, hint `HOLD [→] + [Jump] JUMP ON WALL`, accent #FFD966.

**STOP after Phase 1: screenshots + short report to the user. Do Phase 2 only when the user approves the Ion look.**

---

## PHASE 2 — Thermal Burst (Fire), after approval

Duplicate the approved Ion setup, keep all fields, use `powercard_fire_ref.webp` as the visual target.

### Data: `Assets/Data/PowerCards/PowerCard_ThermalBurst.asset`
- Element: **Fire**
- Title `THERMAL BURST`, Subtitle `// NEW POWER`
- StatusTitle `WALL // BREACH`
- ChargeLabel `COMBUSTION CHARGE`, **UseFixedCharge OFF** (formula from LevelManager; level 1 of a world → MinCharge 10 %)
- Status rows: `CORE IGNITED` / `UNSTABLE` (warning colour). No meltdown row, no weakness line.
- Note: `Creates openings through weakened walls.`
- Hint: `(None) PRESS` → `(Dash key) DASH` = **PRESS [X] DASH**. Key text is read from the Dash binding: keyboard X, gamepad X (the user just moved gamepad Dash to West). **Check `InputSystem_Player.inputactions` for a clash on gamepad West (Ground Pound used West before) and report it to the user; don't change bindings yourself.**
- Accent: fire orange (around #FF7A2E, charge bar gradient orange→yellow if cheap), title material variant `M_PC_Title_Fire` (warm face, orange glow).
- Card frame, grid, labels stay cyan like the reference.

### Rig: `Rig_ThermalBurst.prefab`
- Ball on the left with the **Fire skin** look (diagram copy driven by unscaled time, same method as 1.4), fiery rings, label `BALL // IGNITION CORE`.
- Mostly straight dash lines (`DiagramArc.Height ≈ 0`, small spread): 2 dashed + 1 solid with `DASH` label, going **through** a blueprint wall and continuing on the other side with arrowheads.
- Wall: blueprint wireframe of the breakable wall prop used in levels (find the Fire-dash breakable block / DashWall prefab), labels `WALL // BREACH` (top, with leader) and vertical `WALL // BREACH`.
- Looping **breach burst** where the line hits the wall: sparks/embers and a crack flash, unscaled time (ParticleSystem `useUnscaledTime`), synced with the solid arc's draw.
- Add the data to `PowerCard > Cards`. Test with **Always Show** on a level with a Fire gate (set that level's `LevelNumberInWorld`), screenshot, compare, report.

## Report format (each phase)
1. What was wrong and why (fonts especially).
2. Files created / changed (path list).
3. Screenshots vs reference.
4. Anything you need the user to decide.
