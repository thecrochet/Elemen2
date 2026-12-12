# Elemento Props Master List

Dec 12, 2026. Merges Claude's prop ideas with Gemini's prop list. Decoration only: no gameplay, no colliders, layer `Props`.
Fantasy: the ball is tiny and lives inside an old arcade machine, so ordinary PC parts become buildings.
Everything is built in Unity (procedural meshes, primitives, existing shaders). Folder: `Prefabs/Props/` (shared) and `Prefabs/Props/<World>/` (signature).

## 1. Depth bands (one set for everything)

| Band | Z | Role | Material |
| --- | --- | --- | --- |
| FG | -4 to -10 | Big dark shapes passing in front, blurred, fade around the ball | M_FG_Silhouette, M_FG_Line |
| Frame | +3 to +6 | Structure right behind platforms so they look mounted in a chassis | M_BG_Wireframe_<World> |
| Mid | +6 to +20 | The detail layer: chips, racks, cables, traces | M_BG_Wireframe_<World>, M_BG_Line_<World>, M_TracePulse_<World> |
| Far | +20 to +48 | Big silhouettes, readable by outline only | M_BG_Deep_<World> |
| Floor | below KillY, Z +10 to +50 | Glowing grid plane under pits | M_BG_Deep_<World> |

Props take the world colour (decided Dec 12). Materials and values: PROPS_BRIEF.md + the level materials list.
Replaces the bands in Task 8 and in the level materials list.

## 2. Readability rules (every prop)

1. **Never use gameplay colours on props:** hazard red/magenta, parkour yellow, safe green. Props use the world colour, below 1.15 HDR (Bloom threshold).
2. **Large hexagons only, far and dim** (small bright hexes look like BouncePads / collectibles).
3. **Frame-band props must never look walkable:** lower glow than platforms, Top Face Boost 1 (not 1.5), Fill darker.
4. **FG props never sit over a precision jump.** Place them at section starts/ends or over empty pits.
5. Far props pulse slow (Pulse Speed ≤ 2), gameplay hazards pulse fast (4-6). Speed tells the eye what matters.

## 3. Shared props (all worlds)

### Far (Z +20 to +45)
| Prefab | What it is | Build recipe | Source |
| --- | --- | --- | --- |
| BG_ChipMonolith | Huge dark CPU slab rising from the pit into the black sky, tiny pin ticks along left/right edges | Tall flat box + thin cube ticks, NeonGrid dark fill | Gemini |
| BG_RAMStick_Tower | Tall thin slab, row of contact teeth along the bottom, a few small chips on its face | Box + tooth row + small boxes | Claude |
| BG_CapacitorPillar | Cylinder, cross scored on top, one stripe down the side | NeonShapeMesh cylinder + cross lines | Claude (your concept art already has these) |
| BG_HeatsinkWall | Row of thin parallel fins, reads like a skyline | Stacked thin cubes, spacing field | Claude + Gemini (W1 uses an ember variant) |
| BG_CPUFan_Giant | One huge slow fan, landmark for trailer shots | Ring + 7 blades, PropSpin 15°/s | Claude + Gemini (W3 uses more of them) |
| BG_FloatingWireCube_S / M / L / Nested | Hollow wireframe cubes, static tilt or slow drift. Nested = cube in cube | NeonShape edges only, PropDrift | Gemini (Nested reused by W5) |
| BG_DataPyramid_S / M | Floating wireframe pyramids drifting slowly upward ("data packets") | NeonShape pyramid edges, dim cyan | Claude + your concept art |

### Floor
| Prefab | What it is | Build recipe | Source |
| --- | --- | --- | --- |
| BG_DataGrid_FloorPlane | One huge horizontal grid under pits so they look bottomless | NeonGrid quad, tight Fade Start / Fade End | Gemini |

### Mid (Z +6 to +20)
| Prefab | What it is | Build recipe | Source |
| --- | --- | --- | --- |
| BG_ServerRack_Tall / Wide | Wireframe column with horizontal slot bars stacked inside | Box frame + thin bars | Gemini |
| BG_QFPChip | Square chip, pin legs on all four sides, small glowing core on top (CorePulse) | Flat box + leg cubes + core quad | Claude |
| BG_Resistor | Lying "log" with 3-4 coloured bands, wire legs | Capsule/cylinder + band rings | Claude |
| BG_InductorRing | Ring (toroid) with coil lines | Torus mesh + line wraps | Claude |
| BG_LEDRow | Row of 4-8 small lights blinking in patterns | Small cubes + LEDBlink | Claude |
| BG_RibbonCable_Bundle | 3-5 parallel flat strips swooping between towers | LineRenderer strips, sag field | Claude + Gemini |
| BG_CircuitTrace_Wall | 90° / 45° branching bus lines ending in square solder pads; can point toward the route or a hidden Diamond | LineRenderer + micro cube pads, M_TracePulse | Claude + Gemini |
| BG_CircuitTrace_Floor | Same traces laid flat on the far floor grid, with via dots | Same as above, horizontal | Claude |

### Frame (Z +3 to +6)
| Prefab | What it is | Build recipe | Source |
| --- | --- | --- | --- |
| BG_TrussPillar | Open wireframe scaffolding column behind a floating platform | Box frame + diagonal braces | Gemini |
| BG_SupportBeam | Horizontal catwalk girder behind a platform | Long box frame + braces | Gemini |

### Foreground (Z -3 to -10), use sparingly
| Prefab | What it is | Build recipe | Source |
| --- | --- | --- | --- |
| FG_ChassisPost | Very dark narrow vertical beam (0.6-1.2 wide), slides past with strong parallax | Tall box, near-black | Gemini |
| FG_CornerBracket / FG_CabinetFrame | Dark L-shaped girders hugging the top or bottom edge of the view | L box pair | Gemini |
| FG_CableSwoop | One dark wire dipping across the top 10% of the screen (Z -6) | LineRenderer, sag field | Gemini + Claude (merges cable bundle) |
| FG_CapacitorEdge | Side of a huge capacitor entering the frame | Big cylinder, near-black | Claude |
| FG_HeatsinkCorner | Corner of giant fins at a screen edge | Fin stack, near-black | Claude |
| FG_PinHeader | Row of metal pins at screen bottom. **Risky: can read as spikes.** Dark grey, blurred, never red; cut it if it confuses | Thin boxes on a strip | Claude |

## 4. Effects and helper scripts (shared)

| Item | What it does | Type |
| --- | --- | --- |
| M_TracePulse | Short bright dashes running along traces and cables (speed, dash length, colour as fields) | New shader + material |
| CorePulse | Chip core slow heartbeat (uses existing Pulse Amount / Pulse Speed on NeonGrid/NeonShape) | Material settings, no script |
| LEDBlink | Blinks child lights in a pattern (random / chase / binary count) | Script |
| PropSpin | Constant rotation, axis + speed fields | Script |
| PropDrift | Slow bob / drift / upward float, range + speed fields | Script |
| FX_SparkArc | Rare small spark jumping between two pins | Particle prefab (P_Streak) |
| GlitchFlicker | A far prop jitters/flickers for a few frames at random intervals | Script |
| PowerOnSequence (optional) | Props start grey and dim, then light up in order as the player reaches checkpoints ("Cold Boot" feeling) | Script, listens to Checkpoint |
| DepthTint | Blends prop colour toward fog colour by Z (strength 0-1) | Script (Task 8) |
| ForegroundFade | FG props drop alpha to 0.25 within 2.5 units of the ball | Script (Task 8) |
| Bokeh Depth of Field | Blur on FG; Focus Distance = camera distance to Z 0 | Volume override, no code |

## 5. World signature props (3-4 per world)

| World | Failure story | Props | Recipe |
| --- | --- | --- | --- |
| Tutorial | Dead computer | BG_DeadRack_Unlit, BG_BrokenBusLine, BG_LooseCable_Spark, BG_DistantGuideFrame | Charcoal NeonGrid barely visible, traces that stop dead, a loose cable with FX_SparkArc, faint glow frame around the exit so there is always a landmark. Good candidate for PowerOnSequence |
| W1 Fire | OVERHEAT.SYS | BG_Heatsink_Fins (ember variant of BG_HeatsinkWall), BG_ThermalPipe_Vertical, BG_HeatRise_Curtain, BG_WarningBar_Frame | Fins in deep ember orange (M_Level_Orange, never red), pipes with Pulse Amount 0.25, very dim vertical DashZone quad (Scroll Speed 0.4, arrows faint) as heat shimmer, warning-stripe frame in orange/white |
| W2 Earth | DEFENDER.BIN | BG_DrivePlatter_Ring, BG_HeavyMonolith_Stack, BG_SecurityGate_Frame, BG_Pillar_Cracked | Thick dark green columns, stacked flat platter rings (octagons; hexagons only large and far), CrackOverlay quads on far monoliths |
| W3 Air | FAN.DRV | BG_VentGrate_Slats, BG_CoolingFan_BladeHub (BG_CPUFan_Giant variant), BG_AirflowStream, BG_FloatingRack_Open | Stacked thin louvers, several big fans Z +18 to +30 at 15°/s, faint horizontal DashZone wind ribbons dimmed 70% |
| W4 Water | CACHE_PURGE.BAT | BG_CoolantPipe_Bend, BG_CoolantTank_Column, BG_FrostCrystal_Slab, BG_Cascade_Strip | Tall tank columns with slow liquid bands inside, clean 90° tubing, tilted frosted-blue glass slabs (NeonGrid Glass, ice-white edge) |
| W5 Aether | BSOD.SYS | BG_NestedHypercube (BG_FloatingWireCube_Nested variant), BG_CoreBus_Radiator, BG_GlitchFrame_Wire, BG_InvertedTower | Concentric wire cubes, mirrored towers from top void and bottom pit, GlitchFlicker everywhere. Aether stays dark, never glowing like the others |

## 6. Things to check before building

- `EKA87/NeonLine`, `Elemento/Coolant`, `Elemento/OrbCore` exist in the repo (checked Dec 12). `M_Level_Aether` does not exist yet: made in the material phase.
- Colour per world: decided, props take the world colour.

## 7. Build order for Antigravity

| Batch | Contents | Why first |
| --- | --- | --- |
| 1 | Materials (see PROPS_BRIEF.md), then Task 8 tools (PropRecipe, PropGenerator, Prop Forge window, Scatter brush, DepthTint, ForegroundFade) + 6 test props: BG_RAMStick_Tower, BG_CapacitorPillar, BG_QFPChip, BG_RibbonCable_Bundle, BG_HeatsinkWall, FG_ChassisPost + M_TracePulse | Judge the look in-engine before making 50 props |
| 2 | Rest of shared props + LEDBlink, PropSpin, PropDrift, FX_SparkArc, GlitchFlicker | Fills every level |
| 3 | Tutorial + W1 Fire signature props, PowerOnSequence | Current levels |
| 4 | W2-W5 signature props | After their materials exist |

Total: 31 shared prefabs (counting variants), 24 signature prefabs, 1 new shader, 6 small scripts + the Task 8 tools.
