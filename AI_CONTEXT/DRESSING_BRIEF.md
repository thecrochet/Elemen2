# DRESSING BRIEF v2: deep background behind every build level (EKA-87)

Read this file only when `CURRENT_TASK.md` points to it. Progress lives in `AI_CONTEXT/DRESSING_PLAN.md`
(create it in D0, tick it as you go; a new session resumes at the first unticked box).
Written 2026-12-18. Prop names, bands, sizes, animations: `AI_CONTEXT/PROPS_SHOWROOM.md`.

## 0. UNATTENDED RUN (the user is away and approves nothing)
- Work on the current git branch. Never stop to ask: when unsure, take the most reasonable choice, log it under
  "Assumptions" in `DRESSING_PLAN.md`, continue. Only stop if the Unity CLI cannot reach the Editor after 2 tries.
- You review your own work: after each level, take Play-mode screenshots and compare them with the references (section 1).
  Fix what does not match before moving on. Two passes maximum per level, then move on and log what is left.
- Save each scene when it is done and tick it, so a crash loses at most one level.
- Still forbidden (AGENTS.md "Always forbidden"): git writes, deleting/renaming/moving existing assets, Project/Quality/Build Settings,
  editing shared materials or existing prefabs. The user commits when back.

## 1. The look (references in `AI_CONTEXT/refs/`)
- `dressing_target.webp`: **the goal.** A simple 2D route in front, and behind it a huge machine-city in layers:
  mid props (chips, racks, RAM sticks), a tall far skyline (towers, chimneys, monoliths), a **very far city carpet**
  that fills the horizon with thousands of tiny lit windows and circuit traces, a soft **horizon haze** in the world colour,
  **floating dust motes**, and a big **blurred foreground** chip/RAM stick at a screen corner (depth of field).
- `dressing_light.webp`: the same shot with only the near layers. This is too empty: it is what we have now.
- `tutorial_now.png`: the tutorial (do not touch it). Keep its mood: dark, props quieter than the route.
- Readability beats beauty (pillar 4): props, haze and dust never hide the ball, a platform, a hazard, a collectible or a sign,
  and they stay clearly dimmer than the route (props about 0.6 HDR max).

## 2. Scenes
Read `ProjectSettings/EditorBuildSettings.asset` at the start. Dress **every enabled level scene in it**, except `Boot`, `HUB` and
`W0_Tutorial` (already dressed). On 2026-12-18 that is 19: `W1_L01`..`W1_L16`, `W2_L05`, `W3_L01`, `W4_L01`.
World palette = the scene's folder (World1_Fire = Fire, World2_Earth = Earth, World3_Air = Air, World4_Water = Water).

## 3. New pieces you may build (code allowed for these only)
Build them once (step D1), test them in `Assets/Scenes/Tests/PropsShowroom.unity` and one level, then reuse them everywhere.
All values are Inspector fields or material properties. Hand-written HLSL, SRP Batcher friendly, zero allocations per frame,
no static batching, no idle particles (dust is done in a shader, not a ParticleSystem).

| Piece | What | How (suggested, your call) |
| --- | --- | --- |
| `BG_CityCarpet` prefab | The very far city: a field of tiny wireframe buildings and lit windows to the horizon | ONE large mesh (or a few) built by an editor builder from a seed: thousands of thin boxes merged into one mesh, world-coloured `NeonGrid`-style edges + a window-light shader with slow random twinkle. Z +150 to +400, below the route. 1-3 draw calls total |
| `BG_HorizonHaze` prefab | Soft glow band where the city meets the dark | Reuse `Elemento/Props/SoftGlow` (HorizonGlow) if it is enough, otherwise a new haze shader: vertical gradient, world colour, very low intensity |
| `FX_DustMotes` prefab | Slow floating specks of light in front of and behind the route | A shader on a few large quads (camera-facing or fixed planes at 2-3 depths) with procedural points that drift; NOT a ParticleSystem. Tiny, dim, never on top of the ball |
| `PropWorldPalette` additions | World materials for the new pieces | Add fields/materials for carpet, haze, dust per world; one place to retune a world |
| Depth of field | Blurred foreground like the target | A scene-local Volume per level with its own new profile asset (in `Assets/Settings/Dressing/`), Bokeh DoF focused on Z 0 (camera distance 32). Never edit `ELEMENTO_NEON.asset`. Measure the cost; if it is too heavy, use Gaussian or drop it and log it |
| `World colour` | Props must match the level's world | In Edit mode call `PropPaletteTarget.ApplyWorld(world, PropWorldPalette.asset)` on every placed prop and new piece; materials are saved as scene overrides. No `PropPaletteSwitcher` in levels |

## 4. How much per level (scale to the route width)
| Layer | Count | Where |
| --- | --- | --- |
| City carpet + haze | 1 each | very far, the whole width of the level (stretch or repeat) |
| Far skyline | 1 per 10-15 u of route (about 8-20) | Z +40 to +140, root Scale 1.5-3 uniform, varied heights, small tilts, overlaps, silhouettes against the haze |
| Mid detail | 1 per 20-30 u (about 4-12) | Z +8 to +20, in quiet moments, never right behind a hazard |
| Frame | 0-3 | Z +3 to +6, behind floating platforms |
| FG blurred | 1-2 | Z -4 to -8, big (chip, RAM stick, capacitor) at a screen corner/edge over a rest floor or empty pit, never over a jump |
| Floor | 1-2 | `BG_DataGrid_FloorPlane(_B)` below KillY |
| Dust | 2-3 planes | one behind the route, one in front (very dim) |
| Landmark | 1 | a hero prop near the end, so the player runs toward it |
Hard cap: 45 placed props per level (the carpet, haze, dust and volume do not count). Everything under one root `PROPS`
(children `Far`, `Mid`, `Frame`, `FG`, `Floor`, `Atmosphere`).

## 5. Variety (showcase)
- Any prop in any world, recoloured to the level's world. Props with their own special shader keep their colour, so only in their own world:
  `BG_HeatRise_Curtain` (Fire), `BG_AirflowStream` (Air), `BG_CoolantTank_Column`, `BG_Cascade_Strip` (Water). Check in D0 for more, log them.
- A theme per level, written in the plan: "server city", "chip field", "cooling hall", "data storm", "power plant", "broken core"...
  No two neighbouring levels with the same theme; World 1 cycles through at least 5. The city carpet seed and skyline shapes change per level too.
- 1-4 animated props per level (fans, LED towers, drifting pyramids, glitch), mostly far.
- Never use `Prop_FloatingShape`, `Prop_GridPlane`, `Prop_Pillar` (empty legacy prefabs).

## 6. Rules learned (tutorial, showroom)
- Never Batching Static (white-out). No colliders, layer `Props`.
- Play mode: look for white blobs (LineRenderer parts blooming). Disable that part on the instance or swap the prop; log it.
- Camera: check with the level's real camera and CameraZones; walk the level in Play mode for FG props.
- Too busy? Remove props, do not dim materials.

## 7. Performance (the pillar wins over the look)
Measure Batches / SetPass / frame time in Play mode before and after on every level (same camera spot). Budget per level:
at most +60 SetPass and +1.5 ms over the undressed level in the Editor. Over budget: remove mid/far props first, then dust, then DoF.
Zero GC allocations per frame from the new pieces (Profiler).

## 8. Steps (tick in DRESSING_PLAN.md)
| Step | Work |
| --- | --- |
| D0 | Read-only audit of every scene from section 2: route X range, floor Y range, KillY, CameraZones, existing background objects, world. Plan: theme + landmark + counts per level |
| D1 | Build the section 3 pieces, test them in `PropsShowroom.unity` and in `W1_L01`. Compare with `dressing_target.webp`, fix, log |
| D2 | Dress `W1_L01` fully, self-review against the reference (2 passes max) |
| D3 | All other World 1 levels |
| D4 | `W2_L05`, `W3_L01`, `W4_L01` and any other level found in section 2 |
| D5 | Validator 0/0 on every scene, perf table, list of disabled parts / swapped props, screenshots in `Recordings/DRESSING/` (one per level) |
Each scene: `Elemento > Validate Current Level` 0 errors / 0 warnings, Console 0 / 0, Editor never left in Play mode.
