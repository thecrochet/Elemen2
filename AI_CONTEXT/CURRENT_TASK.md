# Current task (fill in, 9 lines max)

Goal: Build a Prop Showroom scene where the ball walks past every prop in Assets/Prefabs/Props/ with a readable label, plus a cheat sheet AI_CONTEXT/PROPS_SHOWROOM.md.
Why: The user needs to see each prop, what it does and what animates, before using them in levels.
Mode: level
Files you may touch: new Assets/Scenes/Tests/PropsShowroom.unity (copy of Assets/Scenes/Templates/LEVEL_TEMPLATE.unity), new AI_CONTEXT/PROPS_SHOWROOM.md
Files you must not touch: every existing asset (prefabs, materials, scripts, shaders, other scenes, Volume profiles, Project Settings)
Exact values: one long flat floor (Ground_20x1 pieces) at Y 0. One bay per prop, 8 u apart (wider for big props, read their bounds). Each prop at Z +3 and Y so it sits on or just above the floor (FG props at Z -3 so they do not block the camera completely), Scale 1. Under each, a world-space TextMeshPro label at Z -1, Y -0.8, font size readable from the gameplay camera: line 1 = prefab name, line 2 = world + band, line 3 = "ANIMATED: <component or shader>" if it moves, else "static". Order: Universal by band (Frame, Mid, Far, Floor, FG, FX), then Tutorial, Fire, Earth, Air, Water, Aether, with a big section sign at each group. Put everything under roots SHOWROOM_FLOOR, SHOWROOM_PROPS, SHOWROOM_LABELS. Keep the PropsTest palette switcher idea: copy the PROPS_PALETTE_SWITCHER object from PropsTest if it works by reference, otherwise skip it and say so.
Done when: in Play mode the ball can run from start to end past every prop, every label is readable, Console 0 errors / 0 warnings; PROPS_SHOWROOM.md has one table row per prop: name | world | band | size | what it looks like (one line) | what animates and how (component + key values read from the prefab) | best use in a level (one line)
Docs to read: AI_CONTEXT/PROPS_LIST.md, AI_CONTEXT/PROPS_PLAN.md
Report: standard format from AGENTS.md, plus the X position where each group starts