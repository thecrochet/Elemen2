# HUB BRIEF: the 3D explorable hub (EKA-87)

Scene: `Assets/Scenes/Hub/HUB.unity` (NOT `OLD_HUB.unity`). Read this file only when `CURRENT_TASK.md` names a hub phase.
Progress and decisions live in `AI_CONTEXT/HUB_PLAN.md` (created in Phase 0, ticked as you go).
Concept art: `AI_CONTEXT/hub_refs/`. Look at `01_layout_iso.jpg` and `02_lobby_conduit.jpg` in Phase 0 only;
open the others only when a phase needs that zone. They are mood and shape references, not exact plans.

## 1. Fantasy
The hub is the inside of an old PC that the elements kept living in. Fully 3D and free-roaming, like Mario 64's
castle grounds or the Donkey Kong Country overworld. NOT 2.5D. It is MUCH bigger than the current scene.
A central CPU-socket lobby with a glowing CPU cube, four floating world chips around it, and a fifth world
hanging upside down from the ceiling. Every chip starts dark and sad (grey, dim grid, dead sparks).
Solving its access puzzle powers it up in its colour.
Art now: **pure neon grid** (Elemento/NeonGrid + NeonBlock), black void, fog allowed. Rust, moss, ice,
melted/bent parts come in a later dressing pass: leave room, do not build them now.
Earth is **green** neon (the concept art shows brown rubble: use it as shape reference only).
Background: a faint giant neon grid on far walls, floor and ceiling, as if inside a PC case (very dim, far away,
never competing with gameplay). Music: one calm, void-like ambient track for the whole hub (later phase, not now).

## 2. Hard rules for this task
- Reuse first. Already in the project: `HubLock`, `HubContact`, `HubPortal`, `HubArrival`, `StarGate`,
  `HubCameraFlip`, `SkinShop`, `SecretPortal`, `Lock_Fire/Earth/Air`, `Debris_Earth`, `Blocks_air`, `Fire_Slates`,
  `DestructibleObject` (`BreakableByDash` / `BreakableByGroundPound`), `GravityPad` (Vapor/Ice), `IceSurface`,
  `BouncePad`, `MovingPlatform`, `Checkpoint`, `RespawnManager`, `Hazard`, `Diamond`, `Atom`, `NeonBlock`,
  `HubColorBuilder` (menu Elemento/Hub/Apply Hub Colors).
- Player: `Player` prefab with `CC_ELEMENTO.IsSideScroller = false` (camera-relative 3D). Verify it.
- Pillars: tight snappy controls, respawn in about 0.5 s, readability before beauty.
- Real reach: read jump height, double jump, dash distance, run speed (RunSpeed is 16 in code, verify the
  prefab) from the Player prefab and write them at the top of `HUB_PLAN.md`. Gaps: "easy" = 60 % of max reach,
  "needs the power" = more than base reach but under 85 % of powered reach.
- Geometry comes from ONE re-runnable editor builder: `Assets/Scripts/Hub/Editor/HubLayoutBuilder.cs`, menu
  `Elemento/Hub/Build Layout`, driven by a data table per zone. Dialog first (lists what it creates/replaces),
  only touches objects under a root called `HUB_LAYOUT`. Existing hand-made objects are moved, never deleted.

## 3. Map and scale (Y up, lobby centre = origin, North = +Z, player spawns south facing north)
Scale goal: crossing one world chip at full run takes about 6 to 8 s; the whole hub feels like a place,
not a menu. Phase 0 may adjust numbers within about 20 %, and logs why.

| Zone | Centre | Floor Y | Size | Lit colour | Opened by |
|---|---|---|---|---|---|
| Lobby (CPU socket, plus shape) | 0, 0 | 0 | ~60 x 60, CPU cube ~8 tall in the middle | white-cyan | always on (low glow) |
| Skin shop chip | south of lobby, ~(0, -45) | 0 | ~16 x 16 floating, reached by stepping cubes | cyan | always on |
| Fire chip | NW (-120, +120) | 0 | ~100 x 100 | red | 2 contact panels, base power |
| Earth chip | NE (+120, +120) | 0 | ~100 x 100 | green | dash through a pile of cubes (dash only) |
| Air chip | SW (-120, -120) | about -25 (sunken motherboard) | ~100 x 100 | white | ground-pound a floor hatch |
| Water chip | SE (+120, -120) | about +20 (raised on pillars and pipes) | ~100 x 100 | blue | double jump up the last step, then ground-pound activator |
| Core (5th world) | above lobby | ceiling ~+60, upside down | ~50 x 50 | purple | gravity flip up the central conduit |

(Orientation follows the concept art: Air and Water are SWAPPED compared to the current scene. Move `Chip_Air`/`AirPortal`/`Air_Return` to the SW and `Chip_Water`/`WaterPortal`/`Water_Return` to the SE.)

- Each chip links to the lobby by a **connector**: a wide PC cable / trace bridge. Missing, broken or dark until
  the chip opens (`HubLock.ShowWhenOpen` / `HideWhenOpen`).
- Each chip has an **Entrance Pad** at its lobby end = a `Checkpoint`. Falling or dying in a chip respawns there.
  Each connector's lobby end has a lobby `Checkpoint`, so returning to the lobby resets respawn to the lobby.
- `RespawnManager.KillY` under the lowest floor (Air), `KillTopY` above the Core ceiling.
- Each world's level portal sits at the far end of its chip (move `XPortal` and its `X_Return` in `HubArrival`).
  Coming back from a level puts the ball at that portal with the level select open (current `HubArrival`
  behaviour, `ReopenLevelSelect = true`). Keep it.
- Floating satellite bits (single cubes, small chips, RAM sticks) around the edges: decoration and secret routes.

## 4. Zones

### Lobby (concept art: plus-shaped CPU board, glowing CPU cube)
- The CPU cube in the middle is the visual anchor. Circuit traces run from it toward each connector and light
  in the world's colour when that world opens. **The cube lights one face per opened world**: each side face
  faces its world's chip and glows in that colour; the top face glows purple when the Core opens. Faces are
  separate child objects listed in each `HubLock.ShowWhenOpen` (lit face) / `HideWhenOpen` (dark face).
- **Central gravity shaft** (see `02_lobby_conduit.jpg`): a neon tower beside or through the CPU with a beam
  up to a ring on the ceiling. This is the main **gravity shaft** (see section 4b). With the gravity power,
  flipping inside it carries the ball up to the Core (`HubCameraFlip` turns the camera).
  A `HubContact` at the ceiling end lights the Core purple.
- Looking up from anywhere in the lobby you see the Core world upside down, dark.
- Skin shop: `SkinShop` prefab (arcade cabinet terminal) on its own small floating chip south of the lobby, near
  spawn, reached by a few easy stepping cubes. First thing a new player can explore.

### 4b. Gravity shafts (the ONLY places where gravity flip works in the hub)
- In the hub the gravity flip power works only inside a gravity shaft. Outside, the flip button does nothing
  (and the power cross shows the flip icon dimmed, if it already reads the allowed powers).
- Look: a purple neon column, clearly readable from far away: a glowing ring on the floor and a matching ring on the
  ceiling, faint vertical light lines between them, and rings slowly rising inside (idle shader animation, no
  idle particles). Same look everywhere so players learn it once.
- Every walkable ceiling in the hub (Water canopies, Earth underside nook, Core world) sits fully inside a
  shaft volume. If the ball leaves a shaft while flipped, it returns to normal gravity (same as an Ice pad).
- `GravityPad` Vapor/Ice pads keep working everywhere (they do not need the power); they are how Water teaches
  the idea first, and Water's pads sit inside shafts so the look is introduced with them.
- Main shaft: lobby, conduit tower to the Core ring. Small shafts: Earth nook (Secret B), Water canopies, Core
  hanging structures, Secret E above the shop chip.

### Fire chip (red). Needs base power. Return with double jump and dash
- Access: the connector is broken; sparks/lightning arc across the gap. Two contact panels, one on each side
  near the break, touched with the base ball (`HubContact` Touch mode). Both touched -> `Lock_Fire` opens ->
  the connector rebuilds, the chip lights red.
- Inside: lava pits (`Hazard`), stepped block towers, simple 3D platforming, NO enemies.
- Secret A: a tall tower whose top needs double jump -> secret level portal.
- Hidden stash: dash-only blocks hide diamonds.

### Earth chip (green). Needs dash. Return with gravity
- Access: a big pile of tumbled cubes blocks the connector (`Debris_Earth`, dash only, chain reaction).
  Dashing through it opens `Lock_Earth` (no pad: ground pound is only earned in the Earth world).
- Inside: bounce pads (`BouncePad` Spring) to parkour over holes.
- Secret B: a nook whose hidden tunnel is on the UNDERSIDE of a slab, only walkable with gravity flip
  (marked by a small gravity shaft) -> secret portal + Atom 28.

### Air chip (white). Needs ground pound. Return with double jump
- Access: a ground-pound-only floor hatch on the connector (`Blocks_air`, ground pound only). Smash it ->
  `Lock_Air` opens, the sunken chip below lights white.
- Look: the cleanest tunnel you can make, looking down at a motherboard (traces, chips as platforms, vent grates).
- Several ground-pound floors stacked downward reach new places. Moving platforms (`MovingPlatform`) bring the
  player back up; at least one returns to lobby level.
- Double jump makes the parkour easier on return. Secret C at the deepest layer + Atom 29.

### Water chip (blue). Needs double jump. Return with gravity
- Access: the raised chip is visible from the lobby from the start. A stair of stepping blocks/pipes leads up;
  the last step is just over base reach (double jump). On top, a **ground-pound activator pad** (`HubContact`
  GroundPound) powers the chip and opens the connector for easy return.
- Inside: the first lesson of the gravity language. Vapor and Ice pads (`GravityPad`) flip you between floor and
  ice "canopy" ceilings; every walkable ceiling sits under a gravity shaft. Ice platforms with different grip
  (`IceSurface` 40/20 mild, 40/8 very slippery), some on `MovingPlatform`. Pillars, pipes, neon waterfalls.
- With the gravity power, navigation becomes easy. Secret D on top of the canopy + Atom 30.

### Core world (purple). Needs gravity
- Reached only by the central conduit. Hangs from the ceiling, upside down, with hanging structures (blocks,
  pipes, chips dangling down like stalactites) that the ball climbs and explores while gravity-flipped.
  Mark them with gravity shafts. `CorePortal` at the end of that climb.
- Secret E: on the ceiling side of the lobby, above the shop chip.

## 5. Collectibles
- **30 diamonds** (shop currency, user decision 2026-12-12), placed on the spots marked by the Phase 5A fun pass. Most are
  behind powers you only have on the way back (backtracking reward). Diamond `Id` 0 to 29, unique.
- **3 atoms**: notes 28, 29, 30 (Secrets B, C, D).
- **5 secret level portals**: `SecretPortal` + `StarGate`, cores required in unlock order: A 15, B 35, C 60,
  D 90, E 120. Secret level scenes do not exist yet: the portal shows its count and stops there. Do not create
  level scenes.

## 6. Code gaps (the ONLY new code for this task; small; report each)
1. `HubContact`: add an Inspector choice `Touch | GroundPound | Dash` (default Touch so existing contacts keep
   working). Reuse the ground pound shockwave / dash hit CC_ELEMENTO already sends to `DestructibleObject`.
2. `Diamond` saves only when a `LevelManager` finishes, so hub diamonds never count. Add the rule `Atom` already
   has (no LevelManager = save on touch). `ShopSave` counts at most 4 ids per scene (`MaxDiamondsPerLevel`);
   the hub scene must count 20. Keep the save keys unchanged.
3. Dark/lit look: first try `HubColorBuilder` + `HubLock.ShowWhenOpen/HideWhenOpen` (dim group + lit group).
   Only if that is clumsy, add `HubSocketGlow` (fades NeonGrid emission with a MaterialPropertyBlock when its
   HubLock opens).
4. Free orbit camera with Cinemachine 3 components, no script: `CinemachineOrbitalFollow` (three rings),
   `CinemachineRotationComposer`, `CinemachineInputAxisController` (mouse + right stick), `CinemachineDeoccluder`.
   Recentres behind the ball after ~2 s without camera input. Compatible with `HubCameraFlip`. Big hub = test
   that the camera never sits inside geometry.
6. `GravityShaft` (new, `Assets/Scripts/Hub/`): trigger volume (box size in the Inspector) that allows the Water
   power while the ball is inside, using `CC_ELEMENTO.SetLoadout` (the hub has no `LevelLoadout`; add a hub
   default with Water removed). On exit while flipped, put the ball back to normal gravity using the same path
   an Ice `GravityPad` uses. Several shafts can overlap. Do not change `CC_ELEMENTO`; if that is impossible,
   stop and explain why.
5. Hub powers: find how the hub decides which powers the player has (saved boss rewards, `LevelLoadout`,
   `PlayerLab`) and report it. Testing every lock needs a way to grant powers; if none exists, say so.

## 7. Who does what
- **Claude Code (thinker, coder, reviewer):** plans each phase, writes all C# (scripts, builders, data assets),
  writes the next `CURRENT_TASK.md` for Antigravity with exact steps and values, and reviews Antigravity's
  result afterwards (`git diff --stat`, Console, the phase's "Done when" checks).
- **Antigravity (executor):** scene assembly through the Unity CLI in `level` mode: runs the builders, places
  and wires prefabs, sets Inspector values, edits `HubLayout.asset`, places collectibles, tests in Play mode.
- Never both at the same time on the same scene. The user commits between each hand-off, so every review
  is a clean diff.
- Each phase = (A) Claude Code: code + next task file -> commit -> (B) Antigravity: scene -> commit ->
  (C) Claude Code: short review and fixes, ticks HUB_PLAN.md.

## 8. Phases (one phase = one session, then /clear)
| # | Phase | Mode | Writes |
|---|---|---|---|
| 0 | Audit + `HUB_PLAN.md`: reach numbers, final coordinates per zone, answers to the 5 gaps, risks, checklist | audit | HUB_PLAN.md |
| 1 | `HubLayoutBuilder` + greybox: lobby, shop chip, 5 chips, connectors, entrance checkpoints, kill heights, orbit camera | build | builder, scene |
| 2 | Access puzzles: gaps 1, 3 and 6 (gravity shafts), the 5 locks wired, dark/lit states, portals and HubArrival returns moved | build | Hub scripts, scene |
| 3 | Fire + Earth interiors | build | builder table, scene |
| 4 | Air + Water interiors | build | builder table, scene |
| 5 | FUN PASS: playful optional routes per chip and lobby (dash zones, barrels, pad chains...), Air lid opaque, 30 diamond spots | build | layout, scene |
| 6 | Lobby details, gap 2, 30 diamonds, 3 atoms, 5 star gates | build | scene, 2 scripts |
| 7 | Verify: Console clean, every gap vs reach numbers, every lock opens, every respawn works | audit | report |

Stop at the end of each phase and report. Never start the next phase by yourself.
