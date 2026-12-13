# Current task (fill in, 9 lines max)

Goal: Tutorial step T2a "WALL JUMP, DARKNESS, HINTS" (Claude Code). First review T1 (`git diff --stat`, open W0_Tutorial, run the route; fix the scene only if a brief value is wrong, and say so). Then build TUTORIAL_BRIEF 5.1 (base gate gives the wall jump for the run), 5.2 (NeonGrid light model off by default + `TutorialLightDirector`), 5.3 (`HesitationHint`, NO UI at all, loadout with no element power even when the save owns them) and place/wire them in W0_Tutorial with the brief's defaults. Prove every other level looks unchanged: open `W1_L01` and `HUB` in Play mode and compare with before (screenshots).
Why: the darkness, the halo and the gold gate are the heart of the tutorial; they must not change any other scene.
Mode: build
Files you may touch: `Assets/Scripts/Player/CC_ELEMENTO.cs` (only the wall-jump line + run flag), `Assets/Scripts/Level/Interactables/ElementGate.cs`, `Assets/ART/Shaders/Level/NeonGrid.shader`, `M_BG_Wireframe_Master.mat` and `M_BG_Deep_Master.mat` (add the prop group value only), new files in `Assets/Scripts/Flow/Tutorial/`, `W0_Tutorial.unity`, `AI_CONTEXT/TUTORIAL_PLAN.md`
Files you must not touch: `DestructibleObject.cs`, `CrackOverlay.shader`, other level scenes, `HUB.unity`, prefab assets, Volume profiles, Project Settings
Exact values: TUTORIAL_BRIEF section 5 (all numbers are Inspector defaults). Gameplay tuning stays as it is in the Player prefab
Done when: the base gate turns the ball gold and allows wall jump (without Cheat Electricity); the level starts almost black with very faint outlines and a halo; the light only rises; hints appear only after waiting or failing; screenshot proves zero UI on screen (no timer, stars, attempts, HUD, finish panel); with "Own all four" on, the player still has no double jump / dash / pound / flip; other levels unchanged; Profiler 0 GC alloc per frame in W0_Tutorial; SRP Batcher still compatible on NeonGrid; Console 0/0; ticks in TUTORIAL_PLAN.md
Docs to read: AI_CONTEXT/TUTORIAL_BRIEF.md, AI_CONTEXT/TUTORIAL_PLAN.md, AI_CONTEXT/CODING_RULES.md
Report: standard format from AGENTS.md; stop after T2a
