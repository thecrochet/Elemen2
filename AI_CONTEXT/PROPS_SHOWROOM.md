# Elemento — Props Showroom Cheat Sheet

Reference for all **95** prefabs in `Assets/Prefabs/Props/`, paired with the walkable showroom scene [PropsShowroom.unity](file:///c:/UNITY/Version_Control/Elemen2/Assets/Scenes/Tests/PropsShowroom.unity).

- **Walkthrough:** Press Play in `PropsShowroom.unity` and run right from `StartPortal` (`X = -10`) to `End_Portal` (`X = 1559.8`).
- **Palette preview:** Press **1–6** or **Tab** in Play Mode (`PROPS_PALETTE_SWITCHER`) to swap all `PropPaletteTarget` props and the floor between Tutorial, Fire, Earth, Air, Water, and Aether palettes.
- **Note on empty legacy prefabs:** `Prop_FloatingShape`, `Prop_GridPlane`, and `Prop_Pillar` have no renderers (empty `Transform`-only placeholders). They are included in the showroom for completeness.

## Section Start X Positions

| Group | Start X | Count |
| --- | ---: | ---: |
| Universal — Frame | 0.0 | 4 |
| Universal — Mid | 67.2 | 22 |
| Universal — Far | 324.0 | 24 |
| Universal — Floor | 720.8 | 4 |
| Universal — FG | 951.8 | 11 |
| Universal — FX | 1099.6 | 3 |
| Universal — Legacy (Empty) | 1146.1 | 3 |
| Tutorial — Dead PC | 1190.1 | 4 |
| W1 Fire — OVERHEAT.SYS | 1247.6 | 4 |
| W2 Earth — DEFENDER.BIN | 1307.2 | 4 |
| W3 Air — FAN.DRV | 1366.7 | 4 |
| W4 Water — CACHE_PURGE.BAT | 1438.1 | 4 |
| W5 Aether — BSOD.SYS | 1491.1 | 4 |

---

## All Props (95)

| Name | World | Band | Size (W×H×D) | What it looks like | What animates and how | Best use in a level |
| --- | --- | --- | --- | --- | --- | --- |
| `BG_SupportBeam` | Universal | Frame | 10.1×1.1×0.9 | Horizontal wireframe girder with diagonal truss braces | Static | Directly behind a floating platform (`Z +3..+6`) so it looks mounted in a chassis |
| `BG_SupportBeam_B` | Universal | Frame | 16.1×1.4×1.1 | Longer, heavier horizontal wireframe girder with more braces | Static | Behind long catwalks or multi-platform bridges (`Z +3..+6`) |
| `BG_TrussPillar` | Universal | Frame | 1.2×10.1×1.2 | Open wireframe scaffolding column with cross-bracing | Static | Vertical support behind platforms or beside wall-jump shafts (`Z +3..+6`) |
| `BG_TrussPillar_B` | Universal | Frame | 1.6×15.1×1.6 | Taller, wider open wireframe scaffolding tower | Static | Anchoring tall vertical climbs or high platforms (`Z +3..+6`) |
| `BG_ChipPedestal_A` | Universal | Mid | 4.1×3.2×4.1 | Stepped chip pedestal with a hovering pulsing cube/trace accent | `PropDrift` (Sine Bob, Y, range 0.45 u, speed 0.65); `TracePulse` shader (speed 0.8, dash 0.18) | Mid-ground focal point behind a checkpoint or power-up (`Z +6..+14`) |
| `BG_ChipPedestal_B` | Universal | Mid | 6×4.5×6 | Larger stepped chip pedestal with taller hovering element | `PropDrift` (Sine Bob, Y, range 0.65 u, speed 0.5); `TracePulse` shader (speed 0.8, dash 0.18) | Hero shrine/pedestal behind a boss gate or diamond room (`Z +8..+18`) |
| `BG_CircuitBoard_Panel_A` | Universal | Mid | 8×6.5×0.7 | Upright PCB slab with wireframe traces, pulse lines, and 3 blinking star nodes | `TracePulse` shader (speed 0.8, dash 0.18); `NodeFlare` shader (blink speed 1.15, min 0.32) | Wall-filling mid-ground backdrop behind main corridors (`Z +8..+16`) |
| `BG_CircuitBoard_Panel_B` | Universal | Mid | 12×9×0.7 | Large upright PCB panel with denser traces and 5 blinking star nodes | `TracePulse` shader (speed 0.8, dash 0.18); `NodeFlare` shader (blink speed 1.15, min 0.32) | Large arena or vista backdrop to add high-tech detail (`Z +10..+20`) |
| `BG_CircuitTrace_Floor` | Universal | Mid | 10.3×0.2×3.6 | Flat horizontal branching circuit bus lines with square solder pads | `TracePulse` shader (speed 0.8, dash 0.18) | Laid flat across background ledges or pit floors (`Z +8..+18`) |
| `BG_CircuitTrace_Wall` | Universal | Mid | 8.3×3.2×0.2 | Vertical 90°/45° branching bus traces ending in solder pads | `TracePulse` shader (speed 0.8, dash 0.18) | Leading lines behind the route to subtly point toward exits or secrets (`Z +6..+14`) |
| `BG_Conduit_Bundle_A` | Universal | Mid | 9×1.8×0.5 | Horizontal bundle of 3 parallel conduits carrying live data pulses | `TracePulse` shader (speed 0.8, dash 0.18) | Connecting two mid-ground racks or spanning a gap (`Z +8..+16`) |
| `BG_Conduit_Bundle_B` | Universal | Mid | 14×3×0.7 | Wide heavy bundle of 4 parallel pulsing conduits | `TracePulse` shader (speed 0.8, dash 0.18) | Bridging wide chasms or tying large mid-ground structures together (`Z +10..+20`) |
| `BG_ElementVein_A` | Universal | Mid | 6.6×2.8×0.2 | Jagged energy/data vein line with bright running pulse | `GlitchFlicker` (4–11s interval, 0.14s dur, 0.18 jitter); `TracePulse` shader (speed 0.8, dash 0.18) | Unstable energy accent near hazards or corrupted zones (`Z +8..+16`) |
| `BG_ElementVein_B` | Universal | Mid | 10.1×5.2×0.2 | Larger jagged pulsing energy vein | `GlitchFlicker` (4–11s interval, 0.14s dur, 0.18 jitter); `TracePulse` shader (speed 0.8, dash 0.18) | Dramatic corrupted wall vein in late-level gauntlets (`Z +10..+18`) |
| `BG_InductorRing` | Universal | Mid | 4.6×4.6×0.7 | Toroid ring wrapped with 12 wireframe coil segments | Static | Industrial PC-component silhouette behind jump arcs (`Z +8..+18`) |
| `BG_InductorRing_B` | Universal | Mid | 7.1×7.1×0.9 | Larger toroid coil with 16 wrapped segments | Static | Framing a portal, fan, or central platform (`Z +10..+20`) |
| `BG_LEDRow` | Universal | Mid | 2.7×0.3×0.3 | Horizontal bar of 6 small indicator LED cubes | `LEDBlink` (Chase pattern, step 0.45s, 6 LEDs) | Subtle directional motion cue along walls or racks (`Z +6..+14`) |
| `BG_LEDRow_B` | Universal | Mid | 4.4×0.4×0.3 | Longer bar of 8 indicator LED cubes | `LEDBlink` (Binary Count pattern, step 0.45s, 8 LEDs) | Computer-panel readout above doors, switches, or racks (`Z +6..+14`) |
| `BG_NodeFlare_A` | Universal | Mid | 1.2×1.2×0 | Small glowing 4-point star flare quad | `NodeFlare` shader (blink speed 1.15, min 0.32) | Pinpoint highlight on circuit junctions or tower tops (`Z +8..+20`) |
| `BG_NodeFlare_B` | Universal | Mid | 2.2×2.2×0 | Larger glowing star flare quad | `NodeFlare` shader (blink speed 1.15, min 0.32) | Landmark sparkle on major background chips or distant towers (`Z +12..+25`) |
| `BG_QFPChip` | Universal | Mid | 5.7×5.7×0.9 | Square microchip with pin legs on all four sides and a central core | Static | Classic motherboard detail on mid-ground walls (`Z +8..+18`) |
| `BG_Resistor` | Universal | Mid | 5.6×1×1 | Horizontal cylindrical resistor body with coloured bands and wire leads | Static | Horizontal filler bridging two vertical racks or pillars (`Z +8..+16`) |
| `BG_Resistor_B` | Universal | Mid | 8.2×1.5×1.5 | Larger horizontal resistor with thicker bands and wire leads | Static | Spanning wider mid-ground gaps (`Z +10..+18`) |
| `BG_RibbonCable_Bundle` | Universal | Mid | 14.1×3.4×0.2 | 4 parallel sagging flat cable strips with 2 pulsing data lines | `TracePulse` shader (speed 0.8, dash 0.18) | Swooping between tall towers across empty mid-ground space (`Z +8..+18`) |
| `BG_ServerRack_Tall` | Universal | Mid | 2.4×10×1.2 | Tall narrow wireframe column with stacked horizontal drive slots | Static | Vertical rhythm behind hallways and climb sections (`Z +8..+18`) |
| `BG_ServerRack_Wide` | Universal | Mid | 5×5.2×1.2 | Wide, squat wireframe server cabinet with slot bars | Static | Low mid-ground filler under elevated paths (`Z +8..+16`) |
| `BG_CapacitorPillar` | Universal | Far | 3.4×15.2×3.6 | Tall cylindrical capacitor with top cross-score and side stripe | Static | Iconic arcade-PC skyline pillar (`Z +22..+40`) |
| `BG_ChipMonolith` | Universal | Far | 5.9×22×1.2 | Huge dark vertical CPU slab with pin ticks along left and right edges | Static | Massive skyline monolith rising out of pits (`Z +25..+45`) |
| `BG_ChipMonolith_B` | Universal | Far | 4.3×15×1 | Medium-height dark CPU slab with edge pin ticks | Static | Secondary skyline building flanking `BG_ChipMonolith` (`Z +22..+40`) |
| `BG_CPUFan_Giant` | Universal | Far | 13.6×13.6×1 | Giant circular fan housing with 7 rotating wireframe blades | `PropSpin` (Z axis, 15°/s) | Signature vista landmark for wide jumps and trailer shots (`Z +22..+38`) |
| `BG_CPUFan_Giant_B` | Universal | Far | 18.8×18.8×1.3 | Colossal fan spinning counter-clockwise | `PropSpin` (Z axis, -10°/s) | Huge set-piece centerpiece in open caverns (`Z +28..+45`) |
| `BG_DataPyramid_L` | Universal | Far | 5.3×7.1×5.3 | Large floating wireframe pyramid | `PropDrift` (Sine Bob, Y, range 0.9 u, speed 0.25) | Slow-bobbing atmospheric data landmark in open sky (`Z +20..+40`) |
| `BG_DataPyramid_M` | Universal | Far | 3.1×4.3×3.1 | Medium wireframe pyramid rising continuously upward | `PropDrift` (Upward Wrap, Y, range 8 u, speed 0.35) | Rising "data packet" background motion over pits (`Z +20..+38`) |
| `BG_DataPyramid_S` | Universal | Far | 1.7×2.3×1.7 | Small wireframe pyramid rising continuously upward | `PropDrift` (Upward Wrap, Y, range 6 u, speed 0.45) | Light scattered rising data particles in tall vertical rooms (`Z +18..+35`) |
| `BG_FloatingWireCube_L` | Universal | Far | 7.6×7.9×9 | Large tilted hollow wireframe cube | `PropDrift` (Sine Bob, Y, range 0.9 u, speed 0.28) | Bold geometric silhouette in empty sky space (`Z +24..+45`) |
| `BG_FloatingWireCube_M` | Universal | Far | 4.6×4.8×5.5 | Medium tilted hollow wireframe cube | `PropDrift` (Sine Bob, Y, range 0.7 u, speed 0.35) | Mid-far geometric scatter (`Z +20..+38`) |
| `BG_FloatingWireCube_Nested` | Universal | Far | 6.5×6.8×7.7 | Hollow wireframe cube containing a smaller inner wireframe cube | `PropDrift` (Sine Bob, Y, range 0.8 u, speed 0.32) | Hero geometric landmark (also pairs well with Aether) (`Z +22..+40`) |
| `BG_FloatingWireCube_S` | Universal | Far | 2.4×2.5×2.9 | Small tilted hollow wireframe cube | `PropDrift` (Sine Bob, Y, range 0.5 u, speed 0.45) | Small floating debris clustered around bigger shapes (`Z +18..+35`) |
| `BG_HeatsinkWall` | Universal | Far | 10×15.1×1.6 | Row of 11 tall parallel heatsink fins reading like a city skyline | Static | Wide rhythmic skyline wall behind horizontal runs (`Z +25..+45`) |
| `BG_HorizonGlow_A` | Universal | Far | 48×10×0 | Wide soft atmospheric horizon glow band | Static (`Elemento/Props/SoftGlow`, opacity 0.28) | Subtle horizon separation behind far silhouettes (`Z +40..+55`) |
| `BG_HorizonGlow_B` | Universal | Far | 84×16×0 | Extra-wide tall soft horizon glow band | Static (`Elemento/Props/SoftGlow`, opacity 0.28) | Spanning huge vistas or boss arenas (`Z +45..+60`) |
| `BG_PyramidCluster_A` | Universal | Far | 7.8×4.7×4.9 | Cluster of 3 wireframe pyramids at varied heights | Static | Low horizon silhouettes resting on distant floor grids (`Z +24..+42`) |
| `BG_PyramidCluster_B` | Universal | Far | 10.7×5.4×6.7 | Wider cluster of 5 wireframe pyramids | Static | Filling wide distant horizons without crowding the upper sky (`Z +26..+45`) |
| `BG_PyramidStack_A` | Universal | Far | 4.3×6×4.3 | Vertical stack of 3 nested wireframe pyramids | Static | Distant obelisk/totem accent (`Z +22..+40`) |
| `BG_PyramidStack_B` | Universal | Far | 5.7×8.3×5.7 | Taller stack of 4 nested wireframe pyramids | Static | Larger geometric spire in the skyline (`Z +25..+45`) |
| `BG_RAMStick_Tower` | Universal | Far | 4.2×16.8×0.8 | Tall thin RAM module slab with bottom contact teeth and face chips | Static | Vertical PCB skyscraper in any world (`Z +22..+42`) |
| `BG_ServerTower_Cluster_A` | Universal | Far | 9.7×16.6×3 | Group of 6 staggered server towers forming a mini-skyline | Static | Fast way to build a dense city skyline with few objects (`Z +26..+45`) |
| `BG_ServerTower_Cluster_B` | Universal | Far | 13.1×24.6×3.6 | Taller, wider 6-tower skyscraper cluster | Static | Grand backdrop behind long level sections (`Z +30..+48`) |
| `BG_ServerTower_LED_A` | Universal | Far | 3.4×16×2.2 | Tall server monolith lined with 16 chasing LED lights | `LEDBlink` (Chase pattern, step 0.45s, 16 LEDs) | Adds subtle vertical life to a static skyline (`Z +22..+40`) |
| `BG_ServerTower_LED_B` | Universal | Far | 4.6×22×2.6 | Giant server monolith with 36 randomly blinking LEDs | `LEDBlink` (Random pattern, step 0.45s, 36 LEDs) | Hero living skyscraper in wide vistas (`Z +26..+45`) |
| `BG_DataGrid_FloorPlane` | Universal | Floor | 60×0.1×36 | Huge horizontal neon grid plane | Static | Placed below `KillY` (`Z +10..+45`) to make pits look bottomless |
| `BG_DataGrid_FloorPlane_B` | Universal | Floor | 100×0.1×52 | Massive horizontal neon grid plane | Static | Single-piece bottomless floor under very long levels |
| `BG_PCB_FloorTiles_A` | Universal | Floor | 16×1.6×12 | Raised low-profile PCB tile grid with chip bumps | Static | Detailed circuit floor under shallow pits or bridges (`Y < KillY`) |
| `BG_PCB_FloorTiles_B` | Universal | Floor | 26×2.5×16 | Larger raised PCB tile expanse with more chip blocks | Static | Covering wide pit floors with motherboard texture (`Y < KillY`) |
| `FG_CabinetFrame` | Universal | FG | 10×7.4×0.9 | Dark near-black L/U-shaped arcade cabinet frame girders | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Framing section entrances/exits — never over precision jumps (`Z -4..-8`) |
| `FG_CableSwoop` | Universal | FG | 14.1×2.1×0.2 | Single dark wire dipping across the upper view | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Parallax overhead wire across top 10% of screen (`Z -5..-8`) |
| `FG_CableSwoop_B` | Universal | FG | 22.1×3.3×0.2 | Wider, deeper dark overhead wire swoop | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Spanning long straightaways near top of screen (`Z -6..-10`) |
| `FG_CapacitorEdge` | Universal | FG | 5.5×14×5.5 | Giant dark cylinder silhouette entering from the frame edge | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Heavy parallax depth marker over empty pits or rest zones (`Z -5..-9`) |
| `FG_CapacitorEdge_B` | Universal | FG | 7.5×18×7.5 | Even larger dark foreground capacitor silhouette | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Bold framing at level start/end transitions (`Z -6..-10`) |
| `FG_ChassisPost` | Universal | FG | 0.9×18×0.9 | Narrow dark vertical beam sliding past with strong parallax | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Fast-moving parallax beat markers along straight runs (`Z -4..-8`) |
| `FG_CornerBracket` | Universal | FG | 4.2×4.2×0.8 | Dark L-shaped metal bracket for screen corners | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Hugging top or bottom corners at room transitions (`Z -4..-7`) |
| `FG_HeatsinkCorner` | Universal | FG | 3.9×7×1.4 | Dark corner stack of 5 giant heatsink fins | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Screen-edge foreground silhouette over safe floor or pits (`Z -5..-8`) |
| `FG_HeatsinkCorner_B` | Universal | FG | 6.6×10×1.8 | Larger dark corner stack of 7 giant heatsink fins | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Heavy corner framing in wide open rooms (`Z -6..-10`) |
| `FG_PinHeader` | Universal | FG | 4.6×1.6×0.7 | Dark row of 8 vertical metal pins on a strip | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Bottom-edge parallax — **use carefully**, can read like spikes if near floor |
| `FG_PinHeader_B` | Universal | FG | 7.6×2×0.8 | Wider dark row of 11 vertical metal pins | Static; `ForegroundFade` (fades to 0.25 alpha within 2.5 u of ball) | Bottom-edge parallax over deep pits only (avoid near walkable ledges) |
| `FX_GlowPool_A` | Universal | Floor (FX) | 4.5×0×4.5 | Flat circular soft-glow floor reflection quad | Static (`Elemento/Props/SoftGlow`, opacity 0.34, falloff 2.4) | Fake reflection ONLY under hazards, portals, or hero landmarks (never every prop) |
| `FX_GlowPool_B` | Universal | Floor (FX) | 8.5×0×6 | Larger oval soft-glow floor reflection quad | Static (`Elemento/Props/SoftGlow`, opacity 0.34, falloff 2.4) | Fake reflection under wide portals, giant fans, or boss landmarks |
| `FX_SparkArc` | Universal | FX | 1.5×1.5×1.5 | Short burst of bright streak sparks (`P_Streak`) | `PropSparkBurst` (every 3.5–9s, 3–7 sparks, non-looping) | Rare electrical spark jumping between pins or broken cables |
| `Prop_FloatingShape` | Universal | Legacy | 0×0×0 (empty) | Empty placeholder prefab (`Transform` only, no mesh) | Static | Do not use (legacy placeholder) |
| `Prop_GridPlane` | Universal | Legacy | 0×0×0 (empty) | Empty placeholder prefab (`Transform` only, no mesh) | Static | Do not use (legacy placeholder) |
| `Prop_Pillar` | Universal | Legacy | 0×0×0 (empty) | Empty placeholder prefab (`Transform` only, no mesh) | Static | Do not use (legacy placeholder) |
| `BG_BrokenBusLine` | Tutorial | Mid | 9.1×1.8×0.2 | Dim cold-grey circuit traces that snap off mid-run | Static | Dead-computer storytelling in Tutorial corridors (`Z +6..+14`) |
| `BG_DeadRack_Unlit` | Tutorial | Far | 3×11×1.7 | Unlit charcoal-grey server rack silhouette | Static | Dormant, powered-down background towers in Tutorial (`Z +20..+36`) |
| `BG_DistantGuideFrame` | Tutorial | Far | 7.4×8.9×0.5 | Faint rectangular neon guide frame | Static | Subtle landmark framing the Tutorial exit so the player always has a visual goal (`Z +20..+35`) |
| `BG_LooseCable_Spark` | Tutorial | Mid | 1.5×5.1×1.5 | Hanging loose wire that occasionally spits sparks | `PropSparkBurst` (every 3.5–9s, 3–7 sparks) | Broken-hardware focal point in dark Tutorial rooms (`Z +6..+12`) |
| `BG_HeatRise_Curtain` | Fire | Mid | 7×12×0 | Tall faint vertical heat-shimmer curtain | `DashZone` shader (`M_Prop_HeatRise`, scroll speed 2.5) | Rising thermal distortion over lava/fire pits in W1 Fire (`Z +8..+18`) |
| `BG_Heatsink_Fins` | Fire | Far | 9.8×17.1×1.6 | Tall ember-orange parallel heatsink fin skyline | Static | Signature W1 Fire overheating skyline (`Z +24..+42`) |
| `BG_ThermalPipe_Vertical` | Fire | Mid | 1.5×14×1.5 | Vertical segmented thermal conduit with rising pulse core | `TracePulse` shader (speed 0.8, dash 0.18) | Vertical heat-transport pipes flanking W1 Fire rooms (`Z +8..+16`) |
| `BG_WarningBar_Frame` | Fire | Frame | 7.9×5.9×0.4 | Orange/white industrial warning-stripe frame | Static | Framing W1 Fire hazard zones or overheating machinery (`Z +3..+6`) |
| `BG_DrivePlatter_Ring` | Earth | Far | 8.9×5.2×8.9 | Stacked octagonal hard-drive platter rings in deep green | Static | Signature W2 Earth mechanical storage landmark (`Z +22..+40`) |
| `BG_HeavyMonolith_Stack` | Earth | Far | 5.1×17.7×2.6 | Stacked heavy dark-green monolith blocks | Static | Massive fortress-like W2 Earth skyline pillars (`Z +24..+44`) |
| `BG_Pillar_Cracked` | Earth | Far | 3.2×16×1.8 | Tall green monolith column with `M_Crack` fracture overlay | Static | Weathered/damaged W2 Earth backdrop columns (`Z +22..+40`) |
| `BG_SecurityGate_Frame` | Earth | Frame | 9.6×10.1×1.7 | Heavy rectangular green security archway | Static | Framing W2 Earth checkpoints, doors, or defended passages (`Z +3..+6`) |
| `BG_AirflowStream` | Air | Mid | 14×2.2×0 | Long faint horizontal wind-stream ribbon | `DashZone` shader (`M_Prop_AirflowStream`, scroll speed 2.5) | Ambient wind direction cue in W3 Air skies (distinct from gameplay `GustLane`) (`Z +10..+20`) |
| `BG_CoolingFan_BladeHub` | Air | Far | 15.7×15.7×1.2 | Giant cyan cooling fan with 7 rotating blades | `PropSpin` (Z axis, 15°/s) | Signature W3 Air giant fan arrays (`Z +18..+35`) |
| `BG_FloatingRack_Open` | Air | Mid | 4.4×6.7×1.4 | Open airy wireframe rack gently bobbing in the breeze | `PropDrift` (Sine Bob, Y, range 0.55 u, speed 0.4) | Suspended mid-ground hardware in W3 Air open sky (`Z +8..+18`) |
| `BG_VentGrate_Slats` | Air | Mid | 6.8×6×0.6 | Panel of 12 stacked horizontal vent louver slats | Static | Background air ducts and intake walls in W3 Air (`Z +8..+16`) |
| `BG_Cascade_Strip` | Water | Mid | 3.9×11.1×0.2 | Vertical bundle of 5 waterfall-like pulsing data/coolant streams | `TracePulse` shader (speed 0.8, dash 0.18) | Vertical coolant/data cascades in W4 Water shafts (`Z +8..+18`) |
| `BG_CoolantPipe_Bend` | Water | Mid | 6×6×0.9 | Clean 90° bent coolant pipe section | Static | Routing coolant lines between tanks and platforms in W4 Water (`Z +8..+16`) |
| `BG_CoolantTank_Column` | Water | Far | 3.7×16.6×2.5 | Tall wireframe tank column with animated liquid wave core | `Coolant` shader (`M_Prop_CoolantTank`, wave speed 2, height 0.12) | Signature W4 Water background liquid-cooling towers (`Z +20..+38`) |
| `BG_FrostCrystal_Slab` | Water | Mid | 5.4×7.9×1.7 | Tilted frosted-blue crystalline slab | Static | Icy geometric accent in W4 Water cold zones (`Z +8..+18`) |
| `BG_CoreBus_Radiator` | Aether | Far | 11.2×7×0.9 | Wide dark-violet radiator fin array that randomly glitches | `GlitchFlicker` (4–11s interval, 0.14s dur, 0.18 jitter) | Corrupted BSOD-style machinery in W5 Aether (`Z +22..+40`) |
| `BG_GlitchFrame_Wire` | Aether | Mid | 6.6×5.6×0.3 | Thin violet wireframe rectangle that jitters and flickers | `GlitchFlicker` (4–11s interval, 0.14s dur, 0.18 jitter) | Broken-UI / glitching window frames in W5 Aether (`Z +8..+16`) |
| `BG_InvertedTower` | Aether | Far | 3.6×16.6×2 | Inverted skyscraper hanging downward from the upper void | `GlitchFlicker` (4–11s interval, 0.14s dur, 0.18 jitter) | Ceiling-hanging mirrored skyline in W5 Aether (`Z +24..+44`) |
| `BG_NestedHypercube` | Aether | Far | 7.8×8.2×9.3 | Concentric cube-in-cube wireframe that both bobs and glitches | `PropDrift` (Sine Bob, Y, range 0.85 u, speed 0.3); `GlitchFlicker` (4–11s interval, 0.14s dur, 0.18 jitter) | Signature W5 Aether surreal geometric centerpiece (`Z +22..+42`) |
