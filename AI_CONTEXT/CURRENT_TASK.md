# CURRENT_TASK: Power Cards for Earth, Air and Water (+ one extra row on Thermal Burst)

Mode: claude-code-build

For Claude Code. One session = Phase 1 only (AGENTS.md: one phase per session). Phase 2 is a new session. Never leave the Editor in Play mode.
Checklist file: `AI_CONTEXT/POWERCARD_ELEMENTS_CHECKLIST.md` (create it at the start, tick items as they finish).
The Ion Surge and Thermal Burst cards are approved: same system, same look, same rules. Do not restyle them.

Docs to read: AI_CONTEXT/CODING_RULES.md, and only the "UI cards" section of AI_CONTEXT/ARCHITECTURE.md.

Permission: a Claude Code build task. The user allows changes ONLY to the files listed below (confirmed in the chat message that starts the task).
All other AGENTS.md limits stay: no Git writes, no packages, no Project/Quality/Build Settings, never delete or rename existing assets, never leave Play mode on.
Prefabs, data assets, materials and the scene are changed through the Unity Editor (`unity-pipeline`, its `eval` included), never as text.
If you add a builder menu and it opens a dialog, ask the user to click it.

## Approved targets (the user approved these images and texts)
- Look: `AI_CONTEXT/refs/powercard_earth_ref.webp`, `powercard_air_ref.webp`, `powercard_water_ref.webp` (style only, their texts are NOT used).
- Composition + texts: `AI_CONTEXT/refs/PowerCard_3_SeismicDrop.png`, `PowerCard_4_VortexLift.png`, `PowerCard_5_OsmoticShift.png`, `PowerCard_2_ThermalBurst.png`.
  These are static mockups: match their layout, texts and diagram idea, in the approved Ion/Fire style, animated.

## Files you may touch (nothing else)
- Edit: `Assets/Scripts/UI/PowerCard/PowerCardBuilder.cs`, `PowerCard.cs`, `PowerCardData.cs`, `PowerCardRow.cs`, `PowerDiagramRig.cs`, `DiagramArc.cs`,
  `DiagramBurst.cs`, `DiagramLineArt.cs` (all in `Assets/Scripts/UI/PowerCard/`), only if a step needs it
- New script (if needed): `Assets/Scripts/UI/PowerCard/DiagramPhaseBlend.cs` (Water ice → vapour)
- New shaders: `Assets/ART/Shaders/Ball/Ball_Earth_Diagram.shader`, `Ball_Air_Diagram.shader`, `Ball_Water_Diagram.shader`
- New materials in `Assets/Prefabs/UI/PowerCard/Art/`: `M_PC_Ball_Earth`, `M_PC_Ball_Air`, `M_PC_Ball_Water`, `M_PC_Title_Earth`, `M_PC_Title_Air`,
  `M_PC_Title_Water`, `M_PC_LineEarth`, `M_PC_LineAir`, `M_PC_LineWater`
- New prefabs: `Assets/Prefabs/UI/PowerCard/Rig_SeismicDrop.prefab`, `Rig_VortexLift.prefab`, `Rig_OsmoticShift.prefab`
- Edit prefab: `Assets/Prefabs/UI/PowerCard/PowerCard.prefab` (only its Cards list, and the row label auto-size if 1.1 needs it)
- New data: `Assets/Data/PowerCards/PowerCard_SeismicDrop.asset`, `PowerCard_VortexLift.asset`, `PowerCard_OsmoticShift.asset`
- Edit data: `Assets/Data/PowerCards/PowerCard_ThermalBurst.asset` (the new row only)
- Scene: `Assets/Scenes/Levels/World1_Fire/test.unity` (temporary gates for the tests, instance values)
- New: `AI_CONTEXT/POWERCARD_ELEMENTS_CHECKLIST.md`
Read only: `Ball_Earth/Air/Water.shader` and their `M_Ball_*` materials (copy them, never edit), `CC_ELEMENTO.cs`, `ElementGate.cs`, `LevelManager.cs`, `InputSystem_Player.inputactions`.
If you need any other file, stop and ask.

---------------------------------------------------------------------------------------------------
## PHASE 1: data + rigs

### 1.0 Inventory (report it, then continue)
Is the PowerCard inside the LevelCore prefab, and is there exactly one in `test.unity`? Are `CC_ELEMENTO > GravityFlipAction` and `GlideAction` linked?
(If GlideAction is empty, the Air hint can't read the Glide key: type it in the data instead, keyboard `TAB` / gamepad `LT`.)

### 1.1 Data (texts are final, copy them exactly)
| Field | Seismic Drop | Vortex Lift | Osmotic Shift |
|---|---|---|---|
| Element | Earth | Air | Water |
| Title / Subtitle | `SEISMIC DROP` / `// NEW POWER` | `VORTEX LIFT` / `// NEW POWER` | `OSMOTIC SHIFT` / `// NEW POWER` |
| FileCode | `FILE: PW-03 / UNSTABLE` | `FILE: PW-04 / UNSTABLE` | `FILE: PW-05 / UNSTABLE` |
| StatusTitle | `FLOOR // BREACH` | `DATA // STATUS` | `CEILING // VAPOR` |
| ChargeLabel | `GRAVIMETRIC CHARGE` | `BUOYANCY CHARGE` | `HYDRO CHARGE` |
| UseFixedCharge | OFF | OFF | OFF |
| Row 1 (warning) | `DENSITY COLLAPSE` / `UNSTABLE` | `LAMINAR FLOW` / `UNSTABLE` | `VAPOR CONDENSATION` / `UNSTABLE` |
| Row 2 | `IMPACT SLAM` / `ARMED` | `BERNOULLI EFFECT` / `DEPLOYED` | `PHASE INVERSION` / `ACTIVATED` |
| Note | `Shatters weakened floors from above.` | `Holds lift in open air currents.` | `Turns the world upside down.` |
| Hint parts | (None `PRESS`) (GroundPound `POUND TO BREAK`) | (Jump `DOUBLE JUMP`) (None `+`) (Glide `HOLD TO GLIDE`) | (None `PRESS`) (GravityFlip `FLIP GRAVITY`) |
| Accent (bar gradient) | `#5CFF6A` → `#C8FF7A` | `#E6F6FF` → `#9FE3FF` | `#3FA9FF` → `#8FE3FF` |
| TitleMaterial | `M_PC_Title_Earth` (pale green face, green glow) | `M_PC_Title_Air` (white face, ice-white glow) | `M_PC_Title_Water` (pale blue face, blue glow) |
Key texts come from the real bindings (KNOWN_ISSUES, checked Dec 24: GroudPound = B / Enter, Jump = A / Space, Glide = LT / Tab, Flip = Y / Backspace). If a binding lists another key first (like J for Dash), type the expected key in the data, as for Thermal Burst.

**Thermal Burst:** add row 2 `THERMAL EXPANSION` / `LOADED` (not warning). Nothing else changes on it.

**Long row labels** (`VAPOR CONDENSATION`): the label must never touch its pill. If it would, shrink that label's font a little (Inspector minimum, e.g. auto-size between 24 and 32), never the pill.

### 1.2 Rigs (start from the approved Ion / Thermal rigs: same camera, line art, crosshair, boot order)
Common: blueprint cyan line art, ball + main trajectory in the element colour, ball label on a leader line, scale ruler, scanning crosshair (placed where it covers no label), everything on unscaled time.
Ball looks: diagram copies of the element ball shaders (`Ball_Earth_Diagram`, `Ball_Air_Diagram`, `Ball_Water_Diagram`) driven by the rig's unscaled clock, same method as `Ball_BaseSpark_Diagram`.
- **Rig_SeismicDrop (Earth):** label `BALL // BEDROCK CORE`. The ball arcs up then slams DOWN onto a blueprint floor slab (two slab pieces). On impact: the slab cracks open, a shockwave of green arcs spreads under the floor, debris flies up (reuse `DiagramBurst`, pointed down). Labels `POUND` and `FLOOR // BREACH`. Loop: arc draws, impact burst, short hold, again.
- **Rig_VortexLift (Air):** label `BALL // VORTEX CORE`. Shows the DOUBLE JUMP clearly: dashed first jump to a small ghost ball (`JUMP`), then a solid second jump (`DOUBLE JUMP`), then a long soft glide trail descending right, ending with the ball under a **blueprint glider wing** (crescent wing with ribs and suspension lines, `GLIDE // CANOPY`). Vapour/wind wisps along the glide. Loop in that order.
- **Rig_OsmoticShift (Water):** label `BALL // OSMOTIC CORE`. A blueprint ceiling slab at the top. The ball starts as **ICE** (frosted, faceted, label `ICE`), flies up the solid arc to the ceiling and turns into **VAPOR** on the way (label `VAPOR` at the ceiling): the diagram ball's look blends ice → vapour along the arc (one material property, e.g. `_Phase` 0..1, driven by the arc's progress; a small new script is fine). Dashed construction arcs beside it, a few droplets / ice shards, vapour cloud at the top, label `GRAVITY FLIP`.

### 1.3 Make the assets
Like the Thermal Burst card, a builder menu is the cleanest way (`GameObject > Elemento > UI > Power Card (Earth, Air, Water)`, dialog listing the 3 rigs,
3 data assets, the Thermal row, the new materials and the Cards list; nothing deleted; safe to run again). If it opens a dialog, ask the user to click it.
Compile first: 0 new errors / warnings.

### 1.4 Test and STOP
In `test.unity` place one Earth, one Air and one Water ElementGate on the path (scene objects, after the Fire gate), keep `Use Saved Powers` OFF on the ball there, LevelManager Level Number In World = 1.
Play with PowerCard > Always Show ON. For each gate: the card opens with its texts, 10 %, the diagram animates while frozen, Jump closes it without a jump. Also check Thermal Burst shows its 2 rows.
Screenshot each card settled, next to its approved mockup. Exit Play mode, Always Show OFF, restore the "card seen" save values.
Report, write "Phase 1 done - waiting for user approval" in the checklist, and wait for the user.

## PHASE 2 (new session, after approval): fine-tune only what the user lists. Then remove the 3 test gates from test.unity (or keep them if the user says so) and save.

## Done when
3 new cards + Thermal's new row match the approved mockups, all 5 cards open on their gate, 0 new errors / warnings, Editor not in Play mode.

## Report (AGENTS.md format)
1. Files changed (`git status` first). 2. How to verify. 3. Slots the user must wire. 4. Assumptions (bindings found, glide key, anything surprising).
