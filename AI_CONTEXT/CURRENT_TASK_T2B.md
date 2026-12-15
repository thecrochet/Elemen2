# Current task (fill in, 9 lines max)

Goal: Tutorial step T2b "THE CELEBRATION + TITLE" (Claude Code). Build TUTORIAL_BRIEF 5.5 (celebration v3: rise, charge, the broken shell shatters off like the intro cube, true gold Base Spark for good, shockwave + flash, light wave from the portal powering the whole level on in order (NeonGrid global wave origin/radius, cold white-cyan), prop cascade, camera pull-back over the whole machine; per-power profiles with Base finished and Fire/Earth/Water/Air placeholders; `OnClimax` event) and 5.6 (world-space title card "EKA-87" in the slate style at `TitleCard_Anchor`, hold, white flash, load HUB; write the small hub fade-in component but do not place it in HUB.unity). Then write `AI_CONTEXT/CURRENT_TASK_T2D.md` (intro + music) with exact names and values.
Why: this is the moment the player gets their first permanent power; it must be the most memorable beat of the tutorial and is reused after every boss.
Mode: build
Files you may touch: `Assets/Scripts/Flow/PowerUnlockCeremony.cs`, `Assets/Scripts/Flow/Tutorial/**`, `Assets/ART/Shaders/Level/NeonGrid.shader` (wave only, off by default), new `Assets/ART/Shaders/Tutorial/**`, new `Assets/ART/Materials/Tutorial/**`, new `Assets/Data/Ceremony/**`, new prefabs in `Assets/Prefabs/Tutorial/`, `W0_Tutorial.unity`, `AI_CONTEXT/TUTORIAL_PLAN.md`, new `AI_CONTEXT/CURRENT_TASK_T2D.md`
Files you must not touch: `CC_ELEMENTO.cs`, `DestructibleObject.cs`, `HUB.unity`, other level scenes, existing prefab assets, Volume profiles, Project Settings
Exact values: TUTORIAL_BRIEF 5.5, 5.6; celebration about 8-10 s
Done when: playing to the end gives: rise, charge, shell shatters, gold Base Spark, wave lights the level from the portal outward, props cascade, pull-back reveal, title card, white flash, HUB loads; the wall jump is saved; existing `PowerUnlockCeremony` users still work; 0 GC alloc per frame; Console 0/0; a short screen recording or 6 screenshots of the sequence; `CURRENT_TASK_T2D.md` written
Docs to read: AI_CONTEXT/TUTORIAL_BRIEF.md, AI_CONTEXT/TUTORIAL_PLAN.md, AI_CONTEXT/CODING_RULES.md
Report: standard format from AGENTS.md; stop after T2b
