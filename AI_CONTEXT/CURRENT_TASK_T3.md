# Current task (fill in, 9 lines max)

Goal: Tutorial step T3 "DRESSING" (Antigravity). Dress `W0_Tutorial` with props (TUTORIAL_BRIEF section 6), then place the prefab `HubFadeIn_White` in `HUB.unity`.
Why: the dark machine is empty today. The music already flashes light on props: it needs props to light, so the player feels the size of the place.
Mode: level
Files you may touch: `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity`, `HUB.unity` (add `HubFadeIn_White` and the `Music` object below, nothing else, and only when the hub work is committed), `AI_CONTEXT/TUTORIAL_PLAN.md`
Files you must not touch: scripts, shaders, prefab assets, existing materials, `LevelCore`, everything already under `Flow` and `Music` in W0_Tutorial, Project Settings
Exact values: the "Facts" list below, TUTORIAL_BRIEF section 6, sizes and bands in PROPS_SHOWROOM
Done when: props along the whole route in the brief's order (none in the conduit X 14..44); flashes seen on props in Play mode; nothing lit in the dark except the ball, gates and flashes; no prop over a jump, in front of the ball, or in the title view; the hub appears from white; validator 0/0, Console 0/0, no new idle particles
Docs to read: AI_CONTEXT/TUTORIAL_BRIEF.md (sections 2, 4, 6), AI_CONTEXT/TUTORIAL_PLAN.md (sections T2a, T2b, T2d), AI_CONTEXT/PROPS_SHOWROOM.md
Report: standard format from AGENTS.md; stop after T3

## Facts (checked 2026-12-13, do not search for them again)

**Props**
- In `Assets/Prefabs/Props/`: `BG_RAMStick_Tower`, `BG_CapacitorPillar`, `BG_ChipMonolith`, `BG_HeatsinkWall`, `BG_QFPChip`, `BG_ServerRack_Tall`, `BG_ElementVein_A`, `BG_DataGrid_FloorPlane_B`, `FG_ChassisPost`, `FG_CableSwoop`.
- In `Assets/Prefabs/Props/Tutorial/`: `BG_DeadRack_Unlit`, `BG_BrokenBusLine`, `BG_LooseCable_Spark`, `BG_DistantGuideFrame`.
- Put them under `Environment`, in one parent per beat (for example `Props_B1`, `Props_S2`, `Props_Well`, `Props_Finale`).

**Dark and flashes**
- A prop goes dark, wakes up in the climax wave and is lit by the music only if its material uses `Elemento/NeonGrid` with `Light Group` = 1. Any other shader stays LIT in the dark (seen in T2b: a cable and a small light). Switch such a part off in the scene, or give it a duplicated NeonGrid material.
- `MusicFlash` (on `Flow/TutorialMusic`) finds the props by itself when the level starts. Nothing to wire. No `PatternTrigger` is needed.
- A tick lights a prop 3 to 16 u from the ball (X and Y only), a note 12 to 34 u. So every part of the route needs a few props within 16 u.
- Ticks start after X 44 and notes after X 110: about 4 of each per 30 seconds. Wait for them when testing.
- To see everything lit: Play, then right-click `TutorialLightDirector` > "Test in Play mode: Climax with the wave, from the ball".

**Keep empty**
- The start pad (X -10..14): the intro camera flies from (-246, 189, -247) down to (0, -52, -32). Nothing in front of the cube, on the camera side (Z below 0).
- The title view: camera at (350, 73.5, -7.5), looking straight at (350, 73.5, 20). Nothing in X 330..370, Y 62..85, from Z -8 to Z 60.
- `BG_DistantGuideFrame` goes behind the portal but lower than Y 60, so it does not show inside the title.

**Music**
- Already done in T2d: layers, flashes, ceremony, hub track. Do not add trigger volumes.

**HUB.unity**
- `Assets/Prefabs/Tutorial/HubFadeIn_White.prefab`: drop it at the root, nothing to wire. `Always Play` ON to test it alone, then OFF again.
- New root object `Music`: add `ElementoMusicEngine` (Unity adds the Audio Source), Track = `01_Hub_Motherboard_5Quadrants_80bpm`, Play On Start ON, Player Transform = the hub's player. Without it there is no music when the player comes back from a level. Coming from the tutorial, the music already playing just goes on (tested).
- `LevelCore/Music` is another object: leave it alone.
