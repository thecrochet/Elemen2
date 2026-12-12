# ELEMENTO — Level Elements & 2.5D Props Material Master List

**Destination Folder:** `Assets/ART/Materials/Level/`
**Art Direction:** Dark Void + Razor-Sharp Neon Edges (floor-only grid, gridless walls/blocks, holographic wireframe one-ways & background props, smoked obsidian foreground silhouettes).
**Shaders Used (Zero New Shader Code Required):**
- `Elemento/NeonGrid`
- `Elemento/NeonShape`
- `Elemento/DashZone`
- `Elemento/Coolant`
- `Elemento/CrackOverlay`
- `Elemento/OrbCore`
- `EKA87/NeonLine`

---

## 1. Master Parent Materials (8 Materials)

Create these first so all world and mechanic materials inherit shared thickness, glow, blend mode, and void fade via Unity 6 **Material Variants**.

| Material Name | Shader / Parent | Blend & Cull | Key Shared Inspector Values |
| :--- | :--- | :--- | :--- |
| `M_Level_Master` | `Elemento/NeonGrid` | `One / One`, `Cull = Off` | `_FillColor = (0.005, 0.005, 0.008)`, `_EdgeWidth = 0.022`, `_CoreWhite = 0.72`, `_GlowWidth = 0.16`, `_GlowStrength = 0.65`, `_TopBoost = 1.45`, `_GridAmount = 0.22`, `_GridSize = 1`, `_GridWidth = 0.015`, `_BackDim = 0.14`, `_FadeStart = 60`, `_FadeEnd = 140` |
| `M_Level_Walls_Master` | Variant of `M_Level_Master` | Inherited | Overrides **`_GridAmount = 0`** (pure razor-edge dark glass for Walls, Blocks, Ceilings) |
| `M_Ledge_Master` | Variant of `M_Level_Master` | Inherited | Overrides **`_EdgeWidth = 0.042`**, `_GlowWidth = 0.22`, `_GridAmount = 0.14`, `_GridSize = 0.5` |
| `M_OneWay_Master` | Variant of `M_Level_Master` | Inherited | Glowing wireframe pass-through: `_EdgeWidth = 0.016`, `_CoreWhite = 0.55`, `_GlowWidth = 0.10`, `_GlowStrength = 0.45`, `_GridAmount = 0.48`, `_GridSize = 0.5`, `_GridWidth = 0.012`, **`_BackDim = 0.55`** |
| `M_Shape_Master` | `Elemento/NeonShape` | Premultiplied, `Cull = Off` | `_FillColor = (0.005, 0.005, 0.008)`, `_FillAlpha = 0.22`, `_EdgeWidth = 0.025`, `_CoreWhite = 0.70`, `_GlowWidth = 0.16`, `_GlowStrength = 0.68`, `_TopBoost = 1.40`, `_BackDim = 0.18`, `_FadeStart = 60`, `_FadeEnd = 140` |
| `M_BG_Wireframe_Master` | Variant of `M_Level_Master` | Inherited | Midground props (`Z = +4..+14`): `_FillColor = (0.002, 0.002, 0.004)`, `_EdgeWidth = 0.014`, `_CoreWhite = 0.10`, `_GlowWidth = 0.09`, `_GlowStrength = 0.25`, `_TopBoost = 1.0`, `_GridAmount = 0.28`, `_GridSize = 1`, `_GridWidth = 0.010`, `_BackDim = 0.45`, **`_FadeStart = 40`, `_FadeEnd = 72`** |
| `M_BG_Deep_Master` | Variant of `M_BG_Wireframe_Master` | Inherited | Deep void megastructures (`Z = +20..+48`): `_EdgeWidth = 0.012`, `_CoreWhite = 0.0`, `_GlowStrength = 0.14`, `_GridAmount = 0.16`, `_BackDim = 0.30`, **`_FadeStart = 55`, `_FadeEnd = 105`** |
| `M_FG_Silhouette` | Standalone `Elemento/NeonGrid` | `SrcAlpha / OneMinusSrcAlpha`, `Cull = Back` | Foreground framing (`Z = -4..-11`): `_FillColor = (0.004, 0.004, 0.006)`, **`_FillAlpha = 0.88`**, `_EdgeColor = (0.16, 0.18, 0.24)`, `_EdgeWidth = 0.014`, `_CoreWhite = 0.0`, `_GlowStrength = 0.08`, `_GridAmount = 0.0`, `_TopBoost = 1.0` |

---

## 2. World Terrain Materials (24 Materials)

Naming matches `Beta_Maker.html` (`M_Level_<World>`, `M_Ledge_<World>`, `M_OneWay_<World>`) plus `_Walls` for gridless Walls, Blocks, and Ceilings.

| World | Floor (`M_Level_Master`) | Walls / Blocks / Ceilings (`M_Level_Walls_Master`) | Ledge (`M_Ledge_Master`) | One-Way (`M_OneWay_Master`) | `_EdgeColor` (HDR) | `_GridColor` (HDR) | Notes |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Tutorial (Dead PC)** | `M_Level_Tutorial` | `M_Level_Tutorial_Walls` | `M_Ledge_Tutorial` | `M_OneWay_Tutorial` | `(0.22, 0.26, 0.34)` | `(0.08, 0.10, 0.14)` | Override `_CoreWhite = 0.15`, `_GlowStrength = 0.18`. Walls dimmer `(0.14, 0.17, 0.22)`; Ledges slightly brighter `(0.38, 0.44, 0.54)` |
| **W1 Fire** | `M_Level_Fire` | `M_Level_Fire_Walls` | `M_Ledge_Fire` | `M_OneWay_Fire` | `(2.20, 0.85, 0.06)` | `(0.65, 0.24, 0.01)` | Orange-Gold edge + Warm Amber floor grid |
| **W2 Earth (Moss)** | `M_Level_Earth_Green` | `M_Level_Earth_Green_Walls` | `M_Ledge_Earth_Green` | `M_OneWay_Earth_Green` | `(0.35, 1.95, 0.42)` | `(0.14, 0.55, 0.18)` | Moss Green edge + Deep Moss floor grid |
| **W3 Air** | `M_Level_Air` | `M_Level_Air_Walls` | `M_Ledge_Air` | `M_OneWay_Air` | `(1.65, 1.65, 1.50)` | `(0.42, 0.40, 0.20)` | Crisp White-Silver (capped HDR) + Pale Warm Yellow-Grey grid |
| **W4 Water** | `M_Level_Water` | `M_Level_Water_Walls` | `M_Ledge_Water` | `M_OneWay_Water` | `(0.75, 1.75, 2.50)` | `(0.06, 0.25, 0.72)` | Ice White-Blue edge + Deep Cobalt Blue floor grid |
| **W5 Aether (Final)** | `M_Level_Aether` | `M_Level_Aether_Walls` | `M_Ledge_Aether` | `M_OneWay_Aether` | `(1.35, 0.18, 2.40)` | `(0.35, 0.04, 0.65)` | Dark Vivid Purple edge + Deep Violet floor grid |

---

## 3. Parkour, Safe / Goal & Hazard Materials (8 Materials)

| Material Name | Parent / Shader | Used On Prefabs | `_EdgeColor` (HDR) | Extra Overrides |
| :--- | :--- | :--- | :--- | :--- |
| `M_Parkour_Yellow` | `M_Level_Walls_Master` | `MovingPlatform 1`, `CrumblingBlock` | `(2.20, 1.75, 0.05)` | Electric Yellow, steady (`_PulseAmount = 0`) |
| `M_Shape_Parkour_Yellow` | `M_Shape_Master` | `BouncePad` | `(2.20, 1.75, 0.05)` | Electric Yellow, steady (`_PulseAmount = 0`) |
| `M_Shape_Safe_Green` | `M_Shape_Master` | `End_Portal`, `CheckPoint` (active) | `(0.15, 2.20, 0.55)` | Emerald Green, steady |
| `M_Level_Danger` | `M_Level_Walls_Master` | `KillPit`, `StompBlock`, `Cannon` body | `(2.50, 0.10, 0.18)` | Crimson Red, `_PulseAmount = 0.35`, `_PulseSpeed = 5` |
| `M_Shape_Hazard_Red` | `M_Shape_Master` | `FireJet`, `LavaLeaper` | `(2.60, 0.22, 0.06)` | Hot Red-Orange, `_PulseAmount = 0.35`, `_PulseSpeed = 6` |
| `M_Shape_Hazard_Magenta` | `M_Shape_Master` | `Spike`, `Saw`, `SpinArm`, `RotatingBeam`, `DataShards_*`, `ShipCannon` | `(2.30, 0.10, 1.85)` | Neon Pink-Magenta, `_PulseAmount = 0.35`, `_PulseSpeed = 6` |
| `M_Leak_Calm` | `M_Shape_Master` | `MemoryLeak` / `MemoryLeak_Small` (calm) | `(1.25, 0.25, 1.65)` | Dark muted violet-magenta, `_PulseAmount = 0` |
| `M_Leak_Alert` | `M_Shape_Master` | `MemoryLeak` / `MemoryLeak_Small` (electrified) | `(2.60, 0.12, 0.75)` | Hot Pink-Crimson, `_PulseAmount = 0.45`, `_PulseSpeed = 8` |

---

## 4. World-Specific Interactable & Special Shader Materials (18 Materials)

### A. Elemental Blocks & Pads (4 Materials)
| Material Name | Parent / Shader | Used On Prefabs | `_EdgeColor` (HDR) | Notes |
| :--- | :--- | :--- | :--- | :--- |
| `M_IceSurface` | `M_Level_Master` | `IceSurface`, `IcePad` | `(1.45, 2.10, 2.60)` | Crisp frost white-blue, `_GridColor = (0.35, 0.75, 1.15)` |
| `M_Polarity_Electric` | `M_Level_Master` | `PolarityPanel_Electric` | `(0.40, 1.90, 2.50)` | Ice-blue base; electrifies to danger pulse |
| `M_Polarity_Flip` | `M_Level_Master` | `PolarityPanel_Flip`, `VaporPad` | `(1.65, 1.25, 2.50)` | Ice-violet gravity flip accent |
| `M_Shape_EarthPad` | `M_Shape_Master` | `Orb_Earth` (3x1 hover pad) | `(1.95, 1.20, 0.28)` | Warm amber-brown edge (`_FillColor = (0.01, 0.03, 0.01)` moss tint) |

### B. Directional Zones (`Elemento/DashZone`) (4 Materials)
| Material Name | Used On Prefabs | `_Color` (HDR) | `_HotColor` (HDR) | `_TailColor` (HDR) | Shared Dark-Void Tweaks |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `M_DashZone_Boost` | `DashBoost` | `(2.40, 0.95, 0.08)` | `(4.50, 3.00, 1.10)` | `(1.60, 0.22, 0.02)` | `_Thickness = 0.09`, `_GlowWidth = 0.12`, `_Fill = 0.015` |
| `M_DashZone_Hold` | `DashHold` | `(2.40, 0.28, 0.04)` | `(4.50, 1.40, 0.30)` | `(1.60, 0.06, 0.01)` | Deep Red-Orange to distinguish from Boost |
| `M_Wind` | `GustLane`, `UpdraftFan` | `(1.60, 1.60, 1.45)` | `(2.60, 2.60, 2.20)` | `(0.75, 0.70, 0.30)` | Crisp Air White + Pale Yellow tail, `_Fill = 0.01` |
| `M_Conveyor` | `ConveyorPanel` | `(1.75, 1.70, 1.25)` | `(2.80, 2.60, 1.60)` | `(0.85, 0.75, 0.22)` | Tighter `_Spacing = 0.65`, `_Speed = 3.0` |

### C. Coolant Pools (`Elemento/Coolant`) (2 Materials)
| Material Name | Used On Prefabs | `_Color` (Body + Alpha) | `_LineColor` (HDR) | Notes |
| :--- | :--- | :--- | :--- | :--- |
| `M_Coolant_Water` | `CoolantPool` | `(0.02, 0.14, 0.42, 0.12)` | `(0.55, 1.65, 2.60, 1)` | Deep ink-blue pool + crisp ice surface line |
| `M_Coolant_Float` | `CoolantPool_Float` | `(0.02, 0.28, 0.24, 0.12)` | `(0.35, 2.10, 1.65, 1)` | Deep dark teal-mint pool + bright aqua surface line |

### D. Destructible Overlays (`Elemento/CrackOverlay`) (2 Materials)
| Material Name | Used On Prefabs | `_Wear` | Key Values |
| :--- | :--- | :--- | :--- |
| `M_Crack` | Clean crackable blocks | `0.0` | `_Color = (2.0, 2.0, 2.0)`, `_GlowColor = (0.4, 0.9, 1.2)`, `_GlowStrength = 0.5` |
| `M_Crack_Worn` | `DashWall_Cracked`, `CrackBlock`, `CrackedBlocks_4x4` | `0.30` | Faint `_WearColor = (0.55, 0.75, 0.95)` so blocks stay dark until hit |

### E. Recharge Orbs (`Elemento/OrbCore` + `M_Shape_Master`) (6 Materials)
| Material Name | Shader / Parent | Element | Key Values |
| :--- | :--- | :--- | :--- |
| `M_OrbCore_Fire` | `Elemento/OrbCore` | Fire | Dark tinted `_CoreColor = (0.35, 0.08, 0.01)`, `_RimColor = (2.8, 1.2, 0.2)`, `_RimPower = 4.0`, `_SwirlScale = 11` |
| `M_OrbCore_Air` | `Elemento/OrbCore` | Air | `_CoreColor = (0.22, 0.22, 0.20)`, `_RimColor = (2.2, 2.2, 1.9)`, `_RimPower = 4.0`, `_SwirlScale = 11` |
| `M_OrbCore_Water` | `Elemento/OrbCore` | Water | `_CoreColor = (0.04, 0.14, 0.35)`, `_RimColor = (0.7, 1.9, 2.8)`, `_RimPower = 4.0`, `_SwirlScale = 11` |
| `M_Orb_Frame_Fire` | `M_Shape_Master` | Fire | `_EdgeColor = (2.20, 0.85, 0.06)`, `_FillAlpha = 0.06` |
| `M_Orb_Frame_Air` | `M_Shape_Master` | Air | `_EdgeColor = (1.65, 1.65, 1.50)`, `_FillAlpha = 0.06` |
| `M_Orb_Frame_Water` | `M_Shape_Master` | Water | `_EdgeColor = (0.75, 1.75, 2.50)`, `_FillAlpha = 0.06` |

---

## 5. 2.5D Background & Foreground Prop Materials (14 Materials)

All background materials stay **strictly below the `1.15` Bloom threshold** so gameplay geometry pops effortlessly in front of atmospheric 2.5D architecture.

### A. Per-World Background Wireframes (12 Materials)
| World | Midground (`M_BG_Wireframe_Master`, `Z = +4..+14`) | Deep Void (`M_BG_Deep_Master`, `Z = +20..+48`) | Mid `_EdgeColor` (HDR) | Deep `_EdgeColor` (HDR) |
| :--- | :--- | :--- | :--- | :--- |
| **Tutorial (Dead PC)** | `M_BG_Wireframe_Tutorial` | `M_BG_Deep_Tutorial` | `(0.09, 0.11, 0.14)` | `(0.04, 0.05, 0.07)` |
| **W1 Fire** | `M_BG_Wireframe_Fire` | `M_BG_Deep_Fire` | `(0.42, 0.15, 0.02)` | `(0.20, 0.06, 0.01)` |
| **W2 Earth (Moss)** | `M_BG_Wireframe_Earth_Green` | `M_BG_Deep_Earth_Green` | `(0.08, 0.38, 0.10)` | `(0.04, 0.18, 0.05)` |
| **W3 Air** | `M_BG_Wireframe_Air` | `M_BG_Deep_Air` | `(0.30, 0.30, 0.26)` | `(0.14, 0.14, 0.12)` |
| **W4 Water** | `M_BG_Wireframe_Water` | `M_BG_Deep_Water` | `(0.14, 0.32, 0.48)` | `(0.06, 0.14, 0.24)` |
| **W5 Aether (Purple)** | `M_BG_Wireframe_Aether` | `M_BG_Deep_Aether` | `(0.26, 0.05, 0.45)` | `(0.12, 0.02, 0.22)` |

### B. Universal Prop LineRenderers (2 Materials)
*(Note: `M_FG_Silhouette` from Section 1 is the universal Foreground cube/girder material for all worlds.)*

| Material Name | Shader | Used On Props | Key Inspector Values |
| :--- | :--- | :--- | :--- |
| `M_BG_Line` | `EKA87/NeonLine` | `BG_CircuitTrace_Wall`, `BG_RibbonCable_Bundle` | `_Color = (0.24, 0.28, 0.34, 1)`, `_Core = 0.15` |
| `M_FG_Line` | `EKA87/NeonLine` | `FG_CableSwoop` (top-edge framing wire) | `_Color = (0.10, 0.11, 0.14, 1)`, `_Core = 0.0` |

---

## 6. Global Volume Bloom Calibration Target

Adjust the `Bloom` override on your level Global Volume Profile so dark glass, Tutorial blocks, and 2.5D background props never wash out into neon fog:
- **Threshold:** `1.15`
- **Intensity:** `0.28 – 0.38` *(start at `0.32`)*
- **Scatter:** `0.55 – 0.62` *(start at `0.58`)*

---

## Total Material Count Summary
- **Master Parents:** 8
- **World Terrain Variants:** 24
- **Parkour, Safe & Hazards:** 8
- **Interactables & Special Shaders:** 18
- **2.5D Background & Foreground Props:** 14 *(+ `M_FG_Silhouette` in Parents)*
- **Grand Total:** **72 Materials** (most are lightweight Unity 6 Material Variants inheriting from the 8 Masters)