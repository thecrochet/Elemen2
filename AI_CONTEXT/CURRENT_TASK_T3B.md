# Current task (fill in, 9 lines max)

Goal: T3b "FAR LAYER" (Antigravity, level, AFTER FIX3 is committed). Make the void feel huge: add a far layer of background props behind the existing ones in `W0_Tutorial.unity`, under a new `Environment/Props_Far`. Look at `AI_CONTEXT/Reference/mood_electric.webp` first. Use the same prop prefabs as T3 (monoliths, racks, heatsinks, capacitor pillars, chips), placed at Z 60 to 150 (current props are much closer), at the size they already have or bigger (giant structures far away read as a bigger world; uniform scale 1-3 on the PROP root is fine here, never on terrain). About 3-5 per section: B1 slope, B2/C parkour, S2 shaft (behind the windows), well, finale. Use the tutorial materials from T3 (`M_BG_Deep_Tutorial` for far ones). Keep them irregular: different heights, some half-hidden behind others, a few tilted, never a regular row. Keep the title view empty: nothing inside the view from (350, 73.5, -7.5) towards (350, 73.5, 20). No LineRenderer props (they become white blobs), no `FG_` props, no static batching.
Why: the user wants background elements "sometimes further, smaller, to make the world feel bigger"; FIX3 added `PropFadeStart`/`PropFadeEnd` (150/300 u) so far props keep their faint glow.
Mode: level
Files you may touch: `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity`, `AI_CONTEXT/TUTORIAL_PLAN.md`
Files you must not touch: any script, shader, prefab asset, material asset, other scenes, the camera, `TutorialLightDirector` / `MusicFlash` values
Exact values: Z 60-150; 3-5 far props per section; scale 1-3 on prop roots only
Done when: Play mode screenshots at X 30, 120, 210, 250, 330 show far faint silhouettes behind the near props and the screen still mostly black; at least one far prop catches a flicker or an arc on screen; title view empty; validator 0/0; Console 0/0
Docs to read: AI_CONTEXT/TUTORIAL_PLAN.md (sections T3, FIX2, FIX3), AI_CONTEXT/PREFAB_PATHS.md
Report: standard format from AGENTS.md (list every new prop with position and scale); stop after T3b
