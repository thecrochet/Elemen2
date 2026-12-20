# Pre-Submit Visual / Bloom & Playable Levels Audit

Read-only audit run via `unity-pipeline` against Unity 6000.3.23f1 (`HUB.unity` + Build Settings playable levels `W0_Tutorial` through `W1_L16`). No project assets, scenes, prefabs, scripts, or settings were modified.

---

## Executive Summary (Action Items Before Fellowship Build)

1. **BLOCKER — `W1_L16` `NextSceneName` typo:** `LevelManager.NextSceneName` is set to `"W1_CINE_ENDIING"` (double `I`), while Build Settings has `Assets/Scenes/Levels/World1_Fire/W1_CINE_ENDING.unity`. Completing `W1_L16` will fail to load the ending cinematic unless fixed to `"W1_CINE_ENDING"` (or cleared to `""` so it falls through to the next Build Settings scene).
2. **Unnamed Layer 15 warnings (4 scenes):** `W1_L12` (4 objects), `W1_L13` (16 objects), `W1_L15` (12 objects), and `W1_L16` (6 objects) have objects on unnamed layer 15 (saws / visuals).
3. **`HUB.unity` real Z-fighting overlaps (25 of 30 pairs):** 5 pairs are intentional `CPU_Faces` Dark/Lit toggles; the remaining 25 pairs are real overlaps (worst offenders: `Fire_Tower_1/2/3` with 4.00–7.00 overlap, `Socket_Plus_X`/`Socket_Ring` at 1.00, `Chip_Water`/`Water_River_3` at 0.95).
4. **Volume / Bloom consistency:** All three gameplay/HUB Volumes (`LevelCore/Volume_Bloom`, `World1_VolumeProfile`, `HUB/Global Volume`) share the exact same profile (`Assets/Settings/ELEMENTO_NEON.asset`: Bloom active, Threshold `1`, Intensity `0.8`, Scatter `0.6`, Tint white default, HQ Filtering `False`, no Tonemapping, no Color Adjustments). Note that `Profile_DoF_*.asset` (19 assets under `Assets/Settings/Dressing/`) currently have **0** Volume components (empty profiles).

---

## 1. Global Volume & Bloom Settings Audit

### Prefab & HUB Volume References

| Source | GameObject | Active / Enabled | Global / Priority / Weight | Referenced `VolumeProfile` Asset |
|---|---|---|---|---|
| `Assets/Prefabs/Managers/LevelCore.prefab` | `Volume_Bloom` | Active / Enabled | Global / `0` / `1` | `Assets/Settings/ELEMENTO_NEON.asset` |
| `Assets/Prefabs/Worlds/World1_Fire/World1_VolumeProfile.prefab` | `World1_VolumeProfile` | Active / Enabled | Global / `0` / `1` | `Assets/Settings/ELEMENTO_NEON.asset` |
| `Assets/Scenes/Hub/HUB.unity` | `Global Volume` | Active / Enabled | Global / `0` / `1` | `Assets/Settings/ELEMENTO_NEON.asset` |

### All `VolumeProfile` Assets Under `Assets/` (Excluding `Legacy/` & `ThirdParty/`)

27 `VolumeProfile` `.asset` files found. Values marked `(OVR)` have `overrideState = true`; `(def)` use the URP default.

| Asset Path | Bloom Enabled | Threshold | Intensity | Scatter | Tint | High Quality Filtering | Tonemapping | Color Adjustments | Other Overrides |
|---|---|---|---|---|---|---|---|---|---|
| `Assets/Settings/ELEMENTO_NEON.asset` | Yes (`active=True`) | `1` (OVR) | `0.8` (OVR) | `0.6` (OVR) | `RGBA(1, 1, 1, 1)` (def) | `False` (def) | None | None | None |
| `Assets/Settings/DefaultVolumeProfile.asset` | Yes (`active=True`) | `0.9` (OVR) | `0` (OVR) | `0.7` (OVR) | `RGBA(1, 1, 1, 1)` (OVR) | `False` (OVR) | Active: Mode=`None` (OVR) | Active: Exp=`0`, Con=`0`, Filt=`RGBA(1,1,1,1)`, Hue=`0`, Sat=`0` (all OVR) | 16 default URP overrides (Vignette, DoF, MotionBlur, CA, etc.) |
| `Assets/Settings/SampleSceneProfile.asset` | Yes (`active=True`) | `1` (OVR) | `0.25` (OVR) | `0.5` (OVR) | `RGBA(1, 1, 1, 1)` (def) | `True` (OVR) | Active: Mode=`Neutral` (OVR) | None | `MotionBlur(False)`, `Vignette(True)` |
| `Assets/Cinematics/Ending/EKA87_Ending_Volume.asset` | Yes (`active=True`) | `0.9` (OVR) | `1.2` (OVR) | `0.65` (OVR) | `RGBA(1, 1, 1, 1)` (OVR) | `False` (OVR) | None | None | None |
| `Assets/Cinematics/intro/EKA87_Teaser_Volume.asset` | Yes (`active=True`) | `0.9` (OVR) | `1.2` (OVR) | `0.65` (OVR) | `RGBA(1, 1, 1, 1)` (OVR) | `False` (OVR) | None | None | None |
| `Assets/Cinematics/SnowLab/EKA87_SnowLab_Volume.asset` | Yes (`active=True`) | `0.9` (OVR) | `1.2` (OVR) | `0.65` (OVR) | `RGBA(1, 1, 1, 1)` (OVR) | `False` (OVR) | None | None | None |
| `Assets/Cinematics/SnowLab_2/EKA87_SnowLab_Volume.asset` | Yes (`active=True`) | `0.9` (OVR) | `1.2` (OVR) | `0.65` (OVR) | `RGBA(1, 1, 1, 1)` (OVR) | `False` (OVR) | None | None | None |
| `Assets/Cinematics/Teaser/EKA87_Teaser_Volume.asset` | Yes (`active=True`) | `0.9` (OVR) | `1.2` (OVR) | `0.65` (OVR) | `RGBA(1, 1, 1, 1)` (OVR) | `False` (OVR) | None | None | None |
| `Assets/Settings/Dressing/Profile_DoF_W1_L01.asset` .. `Profile_DoF_W1_L15.asset` (15 assets) | No (`<none>`) | — | — | — | — | — | None | None | None (empty profile) |
| `Assets/Settings/Dressing/Profile_DoF_W1_L16_BOOS.asset` | No (`<none>`) | — | — | — | — | — | None | None | None (empty profile) |
| `Assets/Settings/Dressing/Profile_DoF_W2_L05.asset` | No (`<none>`) | — | — | — | — | — | None | None | None (empty profile) |
| `Assets/Settings/Dressing/Profile_DoF_W3_L01.asset` | No (`<none>`) | — | — | — | — | — | None | None | None (empty profile) |
| `Assets/Settings/Dressing/Profile_DoF_W4_L01.asset` | No (`<none>`) | — | — | — | — | — | None | None | None (empty profile) |

**Notes:**
- `ELEMENTO_NEON.asset` has `Bloom.highQualityFiltering = False` (default) and no `Tonemapping` override (falls back to `DefaultVolumeProfile.asset`, which has `Tonemapping.mode = None`).
- All 5 cinematic volumes use identical Bloom values (`Threshold=0.9`, `Intensity=1.2`, `Scatter=0.65`, `HQ=False`).
- All 19 `Assets/Settings/Dressing/Profile_DoF_*.asset` profiles contain zero components.

---

## 2. Playable Build Settings Levels Validation (`W0_Tutorial` + `W1_L01`–`W1_L16`)

Every scene was opened read-only (`OpenSceneMode.Single`) and checked with `ElementoLevelValidator.Run()` plus direct inspection of `LevelManager`, `LevelStart`, `LevelGoal`, `Diamond`, `PowerCard`, and Console load logs.

- **Console errors/warnings on scene load:** `0` across all 17 scenes.
- **`LevelStart` / `LevelGoal`:** Present (`1` / `1`) in all 17 scenes.
- **Off-Z gameplay objects:** `0` across all 17 scenes.
- **Duplicate / loose `PowerCard` outside `LevelCore`:** `0` across all 17 scenes (every scene has exactly 1 at `LevelCore/PowerCard`).
- **Star time ordering (`0 < 3★ < 2★ < 1★`):** Valid in all 17 scenes (`EnableStars=False` on `W0_Tutorial`, `True` on `W1_L01`–`W1_L16`).

| Scene | NextSceneName | Level # | Loose PowerCard? | Diamonds | Star Times (3★ / 2★ / 1★) | Validator Issues |
|---|---|---|---|---|---|---|
| `W0_Tutorial` | `"HUB"` | `0 / 20` | No (`LevelCore/PowerCard`) | `0` `[]` | `7 / 12 / 30` (`EnableStars=False`) | **Warn:** 0 Diamonds (expected for tutorial) |
| `W1_L01` | `""` *(next in Build)* | `1 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `3 / 4 / 8` | None (0 err, 0 warn) |
| `W1_L02` | `""` *(next in Build)* | `2 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `4.5 / 6.5 / 13` | None (0 err, 0 warn) |
| `W1_L03` | `""` *(next in Build)* | `3 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `6.5 / 8.5 / 17` | None (0 err, 0 warn) |
| `W1_L04` | `""` *(next in Build)* | `4 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `5 / 6.5 / 13` | None (0 err, 0 warn) |
| `W1_L05` | `""` *(next in Build)* | `5 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `17.5 / 24 / 48` | None (0 err, 0 warn) |
| `W1_L06` | `""` *(next in Build)* | `6 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `13.5 / 18.5 / 37` | None (0 err, 0 warn) |
| `W1_L07` | `""` *(next in Build)* | `7 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `17 / 23.5 / 47` | None (0 err, 0 warn) |
| `W1_L08` | `""` *(next in Build)* | `8 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `7.5 / 10.5 / 21` | None (0 err, 0 warn) |
| `W1_L09` | `""` *(next in Build)* | `9 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `12.5 / 17 / 34` | None (0 err, 0 warn) |
| `W1_L10` | `""` *(next in Build)* | `10 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `22.5 / 31.5 / 63` | None (0 err, 0 warn) |
| `W1_L11` | `""` *(next in Build)* | `11 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `19 / 26.5 / 53` | None (0 err, 0 warn) |
| `W1_L12` | `""` *(next in Build)* | `12 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `20 / 27.5 / 55` | **Warn:** 4 objects on unnamed layer 15 (first: `Visual`) |
| `W1_L13` | `""` *(next in Build)* | `13 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `22 / 30.5 / 61` | **Warn:** 16 objects on unnamed layer 15 (first: `1.117 Saw_117`) |
| `W1_L14` | `""` *(next in Build)* | `14 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `21.5 / 30 / 60` | None (0 err, 0 warn) |
| `W1_L15` | `""` *(next in Build)* | `15 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `28.5 / 39.5 / 79` | **Warn:** 12 objects on unnamed layer 15 (first: `Visual`) |
| `W1_L16` | **`"W1_CINE_ENDIING"`** *(TYPO!)* | `16 / 16` | No (`LevelCore/PowerCard`) | `3` `[0,1,2]` | `42 / 58.5 / 117` | **Warn:** 6 objects on unnamed layer 15 (first: `1.138 Saw_138`); **CRITICAL:** `NextSceneName` typo (`W1_CINE_ENDIING` vs `W1_CINE_ENDING`) |

---

## 3. `HUB.unity` Block Overlap Breakdown (30 Pairs)

Read-only scan via `ElementoBlockOverlapChecker.Scan` on `Assets/Scenes/Hub/HUB.unity` returned **30** overlapping solid `Elemento/NeonGrid` pairs.

### A. Intentional Dark / Lit Toggles — 5 Pairs (Safe to Ignore)

All 5 pairs are under `CPU_Faces/` where both the Dark and Lit face meshes are active in Edit Mode and toggled mutually exclusively at runtime.

| # | Object A | Object B | Front Z | Overlap |
|---|---|---|---|---|
| 1 | `CPU_Faces/Face_Core_Dark` | `CPU_Faces/Face_Core_Lit` | `-3` | `0.10` |
| 16 | `CPU_Faces/Face_Fire_Lit` | `CPU_Faces/Face_Fire_Dark` | `-3` | `0.10` |
| 19 | `CPU_Faces/Face_Earth_Lit` | `CPU_Faces/Face_Earth_Dark` | `4.01` | `6.00` |
| 23 | `CPU_Faces/Face_Air_Dark` | `CPU_Faces/Face_Air_Lit` | `-4.11` | `6.00` |
| 27 | `CPU_Faces/Face_Water_Dark` | `CPU_Faces/Face_Water_Lit` | `-3` | `0.10` |

### B. Real Z-Fighting Overlaps — 25 Pairs (Need Fixing)

#### High-Visibility Structural Overlaps (5 pairs)
| # | Area | Object A | Object B | Front Z | Overlap |
|---|---|---|---|---|---|
| 15 | Fire | `HUB_LAYOUT/Fire/Fire_Tower_1/Visual` | `HUB_LAYOUT/Fire/Fire_Tower_2/Visual` | `125` | `7.00` |
| 14 | Fire | `HUB_LAYOUT/Fire/Fire_Tower_1/Visual` | `HUB_LAYOUT/Fire/Fire_Tower_3/Visual` | `125` | `4.00` |
| 20 | Fire | `HUB_LAYOUT/Fire/Fire_Tower_3/Visual` | `HUB_LAYOUT/Fire/Fire_Tower_2/Visual` | `125` | `4.00` |
| 5 | Lobby | `HUB_LAYOUT/Lobby/Socket_Plus_X/Visual` | `HUB_LAYOUT/Lobby/Socket_Ring/Visual` | `-6` | `1.00` |
| 17 | Water | `HUB_LAYOUT/Water/Chip_Water/Visual` | `HUB_LAYOUT/Water/Water_River_3/Visual` | `-170` | `0.95` |

#### Secret Room Hood / Floor & Ceiling Seams (4 pairs)
| # | Area | Object A | Object B | Front Z | Overlap |
|---|---|---|---|---|---|
| 2 | Water | `HUB_LAYOUT/Water/SecretD_Hood_N/Visual` | `HUB_LAYOUT/Water/SecretD_Floor_N/Visual` | `-143` | `0.13` |
| 29 | Earth | `HUB_LAYOUT/Earth/SecretB_Hood_N/Visual` | `HUB_LAYOUT/Earth/SecretB_Floor_N/Visual` | `83` | `0.13` |
| 22 | Shop | `HUB_LAYOUT/Shop/SecretE_Ceiling/Visual` | `HUB_LAYOUT/Shop/Shaft_SecretE/Ring_Top_1` | `-64` | `0.08` |
| 30 | Shop | `HUB_LAYOUT/Shop/SecretE_Ceiling/Visual` | `HUB_LAYOUT/Shop/Shaft_SecretE/Ring_Top_3` | `-64` | `0.08` |

#### `Lobby/Shaft_Main` Lines vs Rings (8 pairs, all `0.07` overlap)
| # | Object A | Object B | Front Z | Overlap |
|---|---|---|---|---|
| 6 | `HUB_LAYOUT/Lobby/Shaft_Main/Line_3` | `HUB_LAYOUT/Lobby/Shaft_Main/Ring_Top_2` | `5.925` | `0.07` |
| 7 | `HUB_LAYOUT/Lobby/Shaft_Main/Line_3` | `HUB_LAYOUT/Lobby/Shaft_Main/Ring_Bottom_2` | `5.925` | `0.07` |
| 24 | `HUB_LAYOUT/Lobby/Shaft_Main/Line_2` | `HUB_LAYOUT/Lobby/Shaft_Main/Ring_Top_2` | `5.925` | `0.07` |
| 25 | `HUB_LAYOUT/Lobby/Shaft_Main/Line_2` | `HUB_LAYOUT/Lobby/Shaft_Main/Ring_Bottom_2` | `5.925` | `0.07` |
| 11 | `HUB_LAYOUT/Lobby/Shaft_Main/Line_1` | `HUB_LAYOUT/Lobby/Shaft_Main/Ring_Top_0` | `13.925` | `0.07` |
| 12 | `HUB_LAYOUT/Lobby/Shaft_Main/Line_0` | `HUB_LAYOUT/Lobby/Shaft_Main/Ring_Top_0` | `13.925` | `0.07` |
| 18 | `HUB_LAYOUT/Lobby/Shaft_Main/Line_1` | `HUB_LAYOUT/Lobby/Shaft_Main/Ring_Bottom_0` | `13.925` | `0.07` |
| 28 | `HUB_LAYOUT/Lobby/Shaft_Main/Line_0` | `HUB_LAYOUT/Lobby/Shaft_Main/Ring_Bottom_0` | `13.925` | `0.07` |

#### `Shop/Shaft_SecretE` Lines vs Rings (8 pairs, all `0.08` overlap)
| # | Object A | Object B | Front Z | Overlap |
|---|---|---|---|---|
| 3 | `HUB_LAYOUT/Shop/Shaft_SecretE/Line_1` | `HUB_LAYOUT/Shop/Shaft_SecretE/Ring_Bottom_0` | `-56.075` | `0.08` |
| 4 | `HUB_LAYOUT/Shop/Shaft_SecretE/Line_1` | `HUB_LAYOUT/Shop/Shaft_SecretE/Ring_Top_0` | `-56.075` | `0.08` |
| 21 | `HUB_LAYOUT/Shop/Shaft_SecretE/Line_0` | `HUB_LAYOUT/Shop/Shaft_SecretE/Ring_Bottom_0` | `-56.075` | `0.08` |
| 26 | `HUB_LAYOUT/Shop/Shaft_SecretE/Line_0` | `HUB_LAYOUT/Shop/Shaft_SecretE/Ring_Top_0` | `-56.075` | `0.08` |
| 8 | `HUB_LAYOUT/Shop/Shaft_SecretE/Line_2` | `HUB_LAYOUT/Shop/Shaft_SecretE/Ring_Bottom_2` | `-64.075` | `0.08` |
| 9 | `HUB_LAYOUT/Shop/Shaft_SecretE/Line_3` | `HUB_LAYOUT/Shop/Shaft_SecretE/Ring_Bottom_2` | `-64.075` | `0.08` |
| 10 | `HUB_LAYOUT/Shop/Shaft_SecretE/Line_2` | `HUB_LAYOUT/Shop/Shaft_SecretE/Ring_Top_2` | `-64.075` | `0.08` |
| 13 | `HUB_LAYOUT/Shop/Shaft_SecretE/Line_3` | `HUB_LAYOUT/Shop/Shaft_SecretE/Ring_Top_2` | `-64.075` | `0.08` |
