# HUB DARK BRIEF: "the player lights the hub" (Phase D, before the fun pass)

Read this only when `CURRENT_TASK.md` names Phase D. Progress goes in `AI_CONTEXT/HUB_PLAN.md` (new section "Phase D").
User priority: this is the most important hub task. Reference: `AI_CONTEXT/hub_refs/` + the "Variant 4, minimal light"
screenshot (ball halo, dim CPU cube, everything else near black) + an aurora / nebula clip (purple, teal, blue curtains
with fine sparkling motes).

## 1. Fantasy
The hub starts as a dead, dark machine. The only light is the ball (its halo) and a dim glow around the spawn and the
CPU cube. The four world chips and the Core are only *discerned* far away: faint outlines, a landmark silhouette, no
detail. Each solved access puzzle powers a world up and it lights in its colour; the lobby and the sky get a little more
alive with every world opened (aurora brighter, more motes). Prototype focus for players: tutorial -> conductor puzzle
in the lobby -> cross the Fire bridge -> Fire level portal right after the bridge.

## 2. Reuse first (already in the project, made for the tutorial)
- `NeonGrid.shader` dark light model (`_ElementoDark*` globals), driven by `TutorialLightDirector`: world light,
  the HALO around the ball, 8 flash points, prop faint glow (`_LightGroup` = 1 on prop materials), wisps.
- `ElectricArcs`, `MusicFlash`, `AmbientMotes` (+ `VFX_AmbientMotes.vfx`), `DustPlumes` (`Assets/Scripts/Flow/Tutorial/`).
- `HubSocketGlow` (per chip dim -> lit), `HubLock`, `HubContact`, `DestructibleObject` (crack stages, chain reaction),
  `DashZone` Hint mode, props in `Assets/Prefabs/Props/` (e.g. `FX_SparkArc`, `BG_DrivePlatter_Ring`, `BG_Pillar_Cracked`).
- The tutorial must look and play EXACTLY as before. Any shared code change keeps tutorial defaults.

## 3. Darkness and light (code: Claude Code)
- A hub light director drives the same shader globals (generalise `TutorialLightDirector` only if the tutorial stays
  identical; otherwise a `HubLightDirector` that sets the same globals).
- World light comes from ZONES, not from X: lobby around spawn and the CPU cube = low (about the tutorial's 0.15 to 0.2);
  each world chip = near 0 (faint outlines only) until its `HubLock` opens, then it rises to its lit level over about
  3 s with a flash. Because the shader's world light is global, chips need a per-renderer light value (for example a
  `_ZoneLight` set through the MaterialPropertyBlock `HubSocketGlow` already uses). Smallest shader change, tutorial
  unchanged.
- The ball halo is always on in the hub (bigger than the tutorial's, the hub is 3D and wide: start about inner 3, outer
  9, Inspector).
- Each opened world raises the lobby light a little (5 worlds = the lobby fully alive).
- URP fog (scene Lighting settings, not Project Settings): dark, so distant chips read as silhouettes.
- Flash points budget (8): music 3, conductor sparks 2, electric arcs 2, 1 spare for lock-open bursts.

## 4. Fire conductors: the first puzzle (code + layout)
- Two conductor pads INSIDE the lobby (the only area the new player has), far from the Fire bridge (at least 25 u from
  the bridge start), at least 35 u apart, not both visible from the spawn: finding them is the puzzle. One may sit on a
  dais or pylon reached with easy steps. Base power only (jump + wall jump).
- Look: a big socket plate with a slow pulsing ring and down-chevrons ("step here"); dead cable traces run on the floor
  from each pad to the broken bridge gap (they guide the eye). Rare short spark bursts while idle (event bursts only).
- Step on a pad: it charges with electricity (arcs + flash point + sound), and a light pulse runs along its cable toward
  the bridge. The charge lasts `ChargeSeconds` (Inspector, default 8): the cable glow drains back as a visible timer.
  If the other pad is not stepped on in time, the charge fizzles out (spark + sound) and the pad goes dark again.
- Both charged at the same time: a big arc jumps across the bridge gap, the bridge rebuilds, the Fire chip lights up.
  Saved as today (`HubOpen_Fire`); once open, the pads stay lit.
- Timer tuning: the run route between the pads should take about 60 % of `ChargeSeconds` at run speed.
- Code: `HubContact` gets a charge time (0 = stays on forever = today's behaviour, so other contacts are unchanged) and
  UnityEvents (Charged, Discharged); `HubLock` opens only when all its contacts are charged at the same moment.
- Move `FirePortal` (the Fire level select) right after the bridge, on the Fire entrance area, with `Fire_Return` 4 u
  inward. The Fire interior behind stays explorable but optional.

## 5. Earth blocker (dash): from grey cube to a landslide puzzle
- Replace the 3 grey slabs with a landslide of tumbled earth blocks of mixed sizes and tilts, green glowing cracks
  (pre-cracked look), a cracked drive platter wedged in it (`BG_DrivePlatter_Ring` or similar, decoration).
- One clearly cracked, brighter KEYSTONE block at dash height, with `DashZone` Hint chevrons on the floor pointing at it.
  Dashing it triggers the chain reaction that brings the whole pile down (existing chain reaction).
- Keep the rules: dash only, top >= 7.5, width >= 24 (wall-kick and go-around tests from 3B), `Lock_Earth` opens when
  every block is broken.

## 6. Air blocker (ground pound): a pin puzzle
- The hatch over the lid hole is held by 3 big chip PINS (green, pound only, down-arrow symbol on top), spread around the
  hatch, one on a small raised ledge. Pound each pin down (it sinks / breaks with a green burst and its trace lights).
  All 3 down: the hatch drops open (`Lock_Air` Blocks = the 3 pins; hatch in HideWhenOpen).
- Nothing else breakable within ground-pound reach of the pins.

## 7. Air see-through bug
- Every walkable surface and every lid in the hub uses an OPAQUE fill (`_FillAlpha` 1, dark fill, grid on top).
  Transparent fills on overlapping surfaces cause the sorting "bugs" seen inside Air. Glass only for small accents that
  never overlap another transparent surface. The world under the lid must not be visible from the lobby.

## 8. Water access: double jump, then glide
- Keep 1 or 2 easy first steps, then the climb becomes impossible without double jump almost at once (double-jump
  height gates with tilted lips, see HUB_PLAN section 8 wall-jump facts), then at least one glide gap longer than 14
  (more than jump + dash = 13.1), then the landing with the ground-pound pad. Every gate checked against the reach table.

## 9. Closed-off worlds
- Before a world is open: near black, faint outlines, fog; its landmark only as a silhouette. No detail readable from the
  lobby. After: lit in its colour.

## 10. Life: aurora and motes (VFX, synced to the HUB music track)
- Sky aurora: slow curtains of light far above and around the hub (150 to 350 u), purple / teal / blue like the
  reference, breathing with the HUB music (reuse `MusicFlash`'s analysis). Shader ribbons are fine; VFX Graph strips if
  practical. Very dim at the start, brighter with each world opened.
- Floating motes in the void and around the lobby (reuse the `AmbientMotes` / `VFX_AmbientMotes` approach), denser near
  lit areas, twinkling with the music.
- No idle particles on gameplay objects. Decoration never brighter than gameplay (Bloom threshold rules, PROPS_LIST 2).
- Find the HUB track in `HUB.unity`; if there is none, ask the user.

## 11. Split
- Claude Code D1 (Opus, high effort): sections 3, 4 (code), 10, 7 (materials); layout data for 4, 5, 6, 8 in
  `HubLayout.asset`; then writes `CURRENT_TASK_D2.md`.
- Antigravity D2 (Gemini 4 Neon, medium): scene wiring and placement, lighting/fog settings, Play-mode tests.
- Then the fun pass (5A/5B, with the backdrop) and the collectibles (6A/6B), unchanged except that they must respect
  this darkness (new routes inside dark zones still read thanks to the halo).
