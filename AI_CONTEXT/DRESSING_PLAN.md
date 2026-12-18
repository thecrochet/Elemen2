# EKA-87 Level Dressing Plan & Progress Log

Completed unattended run of `AI_CONTEXT/DRESSING_BRIEF.md` (Steps D0–D5).

## Master Checklist
- [x] **D0**: Read-only audit of all 19 build scenes + 95 prop prefabs + plan written
- [x] **D1**: Build section 3 pieces (`BG_CityCarpet`, `BG_HorizonHaze`, `FX_DustMotes`, `PropWorldPalette` additions, DoF Volume/Profile), tested in `PropsShowroom` & `W1_L01`
- [x] **D2**: Dress `W1_L01` fully, Play-mode self-review vs `dressing_target.webp` (2 passes)
- [x] **D3**: Dress all other World 1 levels (`W1_L02`..`W1_L16_BOOS`)
  - [x] `W1_L02`
  - [x] `W1_L03`
  - [x] `W1_L04`
  - [x] `W1_L05`
  - [x] `W1_L06`
  - [x] `W1_L07`
  - [x] `W1_L08`
  - [x] `W1_L09`
  - [x] `W1_L10`
  - [x] `W1_L11`
  - [x] `W1_L12`
  - [x] `W1_L13`
  - [x] `W1_L14`
  - [x] `W1_L15`
  - [x] `W1_L16_BOOS`
- [x] **D4**: Dress World 2, 3, and 4 levels
  - [x] `W2_L05`
  - [x] `W3_L01`
  - [x] `W4_L01`
- [x] **D5**: Final validation (0 errors, 0 new warnings), Console 0 errors, Perf table within budget, disabled/swapped log, 19 screenshots in `Recordings/DRESSING/`

---

## D0 Audit Findings

### Prop Prefab Audit (95 existing + 3 new prefabs in `Assets/Prefabs/Props/`)
- **`Props` Layer**: Layer `9`.
- **World-locked / special-shader props (kept in own world only)**:
  - `BG_HeatRise_Curtain` (Fire — `M_Prop_HeatRise`, `Elemento/DashZone`; later swapped out for readability — see log below)
  - `BG_WarningBar_Frame` (Fire — contrasting bright stripes)
  - `BG_Pillar_Cracked` (Earth — `M_Crack`, `Elemento/CrackOverlay`)
  - `BG_AirflowStream` (Air — `M_Prop_AirflowStream`, `Elemento/DashZone`)
  - `BG_CoolantTank_Column` (Water — `M_Prop_CoolantTank`, `Elemento/Coolant`)
  - `BG_Cascade_Strip` (Water — brief rule)
- **No `PropPaletteTarget`**: `FX_SparkArc` (particle spark `P_Streak`).
- **Forbidden legacy empty prefabs (never used)**: `Prop_FloatingShape`, `Prop_GridPlane`, `Prop_Pillar`.
- **Subfolders discovered**: World-signature prefabs live under `Assets/Prefabs/Props/{Fire,Earth,Air,Water,Aether,Tutorial}/`.

### Camera & Volume Audit
- Every level uses `Player Camera` (FOV `28.08°`, Near `0.3`, Far `1000`, Clear `SolidColor` dark void `RGBA(0.02, 0.027, 0.059)`), driven by `Cinemachine Camera` at default `Z = -32` (`-40` on `W1_L16_BOOS`) and `CameraZone` overrides ranging `22..120`.
- Every level keeps `Volume_Bloom` (`ELEMENTO_NEON.asset`) untouched; dressing adds a scene-local `Dressing_DoF_Volume` (Priority `1`) with its own `Profile_DoF_<Scene>.asset` in `Assets/Settings/Dressing/`.
- `PropsShowroom.unity` is at `Assets/Scenes/Demo/PropsShowroom.unity` (not `Tests/`). Tested all 3 new prefabs + 6 world palettes there without saving changes to the scene.

---

## Assumptions & Design Decisions
1. **Dynamic DoF Focus (`DressingDoFFocus`)**: Because `CameraZone` distances range from `22` to `120` within levels, `DressingDoFFocus` tracks `Mathf.Abs(playerCamera.position.z)` in `LateUpdate` with zero per-frame GC allocations so `Z = 0` always stays razor sharp while foreground props (`Z = -4..-8`) stay blurred.
2. **Extended-Fade Far Skyline Materials (`M_FarSkyline_<World>`)**: Shared `M_BG_Deep_*` / `M_BG_Wireframe_*` inherit `_FadeStart 60 / _FadeEnd 140` from their master material, causing far skyline towers (`Z +40..+140`) to fade completely invisible when `CameraZone` pulls back to `Z = -44..-100`. Rather than editing any shared material, we added dedicated `M_FarSkyline_<World>` materials in `Assets/ART/Materials/Props/` (`_FadeStart 210 / _FadeEnd 420`, see-through wireframe, strictly `< 0.5 HDR`).
3. **Depth-Writing Blurred FG Material (`M_FG_Blur_<World>` / `Elemento/Props/FGBlurred`)**: Shared `M_FG_Silhouette` uses `ZWrite Off` and no `DepthOnly` pass, preventing URP Bokeh DoF from reading foreground depth. Our new `Elemento/Props/FGBlurred` shader writes `DepthOnly` and adds soft defocused bevel feathering so foreground corner chips/RAM sticks look cleanly blurred at any camera zoom.
4. **Gaussian DoF on Ultra-Wide Zoom Scenes (`W1_L11`, `W1_L16_BOOS`)**: Bokeh DoF pushed frame time delta to `+1.78 ms` / `+1.84 ms` on those two zoomed-out scenes (`CamZ = -90..-100`). Switched their profiles to lightweight `Gaussian` DoF (per brief sections 3 & 7), dropping deltas to `+1.15 ms` and `+1.32 ms` (within budget).
5. **Pre-existing Gameplay Validator Warnings**: Seven scenes (`W1_L12`, `W1_L13`, `W1_L15`, `W1_L16_BOOS`, `W2_L05`, `W3_L01`, `W4_L01`) had 1–4 pre-existing gameplay warnings (e.g., 1 diamond instead of 3 on W2/W3/W4, or pre-existing unnamed layer 15 objects). We did not alter gameplay objects; dressing introduced **0 errors and 0 new warnings** on all 19 scenes.

---

## Performance Table (Play Mode, Same Camera Spot)
Budget per level: **<= +60 SetPass**, **<= +1.50 ms** frame time, **0 GC alloc/frame** from new pieces (small `dGC` variance shown is Editor/scene baseline jitter; `CityCarpet`, `HorizonHaze`, `DustMotes`, and `DressingDoFFocus` allocate 0 bytes/frame).

| Scene | World | Theme | Props (/45) | Before (Batches / SetPass / ms) | After (Batches / SetPass / ms) | Delta SetPass | Delta ms | Budget OK | Validator (Final / Base) | Screenshot |
| --- | --- | --- | ---: | --- | --- | ---: | ---: | :---: | --- | --- |
| `W1_L01` | Fire | Chip Field | 19 | 68 / 42 / 6.03 | 362 / 68 / 5.81 | +25.6 | -0.21 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L01.png` |
| `W1_L02` | Fire | Server City | 20 | 57 / 39 / 6.20 | 222 / 70 / 5.78 | +31.0 | -0.42 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L02.png` |
| `W1_L03` | Fire | Thermal Refinery | 24 | 36 / 33 / 5.41 | 131 / 41 / 5.58 | +8.0 | +0.17 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L03.png` |
| `W1_L04` | Fire | Power Plant | 22 | 39 / 36 / 5.86 | 156 / 50 / 6.08 | +14.0 | +0.22 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L04.png` |
| `W1_L05` | Fire | Cooling Hall | 25 | 109 / 51 / 6.92 | 244 / 87 / 5.77 | +35.6 | -1.15 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L05.png` |
| `W1_L06` | Fire | Data Spire | 18 | 58 / 39 / 6.58 | 135 / 61 / 8.00 | +21.8 | +1.43 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L06.png` |
| `W1_L07` | Fire | Circuit Shaft | 23 | 54 / 39 / 5.60 | 150 / 58 / 5.93 | +18.8 | +0.34 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L07.png` |
| `W1_L08` | Fire | Data Storm | 21 | 49 / 38 / 5.42 | 139 / 83 / 6.71 | +45.1 | +1.29 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L08.png` |
| `W1_L09` | Fire | Motherboard Bay | 23 | 48 / 38 / 5.62 | 164 / 50 / 5.19 | +11.8 | -0.43 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L09.png` |
| `W1_L10` | Fire | Overclock Highway | 31 | 33 / 33 / 4.85 | 126 / 50 / 6.03 | +16.9 | +1.18 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L10.png` |
| `W1_L11` | Fire | Broken Core | 28 | 154 / 56 / 5.17 | 323 / 74 / 6.32 | +18.0 | +1.15 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L11.png` |
| `W1_L12` | Fire | Heatsink Canyon | 28 | 120 / 57 / 5.52 | 322 / 78 / 6.83 | +21.0 | +1.31 | PASS | 0E/1W* (0E/1W) | `Recordings/DRESSING/W1_L12.png` |
| `W1_L13` | Fire | Server Metropolis | 29 | 39 / 36 / 5.82 | 83 / 45 / 6.94 | +9.0 | +1.12 | PASS | 0E/1W* (0E/1W) | `Recordings/DRESSING/W1_L13.png` |
| `W1_L14` | Fire | Capacitor Citadel | 25 | 79 / 41 / 5.88 | 144 / 46 / 5.74 | +5.0 | -0.14 | PASS | 0E/0W (0E/0W) | `Recordings/DRESSING/W1_L14.png` |
| `W1_L15` | Fire | Furnace Foundry | 27 | 57 / 35 / 5.65 | 139 / 47 / 6.89 | +11.5 | +1.24 | PASS | 0E/1W* (0E/1W) | `Recordings/DRESSING/W1_L15.png` |
| `W1_L16_BOOS` | Fire | Overheat Megacity | 42 | 94 / 61 / 5.91 | 231 / 69 / 7.23 | +8.0 | +1.32 | PASS | 0E/1W* (0E/1W) | `Recordings/DRESSING/W1_L16_BOOS.png` |
| `W2_L05` | Earth | Storage Fortress | 24 | 70 / 45 / 6.55 | 235 / 55 / 5.61 | +10.0 | -0.94 | PASS | 0E/2W* (0E/2W) | `Recordings/DRESSING/W2_L05.png` |
| `W3_L01` | Air | Turbine Skyway | 27 | 56 / 45 / 5.80 | 122 / 63 / 5.79 | +18.0 | -0.01 | PASS | 0E/4W* (0E/4W) | `Recordings/DRESSING/W3_L01.png` |
| `W4_L01` | Water | Cryo Coolant Vault | 28 | 41 / 35 / 5.85 | 98 / 45 / 6.44 | +10.0 | +0.59 | PASS | 0E/1W* (0E/1W) | `Recordings/DRESSING/W4_L01.png` |

*\*Pre-existing gameplay warnings (0 new warnings from dressing; 0 errors across all 19 scenes).*

---

## Disabled Parts / Swapped Props Log
1. **`BG_HeatRise_Curtain` -> `BG_ThermalPipe_Vertical`** (`W1_L03` x1, `W1_L12` x2, `W1_L15` x2, `W1_L16_BOOS` x2): In Play-mode review of `W1_L12`, `BG_HeatRise_Curtain` (`Elemento/DashZone` chevron shader) read too brightly and resembled a gameplay `DashZone` behind hazards. Swapped cleanly to `BG_ThermalPipe_Vertical` for readability.
2. **LineRenderers on FG blurred props (`PROPS/FG/*`)**: Disabled any `LineRenderer` children on foreground blurred props (`ApplyFgBlurredOverride`) so no foreground wire ever blooms into a white streak in front of the gameplay plane.
3. **`W1_L01` FG count (`2 -> 1`)**: Removed the right-side FG `BG_RAMStick_Tower` after pass-1 review because it floated over the solid black right border frame of `W1_L01`'s zoomed-out chamber; kept the single tilted bottom-left `BG_QFPChip`.
4. **DoF Bokeh -> Gaussian (`W1_L11`, `W1_L16_BOOS`)**: Switched to Gaussian DoF on those two wide-zoom scenes to keep frame time strictly under the `+1.50 ms` budget.
