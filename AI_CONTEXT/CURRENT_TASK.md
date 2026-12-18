# Current task (fill in, 9 lines max)

Goal: Propose fair 3 / 2 / 1 star (Chip) times for every level in Build Settings except Boot, HUB and W0_Tutorial, as a playtester would, in a new file AI_CONTEXT/STAR_TIMES.md. Change NOTHING in the project.
Why: The user wants a reviewed list before setting the values by hand in each LevelManager.
Mode: audit
Files you may touch: new AI_CONTEXT/STAR_TIMES.md only
Files you must not touch: everything else (scenes, LevelManager values, scripts). UNATTENDED: never stop to ask; log assumptions in the file.
Exact values: per level, read the current LevelManager ThreeStarTime / TwoStarTime / OneStarTime. Then find the FAST time: if a play driver exists from the tutorial T4 audit (virtual gamepad, see AI_CONTEXT/TUTORIAL_PLAN.md "T4"), play the level for real (best of 3 runs, Play mode, no teleport); otherwise estimate it from the route (path length / run speed 16 u/s + time per jump, dash, wall-jump climb, pad and timed hazard wait, read speeds from CC_ELEMENTO and the hazards) and mark it "estimated". Rules: 3 stars = fast run x 1.15 (rounded up to 0.5 s); 2 stars = a careful first-time run without deaths (about fast x 1.6); 1 star = 2 stars x 2. Check against DESIGN.md speedrun targets (World 1: levels 1-4 10-15 s, 5-9 about 20 s, 10 about 30 s, 11-19 30-45 s) and flag any level whose fast time is far outside its target.
Done when: STAR_TIMES.md has one row per level: scene | route length | played or estimated | fast time | proposed 3 / 2 / 1 | current 3 / 2 / 1 | flag + one-line reason (too long, too short, secret road saves X s, hard section...). Editor not left in Play mode, git status shows only STAR_TIMES.md.
Docs to read: AI_CONTEXT/DESIGN.md
Report: standard format from AGENTS.md, plus the 3 levels whose current times look most unfair