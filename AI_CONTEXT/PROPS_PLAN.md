# Elemento — Level Material Kit & 2.5D Props Plan

Generated in **Phase 0 (Read-Only Audit)** on 2026-12-12.
Source of truth: `AI_CONTEXT/PROPS_BRIEF.md` (Section 3 overrides `LEVEL_MATERIALS_LIST.md` and `PROPS_LIST.md`).

## Decisions from the user
- **Terrain:** solid (`One / Zero`, `Cull Back`).
- **One-ways and BG props:** see-through (`One / One`, `Cull Off`).
- **Tutorial palette:** cold neon grey (values as in Phase 1).
- **Bloom:** untouched until the user tunes it by hand.
- **Layer:** `Props` = 9.
- **Hand-switched prefab materials:** `BouncePad`, `IceSurface`, `IcePad`, `Block_1x1`, and `Block_Green Variant` are being switched by the user by hand.
- **Darker, sharper look (master materials only):**
  - `M_Level_Master`: `_EdgeWidth = 0.018`, `_CoreWhite = 0.85`, `_GlowWidth = 0.10`, `_GlowStrength = 0.40`, `_GridAmount = 0.10`.
  - `M_BG_Wireframe_Master`: `_GlowStrength = 0.15`.
  - `M_BG_Deep_Master`: `_GlowStrength = 0.08`.
- **Glow rule:** props below `1.15` HDR; only tiny cores (`NodeFlare` dot, `TracePulse` dashes) up to `1.4`. *(Superseded below.)*
- **Contour-only terrain:** `Grid Strength = 0` on `M_Level_Master` and `M_Ledge_Master`, `Top Face Boost = 1.1`, `Soft Glow Strength = 0.25`. One-ways keep `Grid Strength = 0.25`.
- **Props darker than gameplay (about 3x dimmer than platform edges):** BG masters set by the user:
  - `M_BG_Wireframe_Master`: `Soft Glow = 0.05`, `Core White = 0`, `Back Faces = 0.2`, `Grid Strength = 0.05`, `Fade = 30–60`.
  - `M_BG_Deep_Master`: `Soft Glow = 0.02`, `Fade = 40–85`.
- **Bloom (set by the user):** `Threshold = 1`, `Intensity = 0.8`, `Scatter = 0.6`.
- **New glow rule:** props max `0.6` HDR; tiny cores (`NodeFlare` dot, `TracePulse` dashes) max `0.8` HDR.
- **Phase 4 additions (shared, world-coloured, at least 2 variants `_A` / `_B` per recipe):** `BG_PyramidCluster`, `BG_PyramidStack`, `BG_DataPyramid_L`, `BG_ServerTower_LED`, `BG_ServerTower_Cluster`, `BG_CircuitBoard_Panel`, `BG_NodeFlare`, `BG_ChipPedestal`, `BG_PCB_FloorTiles`, `BG_Conduit_Bundle`, `BG_ElementVein`, `BG_HorizonGlow`, `FX_GlowPool`.
- **PropsTest verification:** add one prop using each of `LEDBlink`, `PropSpin`, `PropDrift`, `GlitchFlicker`, and `FX_SparkArc`; confirm 0 GC allocations per frame (Profiler); test Scatter brush once; report draw calls (Batches / SetPass) and frame time with all props visible before and after Phase 4.
- **Performance rules (performance before looks):**
  - No real reflections (no planar reflection, no second camera). `FX_GlowPool` only under hazards, portals, and landmark props, never on every prop.
  - Do not add `DepthTint` by default (MaterialPropertyBlocks break SRP Batcher batching; shader fade already darkens far props). Keep as optional component; `ForegroundFade` only on FG props.
  - No static batching on props (`Batching Static` must NEVER be set on prop prefabs or by `PropGenerator`; `NeonGrid` and `NeonShape` draw edges from object-space position and scale, so static batching breaks them in Play mode and builds; the SRP Batcher already keeps them cheap).
  - Scatter brush: add `"Max per band"` field (default `40`) and show current count in the window.
- **Do not edit:** `DestructibleObject.cs` and `CrackOverlay.shader` (user added crack stage 4).
- **Shader loading rule:** for every new material, load the shader by asset path (`AssetDatabase.LoadAssetAtPath<Shader>`) and check its name after creating it (avoids `Shader.Find` duplicate-name collisions like `CrackOverlay`).
- **Skip `PowerOnSequence`:** deferred to a separate task.
- **Note for a later task (do not build now):** Tutorial starts almost pitch black and brightens very smoothly with the player's distance through the level, plus instant jumps when a switch is hit or a level is finished (like the hub lighting big areas when a world opens).

---

## Phase 0 Audit Findings (Verified in Unity 6000.3.23f1)

- **Folders:** `Assets/ART/Materials/Level/` contains **52** `.mat` files (0 missing shaders). `Assets/ART/Materials/Worlds/` does **not** exist.
- **Shaders verified (all 7 present):** `Elemento/NeonGrid`, `Elemento/NeonShape`, `Elemento/DashZone`, `Elemento/Coolant`, `Elemento/CrackOverlay` (`Assets/ART/Shaders/Level/Legacy/CrackOverlay_Old.shader`), `Elemento/OrbCore`, `EKA87/NeonLine` (`Assets/ART/Shaders/Level/TeaserNeonLine.shader`). All property names match Section 3A.
- **Volume Profile & Bloom (`LEVEL_TEMPLATE.unity` and `HUB.unity`):**
  - Both scenes use the same shared profile: `Assets/Settings/ELEMENTO_NEON.asset`.
  - Current Bloom: `active = True`, `threshold = 0.8` (override), `intensity = 2.0` (override), `scatter = 0.698` (override), `clamp = 65472` (not overridden), `tint = (1, 1, 1, 1)` (not overridden).
  - Target (user sets by hand, do **not** edit profile): `Threshold = 1.15`, `Intensity = 0.32` (0.28–0.38), `Scatter = 0.58` (0.55–0.62).
- **Camera Distance to Z = 0 (`LEVEL_TEMPLATE.unity`):**
  - `Player Camera` at `Z = -31.92`, `CinemachinePositionComposer.CameraDistance = 32` (FOV `28.08°`).
  - Distance to Mid band (`Z = +6..+20`): `38..52 u`. Distance to Far band (`Z = +20..+48`): `52..80 u`.
  - `M_BG_Wireframe_Master` (`_FadeStart = 40`, `_FadeEnd = 72`) and `M_BG_Deep_Master` (`_FadeStart = 55`, `_FadeEnd = 105`) keep a Far prop at `Z = +48` (dist `80 u`) at 50% visibility. **Keep list fade values unchanged.**
  - Bokeh DoF target `Focus Distance = 32`.
- **`Assets/Data/Worlds/World_*.asset`:**
  - 5 `WorldData` assets exist: `World_Fire`, `World_Earrth` (note double-r filename), `World_Air`, `World_Water`, `World_Core` (still has Water copy-pasted text). No `World_Tutorial` asset.
  - `WorldData` holds only UI alert text, `Color`, `LevelCount`, `ScenePrefix`, `LevelNames` — no material references, and `WorldData.cs` is an existing gameplay/flow script (off-limits).
  - **Decision:** Create `PropWorldPalette` (`Assets/Data/Props/PropWorldPalette.asset`) in Phase 3 instead of extending `WorldData`.
- **Orb Ring Mapping:** Confirmed. `Orb_Fire`, `Orb_Air`, `Orb_Water` in `Assets/Prefabs/LEVEL/Interactables/` use `M_OrbCore_*` on `Core` and `M_Orb_*_Ring` on `Ring`. (`M_Orb_*_Core` are only used by `Prefabs/Unused/` and `M_Orb_Fire_Core` on `PolarityPanel_Electric`.)
- **Layer `Props`:** **Not present** (`NameToLayer("Props") == -1`). Existing layers: `0 Default`, `1 TransparentFX`, `2 Ignore Raycast`, `3 Player`, `4 Water`, `5 UI`, `6 Destructible`, `7 Hazard`, `8 Interactable`. Props will use `Default` (0) until the user adds a `Props` layer in Project Settings.
- **Zero-Reference Materials (7 total — report only, never delete):**
  - `M_Crack.mat`, `M_Cyan_Transparant.mat`, `M_Ledge_Air.mat`, `M_Ledge_Tutorial.mat`, `M_Level_Danger.mat`, `M_Level_Earth.mat`, `M_Shape_R.mat`
- **High-Risk Reference Findings for Phase 1:**
  - `M_OneWay_Tutorial.mat` (currently bright magenta) is referenced by **4 hazard/foundation prefabs**: `KillPit.prefab`, `KillPit Quad.prefab`, `StompBlock.prefab`, `Block_Magenta Variant.prefab`. Applying Tutorial grey to `M_OneWay_Tutorial` will turn those prefabs grey until the user reassigns them (e.g. to `M_Level_Danger`).
  - `M_Ledge_Water.mat` is currently a Material Variant of `M_Level_Water` with its shader overridden to `Elemento/NeonShape` (used by `Ledge_8x1.prefab`). Re-parenting to `M_Ledge_Master` switches its shader to `Elemento/NeonGrid`.
  - `M_Ledge_Tutorial.mat` currently uses `Universal Render Pipeline/Lit` (0 references). Re-parenting to `M_Ledge_Master` switches its shader to `Elemento/NeonGrid`.
  - Existing `M_Level_Fire/Air/Water/Earth/Tutorial`, `M_Ledge_Fire`, `M_OneWay_Earth/Tutorial` currently use Opaque blend (`_SrcBlend = 1, _DstBlend = 0, _Cull = 2`), whereas `M_Level_Master` uses Additive (`_SrcBlend = 1, _DstBlend = 1, _Cull = 0`).

---

## Phase 0 — Audit
- [x] Run read-only audit of materials, references, Volume profiles, `World_*.asset`, orb rings, camera distance, layer `Props`, and shader properties
- [x] Write `AI_CONTEXT/PROPS_PLAN.md`

---

## Phase 1 — Master Materials & Re-Parent Existing Materials (3B)

### 1A. Create 8 Master Parent Materials (`Assets/ART/Materials/Level/`)
- [x] Create `M_Level_Master` (`Elemento/NeonGrid`, `One / Zero`, `Cull = Back` per user decision)
- [x] Create `M_Level_Walls_Master` (Variant of `M_Level_Master`, `_GridAmount = 0`)
- [x] Create `M_Ledge_Master` (Variant of `M_Level_Master`)
- [x] Create `M_OneWay_Master` (Variant of `M_Level_Master`, overrides `One / One`, `Cull = Off`)
- [x] Create `M_Shape_Master` (`Elemento/NeonShape`, Premultiplied, `Cull = Off`)
- [x] Create `M_BG_Wireframe_Master` (Variant of `M_Level_Master`, overrides `One / One`, `Cull = Off`, `_GridAmount = 0.15` per 3C, `_FadeStart = 40`, `_FadeEnd = 72`)
- [x] Create `M_BG_Deep_Master` (Variant of `M_BG_Wireframe_Master`, `_FadeStart = 55`, `_FadeEnd = 105`)
- [x] Create `M_FG_Silhouette` (Standalone `Elemento/NeonGrid`, `SrcAlpha / OneMinusSrcAlpha`, `Cull = Back`)

### 1B. Re-Parent Existing Materials to Masters (22 Materials, Keep Existing Names)
- [x] Re-parent `M_Level_Tutorial` → `M_Level_Master` (cold neon grey per user decision)
- [x] Re-parent `M_Level_Fire` → `M_Level_Master` (refs: 7 prefabs, 17 scenes)
- [x] Re-parent `M_Level_Earth` → `M_Level_Master` (list: `M_Level_Earth_Green`; currently variant of `M_OneWay_Earth`; 0 refs)
- [x] Re-parent `M_Level_Air` → `M_Level_Master` (currently variant of `M_Level_Water`; refs: `IceSurface.prefab`)
- [x] Re-parent `M_Level_Water` → `M_Level_Master` (refs: 10 prefabs, 1 scene `HAZARDS_AIR`, 3 child variants)
- [x] Re-parent `M_Ledge_Tutorial` → `M_Ledge_Master` (cold neon grey per user decision; switched from `URP/Lit` to `NeonGrid`)
- [x] Re-parent `M_Ledge_Fire` → `M_Ledge_Master` (refs: 10 scenes)
- [x] Re-parent `M_Ledge_Earth` → `M_Ledge_Master` (list: `M_Ledge_Earth_Green`; refs: 1 scene `PREFAB_list`)
- [x] Re-parent `M_Ledge_Air` → `M_Ledge_Master` (0 refs)
- [x] Re-parent `M_Ledge_Water` → `M_Ledge_Master` (switched from `NeonShape` to `NeonGrid`; verified `Ledge_8x1.prefab` uses Unity `Cube` mesh)
- [x] Re-parent `M_OneWay_Tutorial` → `M_OneWay_Master` (cold neon grey per user decision; user moved KillPit/StompBlock to `M_Level_Danger`)
- [x] Re-parent `M_OneWay_Fire` → `M_OneWay_Master` (refs: 20 scenes)
- [x] Re-parent `M_OneWay_Earth` → `M_OneWay_Master` (list: `M_OneWay_Earth_Green`; refs: `Block_Green Variant`, 30 scenes)
- [x] Re-parent `M_OneWay_Air` → `M_OneWay_Master` (refs: `IcePad.prefab`, 1 scene `HAZARDS_WATER`)
- [x] Re-parent `M_OneWay_Water` → `M_OneWay_Master` (currently variant of `M_Level_Water`; refs: `Block_1x1`, `OneWayPlatform`, `PREFAB_list`)
- [x] Re-parent `M_Level_Danger` → `M_Level_Walls_Master`
- [x] Re-parent `M_Shape_Danger` → `M_Shape_Master` (list: `M_Shape_Hazard_Magenta`; refs: 5 prefabs incl. `BouncePad`, 1 scene)
- [x] Re-parent `M_Leak_Calm` → `M_Shape_Master` (refs: 7 prefabs, 1 scene)
- [x] Re-parent `M_Leak_Electric` → `M_Shape_Master` (list: `M_Leak_Alert`; refs: `MemoryLeak`, `MemoryLeak_Small`)
- [x] Re-parent `M_Orb_Fire_Ring` → `M_Shape_Master` (list: `M_Orb_Frame_Fire`; refs: `Orb_Fire`, `PolarityPanel_Flip`, 2 Unused)
- [x] Re-parent `M_Orb_Air_Ring` → `M_Shape_Master` (list: `M_Orb_Frame_Air`; refs: `Orb_Air`, 1 Unused)
- [x] Re-parent `M_Orb_Water_Ring` → `M_Shape_Master` (list: `M_Orb_Frame_Water`; refs: `Orb_Water`, 1 Unused)

### 1C. Update Existing Standalone Special-Shader Materials in Place (9 Materials)
- [x] Update `M_Coolant` (`Elemento/Coolant`, list: `M_Coolant_Water`; refs: `CoolantPool`)
- [x] Update `M_Coolant_Float` (`Elemento/Coolant`; refs: `CoolantPool_Float`)
- [x] Update `M_Crack` (`Elemento/CrackOverlay`; switched from legacy to current `CrackOverlay.shader`)
- [x] Update `M_Crack_Worn` (`Elemento/CrackOverlay`; switched from legacy to current `CrackOverlay.shader`)
- [x] Update `M_Wind` (`Elemento/DashZone`; refs: `GustLane`, `UpdraftFan`)
- [x] Update `M_Conveyor` (`Elemento/DashZone`; refs: `ConveyorPanel`, `ConveyorPanel_Wall`)
- [x] Update `M_OrbCore_Fire` (`Elemento/OrbCore`; refs: `Orb_Fire`)
- [x] Update `M_OrbCore_Air` (`Elemento/OrbCore`; refs: `Orb_Air`)
- [x] Update `M_OrbCore_Water` (`Elemento/OrbCore`; refs: `Orb_Water`)

### 1D. Existing Materials Left Untouched (21 Materials — Do Not Edit)
`M_Level_Vapor`, `M_Cyan_Transparant`, `M_Hazard_Red`, `M_DashZone_Fire`, `M_Shape_Data`, `M_Shape_Diamond`, `M_Shape_Earth`, `M_Shape_Ice`, `M_Shape_Pink`, `M_Shape_R`, `M_Orb_Fire`, `M_Orb_Fire_Core`, `M_Orb_Air_Core`, `M_Orb_Water_Core`, `M_TimeOrb_Core`, `M_TimeOrb_CoreRed`, `M_TimeOrb_Cyan`, `M_TimeOrb_DarkRed`, `M_TimeOrb_Gold`, `M_TimeOrb_Mist`, `M_TimeOrb_Red`.

---

## Phase 2 — All Other New Materials & TracePulse Shader

### 2A. New World Terrain Variants (`Assets/ART/Materials/Level/`, 9 Materials)
- [x] Create `M_Level_Tutorial_Walls` (Variant of `M_Level_Walls_Master`, cold neon grey per user decision)
- [x] Create `M_Level_Fire_Walls` (Variant of `M_Level_Walls_Master`)
- [x] Create `M_Level_Earth_Walls` (Variant of `M_Level_Walls_Master`; name per 3B)
- [x] Create `M_Level_Air_Walls` (Variant of `M_Level_Walls_Master`)
- [x] Create `M_Level_Water_Walls` (Variant of `M_Level_Walls_Master`)
- [x] Create `M_Level_Aether_Walls` (Variant of `M_Level_Walls_Master`)
- [x] Create `M_Level_Aether` (Variant of `M_Level_Master`)
- [x] Create `M_Ledge_Aether` (Variant of `M_Ledge_Master`)
- [x] Create `M_OneWay_Aether` (Variant of `M_OneWay_Master`)

### 2B. New Parkour, Safe & Hazard Materials (`Assets/ART/Materials/Level/`, 4 Materials)
- [x] Create `M_Parkour_Yellow` (Variant of `M_Level_Walls_Master`)
- [x] Create `M_Shape_Parkour_Yellow` (Variant of `M_Shape_Master`)
- [x] Create `M_Shape_Safe_Green` (Variant of `M_Shape_Master`)
- [x] Create `M_Shape_Hazard_Red` (Variant of `M_Shape_Master`; new per 3B)

### 2C. New Interactable & Special Shader Materials (`Assets/ART/Materials/Level/`, 6 Materials)
- [x] Create `M_IceSurface` (Variant of `M_Level_Master`)
- [x] Create `M_Polarity_Electric` (Variant of `M_Level_Master`)
- [x] Create `M_Polarity_Flip` (Variant of `M_Level_Master`)
- [x] Create `M_Shape_EarthPad` (Variant of `M_Shape_Master`)
- [x] Create `M_DashZone_Boost` (`Elemento/DashZone`)
- [x] Create `M_DashZone_Hold` (`Elemento/DashZone`, lime `_Color` + orange `_TailColor` per 3C)

### 2D. New 2.5D Prop Materials & TracePulse Shader (`Assets/ART/Materials/Props/` + `Assets/ART/Shaders/Props/`, 25 Materials + 1 Shader)
- [x] Create `M_BG_Wireframe_Tutorial` (Variant of `M_BG_Wireframe_Master`)
- [x] Create `M_BG_Wireframe_Fire` (Variant of `M_BG_Wireframe_Master`)
- [x] Create `M_BG_Wireframe_Earth` (Variant of `M_BG_Wireframe_Master`; name per 3B)
- [x] Create `M_BG_Wireframe_Air` (Variant of `M_BG_Wireframe_Master`)
- [x] Create `M_BG_Wireframe_Water` (Variant of `M_BG_Wireframe_Master`)
- [x] Create `M_BG_Wireframe_Aether` (Variant of `M_BG_Wireframe_Master`)
- [x] Create `M_BG_Deep_Tutorial` (Variant of `M_BG_Deep_Master`)
- [x] Create `M_BG_Deep_Fire` (Variant of `M_BG_Deep_Master`)
- [x] Create `M_BG_Deep_Earth` (Variant of `M_BG_Deep_Master`; name per 3B)
- [x] Create `M_BG_Deep_Air` (Variant of `M_BG_Deep_Master`)
- [x] Create `M_BG_Deep_Water` (Variant of `M_BG_Deep_Master`)
- [x] Create `M_BG_Deep_Aether` (Variant of `M_BG_Deep_Master`)
- [x] Create `M_FG_Line` (`EKA87/NeonLine`)
- [x] Create `M_BG_Line_Tutorial` (`EKA87/NeonLine`, world Mid edge colour per 3C)
- [x] Create `M_BG_Line_Fire` (`EKA87/NeonLine`)
- [x] Create `M_BG_Line_Earth` (`EKA87/NeonLine`)
- [x] Create `M_BG_Line_Air` (`EKA87/NeonLine`)
- [x] Create `M_BG_Line_Water` (`EKA87/NeonLine`)
- [x] Create `M_BG_Line_Aether` (`EKA87/NeonLine`)
- [x] Create shader `Assets/ART/Shaders/Props/TracePulse.shader` (`Elemento/Props/TracePulse`, hand-written HLSL, SRP Batcher friendly, `_Color`, `_DashLength`, `_Gap`, `_Speed`, `_Core`)
- [x] Create `M_TracePulse_Tutorial` (`Elemento/Props/TracePulse`, Mid edge × 2.5, max 1.4)
- [x] Create `M_TracePulse_Fire` (`Elemento/Props/TracePulse`)
- [x] Create `M_TracePulse_Earth` (`Elemento/Props/TracePulse`)
- [x] Create `M_TracePulse_Air` (`Elemento/Props/TracePulse`)
- [x] Create `M_TracePulse_Water` (`Elemento/Props/TracePulse`)
- [x] Create `M_TracePulse_Aether` (`Elemento/Props/TracePulse`)

---

## Phase 3 — Tools, 6 Test Props & `PropsTest.unity` (STOP FOR USER OK)

### 3A. Data, Runtime & Editor Tools (`Assets/Scripts/Props/`, `Assets/Scripts/Props/Editor/`, `Assets/Data/Props/`)
- [x] `PropWorldPalette` ScriptableObject + `Assets/Data/Props/PropWorldPalette.asset` (all 6 worlds: Frame/Mid, Far, Line, TracePulse, FG, fog colour)
- [x] `PropRecipe` ScriptableObject (shape type, sizes, counts, spacing, band, world, effects)
- [x] `PropGenerator` (builds procedural mesh/children from recipe, assigns palette materials, no colliders, layer `Props` = 9)
- [x] `Elemento/Prop Forge` Editor window (recipe picker, preview list, confirm dialog, skip existing prefabs)
- [x] Scatter brush inside Prop Forge (paints under `PROPS_SCATTER`, random Z in band, scale/rotation ranges, click-only)
- [x] `DepthTint` (MaterialPropertyBlock blend toward world fog colour by Z)
- [x] `ForegroundFade` (MaterialPropertyBlock drop `_FillAlpha` & edge alpha to `0.25` within `2.5 u` of ball)
- [x] `LEDBlink` (random / chase / binary patterns, zero alloc)
- [x] `PropSpin` (constant rotation, axis + speed, zero alloc)
- [x] `PropDrift` (bob / drift / upward float, range + speed, zero alloc)
- [x] `GlitchFlicker` (rare far-prop jitter/flicker, zero alloc)
- [x] `FX_SparkArc` prefab (`P_Streak`, short random burst, never looping idle)

### 3B. First 6 Test Props (`Assets/Prefabs/Props/`)
- [x] `BG_RAMStick_Tower` (Far)
- [x] `BG_CapacitorPillar` (Far)
- [x] `BG_QFPChip` (Mid)
- [x] `BG_RibbonCable_Bundle` (Mid)
- [x] `BG_HeatsinkWall` (Far)
- [x] `FG_ChassisPost` (FG)

### 3C. Test Scene (`Assets/Scenes/Tests/PropsTest.unity`)
- [x] Build `PropsTest.unity` with parallax bands (FG/Frame/Mid/Far/Floor), palette switcher for all 6 worlds, `DepthTint`, `ForegroundFade` around ball, and side-by-side comparison of `DashHold`, `FireJet`, `BouncePad`, active `CheckPoint`, and `DashWall_Cracked`
- [x] **User visual review & approval before Phase 4** *(approved with changes — see Decisions from the user)*

---

## Phase 4 — Remaining Shared Props (`Assets/Prefabs/Props/`)

### Far (Z +20 to +48)
- [x] `BG_ChipMonolith` (+ `_B`)
- [x] `BG_CPUFan_Giant` (+ `_B`)
- [x] `BG_FloatingWireCube_S`
- [x] `BG_FloatingWireCube_M`
- [x] `BG_FloatingWireCube_L`
- [x] `BG_FloatingWireCube_Nested`
- [x] `BG_DataPyramid_S`
- [x] `BG_DataPyramid_M`
- [x] `BG_DataPyramid_L` *(user addition)*
- [x] `BG_PyramidCluster_A` / `_B` *(user addition)*
- [x] `BG_PyramidStack_A` / `_B` *(user addition)*
- [x] `BG_ServerTower_LED_A` / `_B` *(user addition)*
- [x] `BG_ServerTower_Cluster_A` / `_B` *(user addition)*
- [x] `BG_HorizonGlow_A` / `_B` *(user addition)*

### Floor (below KillY, Z +10 to +50)
- [x] `BG_DataGrid_FloorPlane` (+ `_B`)
- [x] `BG_PCB_FloorTiles_A` / `_B` *(user addition)*
- [x] `FX_GlowPool_A` / `_B` *(user addition — landmark/hazard/portal fake reflection only)*

### Mid (Z +6 to +20)
- [x] `BG_ServerRack_Tall`
- [x] `BG_ServerRack_Wide`
- [x] `BG_Resistor` (+ `_B`)
- [x] `BG_InductorRing` (+ `_B`)
- [x] `BG_LEDRow` (+ `_B`)
- [x] `BG_CircuitTrace_Wall`
- [x] `BG_CircuitTrace_Floor`
- [x] `BG_CircuitBoard_Panel_A` / `_B` *(user addition)*
- [x] `BG_NodeFlare_A` / `_B` *(user addition)*
- [x] `BG_ChipPedestal_A` / `_B` *(user addition)*
- [x] `BG_Conduit_Bundle_A` / `_B` *(user addition)*
- [x] `BG_ElementVein_A` / `_B` *(user addition)*

### Frame (Z +3 to +6)
- [x] `BG_TrussPillar` (+ `_B`)
- [x] `BG_SupportBeam` (+ `_B`)

### Foreground (Z -4 to -10)
- [x] `FG_CornerBracket`
- [x] `FG_CabinetFrame`
- [x] `FG_CableSwoop` (+ `_B`)
- [x] `FG_CapacitorEdge` (+ `_B`)
- [x] `FG_HeatsinkCorner` (+ `_B`)
- [x] `FG_PinHeader` (+ `_B`) *(flag if it reads as spikes)*

### Phase 4 Verification
- [x] Tune master materials (`M_Level_Master`, `M_BG_Wireframe_Master`, `M_BG_Deep_Master`)
- [x] Update tools (no `DepthTint` by default, `Batching Static` on static props, Scatter brush `Max per band` = 40 + live count)
- [x] Measure `PropsTest` draw calls (Batches / SetPass) & frame time before and after Phase 4
- [x] Add one prop using each of `LEDBlink`, `PropSpin`, `PropDrift`, `GlitchFlicker`, `FX_SparkArc` to `PropsTest` & confirm 0 GC alloc/frame
- [x] Test Scatter brush once in `PropsTest`

---

## Phase 5 — World Signature Props (`Assets/Prefabs/Props/<World>/`, 24 Prefabs)

### Tutorial (Dead PC)
- [x] `BG_DeadRack_Unlit`
- [x] `BG_BrokenBusLine`
- [x] `BG_LooseCable_Spark`
- [x] `BG_DistantGuideFrame`

### W1 Fire (`OVERHEAT.SYS`)
- [x] `BG_Heatsink_Fins`
- [x] `BG_ThermalPipe_Vertical`
- [x] `BG_HeatRise_Curtain`
- [x] `BG_WarningBar_Frame`

### W2 Earth (`DEFENDER.BIN`)
- [x] `BG_DrivePlatter_Ring`
- [x] `BG_HeavyMonolith_Stack`
- [x] `BG_SecurityGate_Frame`
- [x] `BG_Pillar_Cracked`

### W3 Air (`FAN.DRV`)
- [x] `BG_VentGrate_Slats`
- [x] `BG_CoolingFan_BladeHub`
- [x] `BG_AirflowStream`
- [x] `BG_FloatingRack_Open`

### W4 Water (`CACHE_PURGE.BAT`)
- [x] `BG_CoolantPipe_Bend`
- [x] `BG_CoolantTank_Column`
- [x] `BG_FrostCrystal_Slab`
- [x] `BG_Cascade_Strip`

### W5 Aether (`BSOD.SYS`)
- [x] `BG_NestedHypercube`
- [x] `BG_CoreBus_Radiator`
- [x] `BG_GlitchFrame_Wire`
- [x] `BG_InvertedTower`

### Optional (Skipped per user decision)
- [~] `PowerOnSequence` *(skipped — Tutorial dark-to-grey progression will be its own task)*

---

## Open Design Questions (Track in Every Phase Report)
1. **DashHold vs FireJet / BouncePad / CheckPoint:** Verify in `PropsTest` that lime+orange `M_DashZone_Hold` reads distinctly next to `FireJet`, `BouncePad`, and active `CheckPoint`.
2. **`M_DashZone_Boost` vs `M_Level_Fire` & `M_Wind` vs `M_Level_Air`:** Close hues; verify motion separates them clearly.
3. **Aether edges vs Hazard magenta:** `(1.35, 0.18, 2.40)` sits near `(2.30, 0.10, 1.85)` in W5.
4. **Tutorial ledges:** updated to `(0.95, 1.05, 1.25)` (was `(0.38, 0.44, 0.54)`); verify readability for a first-time player.

---

- [x] **Props task closed** *(2026-12-12: material variant overrides reverted, props darkened & capped, `FX_SparkArc` capped to ~2.5 HDR, SRP Batcher fixed to 346/349 `NeonGrid` prop draws compatible and SetPass 129 → 78, verified in `PropsTest` Play mode across all 6 palettes with 0 errors / 0 warnings.)*
