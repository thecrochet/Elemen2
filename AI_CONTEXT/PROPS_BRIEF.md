# PROPS BRIEF: level material kit + 2.5D props

Read this file only when `CURRENT_TASK.md` points to it. Multi-session task: progress lives in `AI_CONTEXT/PROPS_PLAN.md`
(you create it in Phase 0 and tick it as you go; a new session resumes at the first unticked box).

Source lists:
- `AI_CONTEXT/LEVEL_MATERIALS_LIST.md`: 72 materials, values per material.
- `AI_CONTEXT/PROPS_LIST.md`: every prop, its depth band, its recipe, the effect scripts.
- **Section 3 of this brief overrides both lists** where they disagree.

## 1. Fantasy and rules
The ball is tiny and lives inside an old arcade computer, so PC parts (RAM sticks, capacitors, chips, heat sinks,
fans, cables, traces) become buildings. Dark void, razor-thin neon edges, props quieter than gameplay.
- Everything is made inside Unity: procedural meshes (reuse `NeonShapeMesh` / `NeonBlock`), primitives, existing shaders.
- Props: no colliders. Layer `Props` if it already exists; if not, use Default and list it under "Inspector slots" (adding a layer is a Project Setting: the user does it by hand).
- Props take the **world colour** (Tutorial grey, Fire orange, Earth green, Air white, Water blue, Aether purple).
- Props never use hazard red/magenta, parkour yellow or safe green.
- All prop material colours stay **below 1.15 HDR** (the Bloom threshold) so props never glow like gameplay.
  Only `M_TracePulse_*` dashes may go up to 1.4, and only on thin lines.
- Every value lives in an Inspector field or a material. No magic numbers in code.
- Follow `CODING_RULES.md`: zero allocations per frame, cache in `Awake`, `Shader.PropertyToID`. Idle motion
  (blink, pulse, scroll) goes in the shader when it can; the new shader is hand-written HLSL, SRP Batcher friendly.
  `FX_SparkArc` is a short random burst, never a looping idle particle.
- Builders: dialog listing what they create, change or skip, wait for OK, never overwrite an existing asset
  except the existing materials named in section 3B. Safe to run again.

## 2. Depth bands (single source; replaces the bands in both lists)
| Band | Z | Material family |
| --- | --- | --- |
| FG | -4 to -10 | `M_FG_Silhouette`, `M_FG_Line` |
| Frame | +3 to +6 | `M_BG_Wireframe_<World>` |
| Mid | +6 to +20 | `M_BG_Wireframe_<World>`, `M_BG_Line_<World>`, `M_TracePulse_<World>` |
| Far | +20 to +48 | `M_BG_Deep_<World>` |
| Floor | below KillY, Z +10 to +50 | `M_BG_Deep_<World>` (grid quad) |

## 3. Corrections to the lists (these win)

### A. Shader and property names (verified in the repo, ELEMENTO branch)
- `EKA87/NeonLine` exists (file `Shaders/Level/TeaserNeonLine.shader`), fields `_Color`, `_Core` only.
- `Elemento/Coolant` and `Elemento/OrbCore` exist. Use the property names written in each shader file, not the
  display names in the lists ("Glass Tint" = `_FillColor`, "Grid Strength" = `_GridAmount`, "Back Faces" = `_BackDim`,
  "Core Line Width" = `_EdgeWidth`, "Top Face Boost" = `_TopBoost`).
- Blend on NeonGrid is set with `_SrcBlend` / `_DstBlend`, cull with `_Cull`.

### B. Existing materials keep their names (scenes and prefabs point at them)
Re-parent these to their master and apply the list's values. Never rename, never duplicate them under the list's name.
| List name | Use the existing material |
| --- | --- |
| `M_Level_Earth_Green`, `M_Ledge_Earth_Green`, `M_OneWay_Earth_Green` | `M_Level_Earth`, `M_Ledge_Earth`, `M_OneWay_Earth` |
| `M_Level_Earth_Green_Walls` | create as `M_Level_Earth_Walls` |
| `M_BG_Wireframe_Earth_Green`, `M_BG_Deep_Earth_Green` | create as `M_BG_Wireframe_Earth`, `M_BG_Deep_Earth` |
| `M_Coolant_Water` | `M_Coolant` |
| `M_Leak_Alert` | `M_Leak_Electric` |
| `M_Shape_Hazard_Magenta` | `M_Shape_Danger` |
| `M_Shape_Hazard_Red` | create new (NeonShape); `M_Hazard_Red` is a NeonGrid cube material, keep it as is |
| `M_Orb_Frame_Fire / Air / Water` | `M_Orb_Fire_Ring`, `M_Orb_Air_Ring`, `M_Orb_Water_Ring` (check in Phase 0 that these are the frames) |

Also existing and to be re-parented with the list's values: `M_Level_Fire/Air/Water/Tutorial`, `M_Ledge_*`,
`M_OneWay_*`, `M_Level_Danger`, `M_Leak_Calm`, `M_Crack`, `M_Crack_Worn`, `M_Coolant_Float`, `M_Wind`, `M_Conveyor`,
`M_OrbCore_*`. Not in the list, **leave untouched**: `M_Level_Vapor`, `M_Cyan_Transparant`, `M_Shape_Data`,
`M_Shape_Pink`, `M_Shape_R`, `M_Shape_Diamond`, `M_Shape_Earth`, `M_Shape_Ice`, `M_Orb_*_Core`, `M_Orb_Fire`,
`M_TimeOrb_*`, `M_DashZone_Fire`, Hub, Gate, Portal, Ball, Skin and Particle materials.

Re-parent safely: set the parent, check the material still looks the same (its own values became overrides), then
apply the new values. Note any material whose look changed by accident.

### C. Value changes
| Item | List value | Use | Why |
| --- | --- | --- | --- |
| `M_BG_Wireframe_Master` `_GridAmount` | 0.28 | 0.15 | A grid on every face of every chip is busier than the gameplay floors (0.22) |
| `M_BG_Line` (one cold grey) | 1 material | `M_BG_Line_<World>`, 6 materials, colour = that world's Mid edge colour | Props take the world colour |
| `M_TracePulse_<World>` | missing | 6 new materials on new shader `Elemento/Props/TracePulse` (scrolling dashes on LineRenderers: `_Color`, `_DashLength`, `_Gap`, `_Speed`, `_Core`), colour = world Mid edge × 2.5, max 1.4 | Data pulses running along traces |
| `M_DashZone_Hold` colours | `_Color` (2.40, 0.28, 0.04), `_HotColor` (4.50, 1.40, 0.30), `_TailColor` (1.60, 0.06, 0.01) | `_Color` (1.30, 2.20, 0.08) lime, `_HotColor` (3.20, 3.60, 1.20) yellow-white, `_TailColor` (1.60, 0.90, 0.04) orange | Was almost the same as FireJet red. Lime = "safe" + still a dash element; keep R below G so it never reads as parkour yellow (2.20, 1.75) or safe green (0.15, 2.20) |
| Bloom (section 6 of the list) | change the profile | **Do not edit the Volume profile.** Report its current Threshold, Intensity, Scatter; the user sets 1.15 / 0.32 / 0.58 by hand | Volume profiles are shared assets |
| `FadeStart` / `FadeEnd` of the BG masters | 40-72, 55-105 | Read the level camera's distance to Z 0 first. Keep these if a Far prop at Z +48 is still faintly visible; otherwise shift both ranges by the difference and log it | Fade is distance from the camera, which is not verified |

### D. Open design questions (build the list values, flag them in every report)
1. (Solved Dec 12: DashHold is now lime with an orange tail, see 3C.) In PropsTest, place a DashHold next to a FireJet, a BouncePad and an active CheckPoint and report if any two are hard to tell apart.
2. `M_DashZone_Boost` is close to `M_Level_Fire` edges, and `M_Wind` is close to `M_Level_Air` edges (motion still separates them).
3. Aether edges (1.35, 0.18, 2.40) sit near hazard magenta (2.30, 0.10, 1.85) in World 5.
4. Tutorial ledges (0.38-0.54, no bloom) may be too dim for a first-time player to read.

## 4. Tools to build (Phase 3)
- `PropWorldPalette` (ScriptableObject, `Data/Props/PropWorldPalette.asset`), **unless Phase 0 found that `Data/Worlds/World_*.asset` can hold this**: per world, which material goes on
  Frame/Mid, Far, Line, TracePulse, FG. Change a world's prop look in one place.
- `PropRecipe` (ScriptableObject): shape type, sizes, counts, spacing, band, world, effects to add. All fields Inspector.
- `PropGenerator`: builds the mesh/children from a recipe, assigns materials from the palette, no colliders, layer `Props`.
- Editor window **Elemento/Prop Forge**: pick recipes, preview the list of prefabs it will create in
  `Prefabs/Props/` (shared) or `Prefabs/Props/<World>/` (signature), ask, then create. Existing prefabs are skipped.
- **Scatter brush** (inside Prop Forge): paint chosen props into a band of the open scene under a root `PROPS_SCATTER`,
  random Z inside the band, random scale/rotation ranges as fields. Only runs on click.
- `DepthTint`: blends the prop's colours toward the world fog colour by Z (`strength` 0-1), via MaterialPropertyBlock.
- `ForegroundFade`: FG props drop to alpha 0.25 within 2.5 units of the ball (drives `_FillAlpha` and edge alpha of
  `M_FG_Silhouette` with a MaterialPropertyBlock; both numbers are fields).
- Effect scripts from the props list: `LEDBlink`, `PropSpin`, `PropDrift`, `GlitchFlicker`, prefab `FX_SparkArc`
  (P_Streak). `PowerOnSequence` is optional: build it last, only if time allows.

## 5. Phases (tick each in PROPS_PLAN.md, report at the end of each)
| Phase | Work | Done when |
| --- | --- | --- |
| 0. Audit | One `eval` batch, read-only: (a) every `.mat` in `ART/Materials/Level/` and `ART/Materials/Worlds/`: shader (or MISSING), `isVariant` + parent, key colours; (b) which prefabs and scenes use each material that Phase 1 will re-parent; (c) materials with zero references (report only, never delete); (d) Volume profile path + Bloom active/threshold/intensity/scatter/clamp/tint for `Scenes/Templates/LEVEL_TEMPLATE.unity` and `Scenes/Hub/HUB.unity`; (e) open `Data/Worlds/World_*.asset`: if they already hold world colours/materials, extend them instead of making `PropWorldPalette` and say so; (f) confirm the orb ring mapping, camera distance to Z 0, layer `Props` present. Then write `PROPS_PLAN.md`: every material as create / re-parent / untouched, every prop, as checkboxes | Plan file exists, no project changes |
| 1. Masters | Create the 8 masters + re-parent the existing materials of 3B | The current levels open and look the same or better; no pink materials |
| 2. All other materials | World terrain (incl. new `_Walls` and Aether), parkour/hazard/interactables, BG/FG per world, lines, TracePulse shader + materials | Every material row ticked; Console clean |
| 3. Tools + 6 test props | Section 4 tools, then `BG_RAMStick_Tower`, `BG_CapacitorPillar`, `BG_QFPChip`, `BG_RibbonCable_Bundle`, `BG_HeatsinkWall`, `FG_ChassisPost`; build `Scenes/Tests/PropsTest.unity` (copy of a W1 level layout is fine) with a palette switcher | **Stop here and wait for the user's OK on the look** before Phase 4 |
| 4. All shared props | Rest of section 3 of the props list | All shared props in `Prefabs/Props/` |
| 5. Signature props | Tutorial and W1 first, then W2-W5 | All signature props in `Prefabs/Props/<World>/` |

Final report adds: total materials made / re-parented / skipped, total prefabs, and the 4 open questions of 3D.
