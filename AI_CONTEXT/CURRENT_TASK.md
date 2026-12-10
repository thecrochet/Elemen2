# Current task (fill in, 9 lines max)

Goal: Hub Phase 1A (Claude Code, code only): (1) fix the 4 layout issues below in HUB_PLAN.md; (2) write `HubLayoutData` (ScriptableObject: one entry per zone/bridge/step/shaft marker/checkpoint: name, position, size, colour, kind) + `HubLayoutBuilder` (menu Elemento/Hub/Build Layout, reads the asset, dialog first, only touches `HUB_LAYOUT`); (3) rewrite `HubCameraFlip` for CinemachineOrbitalFollow; (4) create `Assets/Data/Hub/HubLayout.asset` filled from HUB_PLAN.md; (5) write `AI_CONTEXT/CURRENT_TASK_1B.md` for Antigravity (scene work only, exact steps and values).
Layout fixes: a) main shaft at (6,6) overlaps the 8x8x8 CPU cube (spans -4..4): move it clear of the cube; b) bridges start at lobby corner (±25,±25), which is inside the removed 10x10 corner notch (20..30): start them at the notch's inner corner or drop the notches; c) shop chip at z -45 (inner edge -37) leaves a 7 u gap but 3 cubes 3 u wide with 2.5 u gaps need 19 u: move the chip out (centre about z -57); d) the Air bridge overhangs the sunken Air chip, so a player without ground pound can just walk/jump off its sides and land at -25: add side walls with lips, or a solid lid over the Air pit so the hatch is the only way down; also confirm Secret E (0,60,-45) has a ceiling piece to stand on.
Why: Claude Code does the thinking and the code; Antigravity does the scene assembly. The layout lives in an Inspector-editable asset so the user and Antigravity can tweak it without code.
Mode: build
Files you may touch: Assets/Scripts/Hub/HubLayoutData.cs (new), Assets/Scripts/Hub/Editor/HubLayoutBuilder.cs (new), Assets/Scripts/Hub/HubCameraFlip.cs, Assets/Data/Hub/HubLayout.asset (new), AI_CONTEXT/HUB_PLAN.md, AI_CONTEXT/CURRENT_TASK_1B.md (new)
Files you must not touch: HUB.unity (Antigravity does the scene in 1B), CC_ELEMENTO.cs, all other scripts, prefab assets, shared materials
Exact values: HUB_PLAN.md (reach table, coordinates, gate numbers), corrected per the fixes above
Done when: scripts compile with 0 new errors/warnings; the asset shows every zone in the Inspector; the menu dialog lists what it would build (do NOT run it on HUB.unity); CURRENT_TASK_1B.md is ready
Docs to read: AI_CONTEXT/HUB_PLAN.md, AI_CONTEXT/HUB_BRIEF.md sections 2, 3, 4b and 6.4
Report: standard format from AGENTS.md; stop after 1A
