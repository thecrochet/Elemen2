# Design Rules (Gameplay & Level Metrics)

Status tags: `[LOCKED]` decided, do not change · `[OPEN]` undecided, ask · `[BUILT]` exists in project · `[PLANNED]` not built.

## Pillars [LOCKED]
1. Runs perfectly smoothly (60+ FPS, zero per-frame allocations).
2. Death to running again in about 0.5 s; no loading, no menus; retries are identical (`IResettable`).
3. Controls always tight: snappy, never floaty. Difficulty comes from level design and hazards, never sluggish input.
4. Readability beats beauty: Square = safe ground, Triangle = danger/hazard, Hexagon = bounce pad.

## Player & Powers
- **2.5D Plane:** 3D visuals with `Z = 0` locked. `[LOCKED]`
- **Power Order (`PowerUpType`):** `Fire = 0`, `Air = 1`, `Earth = 2`, `Water = 3`, `None = 4`, `Aether = 5` (never reorder). `[LOCKED]`
- **Elemental Verbs:**
  - **Base Spark (`None`):** Neutral gold ball with electric arcs; resting state between moves. `[LOCKED][BUILT]`
  - **Wall Jump = base Electricity:** earned at the end of the tutorial (saved forever by `PowerUnlockCeremony`, Power = None). Not an element power. `[LOCKED][BUILT]`
  - **Dark Aether (`Aether`):** Dormant dark seed in the tutorial; returns as the hidden final power. `[LOCKED][BUILT]`
  - **Fire:** Horizontal Dash (`28 u/s`, `0.15 s`, `4.2 u` reach; breaks `DashWall` / `CrackedBlock`). `[LOCKED][BUILT]`
  - **Earth:** Ground Pound (`40 u/s` slam; breaks stacked blocks; super-launches off `BouncePad` and `EarthHoverPad`). `[LOCKED][BUILT]`
  - **Air:** Double Jump + Glide (`3 u/s` max fall speed). `[LOCKED][BUILT]`
  - **Water:** Gravity Flip (wall jump is no longer Water: see Electricity above). `[LOCKED][BUILT]`
- **Progression & Gates:** Bosses permanently unlock powers (`Unlocked_Powers`); per-level `LevelLoadout` sets `AllowedPowers`. Crossing an `ElementGate` grants that element for the current run (resets to checkpoint/start state on death). `[LOCKED][BUILT]`
- **Power Card:** the first time per save file a gate lends a power the player does not own, a "NEW POWER" blueprint card explains it (game and clock frozen, Jump closes). The lent power is unstable: its charge % is below 100 (tutorial Base gate 50 %; elsewhere levels before this one / levels in the world, minimum 10 %, max 99 %). Only the boss (or the tutorial celebration) gives 100 %. `[LOCKED][BUILT, style pass in progress]`
- **Ball Morph & Cues:** Ball rests in gold Base Spark, morphs into the active element shader during moves, dims when mid-air charges are spent, and flashes when recharged (landing or `RechargeOrb`). `[LOCKED][BUILT]`
- **Optional Sprint:** Toggleable Run button (`16 u/s` vs `11 u/s` walk) with subtle trail. `[BUILT]`

## Physics & Reach Ruler (Keep Standard Platforming <= 85% of Max) [LOCKED]
- **Full Jump (held):** height `3.15 u` (keep vertical steps `<= 2.7 u`), flat gap `6.1 u` (walk) / `8.9 u` (run).
- **Short Hop (tapped):** height `1.26 u`, flat gap `2.5 u` (walk) / `3.8 u` (run).
- **Fire Dash:** horizontal `4.2 u` (`28 u/s` for `0.15 s`); Jump + Apex Dash reaches `10.3 u` (walk) / `13.0 u` (run).
- **Earth Ground Pound & Bounce Pad:** Normal pad height `4.8 u` (`7.5 u` walk / `11.0 u` run); Ground-Pound pad height `11.4 u` (`11.6 u` walk / `16.9 u` run).
- **Air Double Jump & Glide:** Double jump height `6.3 u` (`10.5 u` walk / `15.3 u` run); Glide fall rate `3 u/s` (`14.9 u` walk / `21.6 u` run from jump apex).
- **Wall Jump (base Electricity):** Optimal shaft width `3 to 5 u` (`2.4 to 2.8 u` vertical gain per hop).

## Level Rules & Pacing [LOCKED]
- One continuous space, one new concept per level.
- **Speedrun time targets (World 1):** levels 1-4 `10–15 s`; 5-9 about `20 s`; level 10 (mid-world) about `30 s`; 11 and up `30–45 s`; boss `90–100 s`. Worlds 2-4 follow the same curve and may run a bit longer.
- **Checkpoint Rule:** Maximum 1 checkpoint per level, placed strictly on a flat, stable floor.
- **Safety & Endings:** Line continuous solid safety floors under long aerial/glide sections to prevent unfair void drops, and end every level with a flat, obstacle-free run-up (`>= 6 u`) before `End_Portal`.
- **Control Prompts:** Show `TutorialSIgn_*` / `ControlPrompt` only when a new input appears.
- **Stars (players see "Chips"; called Cores before END1b, the code keeps Stars):** 0–3, depend only on finish time. Stars unlock secret levels and the secret world. Worlds open by beating the previous boss; boss doors need no stars.
- **Diamonds:** currency for ball skins in the Hub shop. Exactly 3 in every level, hidden or hard to reach. Saved when the level is finished.
- **Atoms:** narrative explanation pieces. 30 in total, each gives one story note and one piece of a large atom; collecting them also unlocks rewards. Mostly in levels (saved on finish), a few in the secret portals of the hub (notes 11, 12, 28, 29 and 30, saved on pickup), none in boss levels. A hub race gives no atom: its reward is the travel ring of its world.
- **World 1 (Fire) Structure:** Tutorial + 16 levels: 15 levels + the boss at `1-16` (user decision Dec 18 2026). Dash is introduced at `1-6`.

## Tutorial exceptions (`Tutorial/W0_Tutorial.unity` only) [LOCKED 2026-12-12]
- Nobody can die: no hazards, no kill pits; every gap has a catch floor with a way back up.
- No timer, no stars, no HUD, no checkpoint. Prompts appear only when the player waits long or fails several times.
- Starts dark (Aether ball); the base gate gives the gold look and the wall jump for the run; the celebration portal saves it forever.
- Full spec: `AI_CONTEXT/TUTORIAL_BRIEF.md`.

## Hub exceptions (`HUB.unity` only)
- The hub is 3D: the Player has `IsSideScroller = false`; movement follows the orbit camera.
- Many checkpoints are allowed (the 1-checkpoint rule is for levels).
- Wall jump is a base power (Electricity), not part of Water: assume the player always has it.
- Gravity flip works only inside a purple **gravity shaft**; leaving a shaft upside down brings you back down. `GravityPad`s work everywhere.
- Locks: chips are dim until their access puzzle is solved (saved on this computer).

## Level Objects
- **Built (`[BUILT]`):** `Hazard`, `RotatingSaw` (`Saw_Slow`, `Saw_Fast`), `SpinArm`, `StompBlock`, `Cannon`, `FireJet`, `LavaLeaper`, `BouncePad`, `EarthHoverPad`, `DestructibleObject` (`CrackedBlock`), `DashWall` (`DashWall_DashOnly`, `DashWall_Tough`, `DashWall_ChainRow`), `CrumblingBlock`, `MovingPlatform`, `OneWayPlatform`, `IceSurface`, `DashZone` (`Hint`, `Boost`, `Hold`; the old Lane, Charge and SuperDash modes are removed), `ElectricCable`, `TeleportPortal`, `ElementGate` (`Fire`, `Earth`, `Water`, `Air`, `Aether`, `Base`), `RechargeOrb`, `Checkpoint`, `CameraZone`, `Diamond`, `Atom`, `StartPortal`, `End_Portal`, `TutorialSIgn_*`.
- **Visual Rule:** No idle particles on static level objects; short event bursts only (`FireJet` and `LavaLeaper` may show warning effects).

## Bosses [LOCKED Names. OVERHEAT.SYS is BUILT (`W1_L16`), the others are PLANNED]
- `OVERHEAT.SYS` (Fire), `DEFENDER.BIN` (Earth), `FAN.DRV` (Air, alternate name `[OPEN]`), `CACHE_PURGE.BAT` (Water), `BSOD.SYS` (Final).
- Presented as high-intensity 90–100 s survival sprints announced via full-screen **System Alert Cards** (never the word "BOSS").