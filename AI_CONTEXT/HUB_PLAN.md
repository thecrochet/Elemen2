# HUB PLAN (EKA-87): progress and decisions for the 3D hub

Written in Phase 0 (audit) on 2026-12-10. Source: the Unity Editor (HUB.unity open) and the scripts.
Tick each item the moment it is done. The brief is `AI_CONTEXT/HUB_BRIEF.md`.

## 1. Real reach (read from the Player, not guessed)

**Where the numbers come from:** `Assets/Prefabs/Player/Player.prefab`, component `CC_ELEMENTO`.
- The prefab has `IsSideScroller = True`. The HUB scene's Player overrides it to **False** (verified), so movement is 3D, relative to the camera.

| Field | Value | Note |
|---|---|---|
| MaxGroundSpeed / MaxAirSpeed | 11 / 11 | walking |
| UseRun / RunSpeed / RunAcceleration | True / 16 / 45 | hold Run; while it is held, speed in the air is also capped at 16 |
| Gravity | -70 | |
| FallGravityMultiplier | 1.4 | so the ball falls at 98 |
| JumpStrength | 21 | upward speed |
| MaxFallSpeed | 28 | |
| JumpCutMultiplier | 2.5 | releasing jump early cuts the jump short |
| DashSpeed / DashDuration | 28 / 0.15 s | 4.2 u per dash |
| DashKeepSpeedFraction | 0.6 | |
| WallJump H / V | 12 / 20 | |
| WallStickTime | 0.5 | intended (user, 2026-12-10) |
| GroundPoundSpeed | 40 | |
| GroundPoundRadius | 1.5 | intended (user, 2026-12-10) |
| GlideFallSpeed | 3 | |
| FlipLaunchSpeed | 10 | |
| Ball | radius 0.5 | |

**Which power gives which move** (`CC_ELEMENTO.cs:2420-2433`):

| Power | Gives |
|---|---|
| Fire | dash |
| Earth | ground pound |
| Air | double jump **and glide** |
| Water | gravity flip |

Wall jump is "Electricity" (`Unlocked_Electricity`, given by the tutorial), so assume the player always has it in the hub.

**Computed reach** (formula: jump height = speed² / (2 × gravity))

| Move | Max height | Flat gap: walking (11) / running (16) |
|---|---|---|
| Jump | **3.15** (0.30 s up, 0.25 s down) | 0.55 s in the air: **6.1 / 8.9** |
| Double jump | **6.3** if used at the top of the first jump | up to about 1.1 s in the air if used at the last moment: **12.2 / 17.7** |
| Jump + dash | 3.15 | about **13.1** running (8.9 + 4.2; the dash ignores gravity and is horizontal only, confirmed by user 2026-12-10) |
| Wall jump | +2.86 per kick | – |
| Glide | – | very long: treat it as unlimited |

**Gap rules** (brief section 2)
- "Easy" = 60 % of max reach: height ≤ **1.9**, gap ≤ **5.3**.
- "Needs the power" = more than base reach and under 85 % of powered reach:

| Gate | Allowed range | Use |
|---|---|---|
| Double-jump height gate | 3.6 to 5.3 | **4.5** (Water's last step uses 4.7) |
| Dash gap gate | 8.9 to 11.1 | **10** |
| Double-jump gap gate | 13.1 to 15.0 | **14** (must be more than jump + dash, because the player already has dash by then) |

**Order the powers are earned:**
- Fire (base) gives dash.
- Earth (needs dash) gives ground pound.
- Air (needs ground pound) gives double jump.
- Water (needs double jump) gives flip.
- Core needs flip.

This matches the "Opened by" column in the brief.

## 2. Final coordinates
Y is up, the lobby centre is the origin, North is +Z.
**Phase 1A:** the exact boxes now live in `Assets/Data/Hub/HubLayout.asset` (edit there, then run
`Elemento/Hub/Build Layout`). This section is the summary.

**Decision (user):** the lobby is a square on the grid, and the bridges leave from its corners at 45°.

| Zone | Centre | Floor Y | Size | Notes |
|---|---|---|---|---|
| Lobby | 0, 0 | 0 | 60 x 60, plus shape (corners notched 10 x 10) | CPU cube 8 x 8 x 8 at the origin |
| Main gravity shaft / conduit | 10, 10 | 0 to 60 | shaft volume 8 x 60 x 8 | clear of the CPU cube; rings at y 0 and y 60 |
| Spawn | 0, -24 | 0 | – | faces +Z |
| Skin shop chip | 0, -57 | 0 | 16 x 16 | 3 stepping cubes (3 x 3, gaps 2.5, tops at Y 0) from the lobby south edge (z -30) |
| Fire chip | -120, +120 | 0 | 100 x 100 | |
| Earth chip | +120, +120 | 0 | 100 x 100 | |
| Air chip | -120, -120 | -25 | 100 x 100 | layers at -25 / -32 / -39 |
| Water chip | +120, -120 | +20 | 100 x 100 | on pillars |
| Core | above the lobby | ceiling 60 | 50 x 50, hangs from Y 60 down to about 45 | upside down |

**Scale check:** a 100 u chip takes 6.25 s to cross in a straight line at run speed, or 8.8 s corner to corner. The lobby takes 3.75 s. Size kept at 100.

**Bridges (connectors)**
- Width 8, at 45°. They start at the **notch's inner corner (±20, ±20)** (the notches stay).
- Fire: 75 u long in three pieces; the middle piece (20 u, more than jump + dash) is the broken part that
  appears when `Lock_Fire` opens.
- Earth: 75 u, one piece. Air: 72 u, ends just before the hatch.
- Water: the stair (below) is the way up. `Bridge_Water` is the return ramp beside it, from (27, 0, -13)
  to the chip edge (84, 20, -70), about 14°; it appears when `Lock_Water` opens.
- Each connector has a checkpoint at its lobby end. Each chip has an Entrance Pad checkpoint.
  The Core has none (a respawn resets gravity, so a ceiling checkpoint would drop the ball).

**Portals and returns**
- Each `XPortal` goes on the chip's far corner (±160, ±160), at that chip's floor height.
- Each `X_Return` (in `HubArrival`) goes 4 u inward from its portal.
- This swaps Air and Water compared to the current scene: Air moves to SW and Water to SE.

**Air chip**
- The pit is sealed: walls from y -40 to -1 around it and a see-through lid (top at y 0).
- The only way in is an 8 x 8 hole in the lid at (-76, -76), just past the bridge's end. `Blocks_air`
  covers it (Phase 2). Dropping through lands on the -25 floor, on the Air entrance checkpoint.
- Ground-pound floors stack downward: -25, -32, -39 (Phase 4).
- Secret C and Atom 29 are at -39.
- A `MovingPlatform` runs from -39 up to 0. **Phase 4:** it needs a second hole in the lid; that hole must
  not become a second way down.

**Water chip**
- Stair along the diagonal from (20, -20): 9 blocks 4 x 4, 3 u gaps, tops 1.7 to 15.3.
- The last step rises 4.7 to a 1 u thick landing at y 20 (needs the double jump), 1 u further out.
- The ground-pound activator pad goes on that landing.

**Core and kill heights**
- Secret E is on the ceiling side above the shop chip: slab `SecretE_Ceiling` (underside y 60, at 0, -60)
  inside the small shaft `Shaft_SecretE` (moved along with the chip).
- Core: slab 50 x 50, underside at y 60.
- `RespawnManager`: KillY **-55** (now -15), KillTopY **75** (now 40).

## 3. Gravity shafts (brief section 4b, logged at the user's request)
- In the hub, gravity flip works **only inside a gravity shaft**. Outside a shaft, the flip button does nothing.
- If the ball leaves a shaft while flipped, it goes back to normal gravity, the same as touching an Ice pad.
- Vapor and Ice `GravityPad`s keep working everywhere.
- Every walkable ceiling sits fully inside a shaft.
- Shafts:
  - Main: the lobby conduit up to the Core ring.
  - Small: the Earth nook (Secret B), the Water canopies, the Core hanging structures, and Secret E above the shop.
- Look: a purple neon column with a floor ring, a ceiling ring, faint vertical lines and slowly rising rings. The same look everywhere.

## 4. Answers to the code gaps

**1. HubContact Touch / GroundPound / Dash.** Decision (user): HubContact checks the player's state.
- Today the player's ground pound and dash cannot touch a trigger:
  - `GroundPoundImpact` uses `OverlapSphere` with triggers ignored (`CC_ELEMENTO.cs:1889-1912`).
  - The dash hit only fires on solid collisions (`CC_ELEMENTO.cs:2514-2541`).
- Plan: add `Mode` with Touch as the default, so the Fire contacts keep working.
- In `OnTriggerStay`, GroundPound mode counts the touch only while the player is slamming (`IsSlamming`, ground-pound state).
- Dash mode counts it only while the player's `CurrentState` is `Dashing`.
- `CC_ELEMENTO` is not changed.

**2. Diamonds in the hub.**
- Today `Diamond.cs:93` only saves when a level finishes, so hub diamonds never save.
- Copy Atom's `SaveRule` (`Atom.cs:28-31, 84-85`). With `Auto`, a diamond saves on touch when there is no LevelManager.
- `ShopSave.cs:10, 21-36` reads ids 0-3 per scene. It should read ids 0-19 for the scene `HUB`.
- Save keys stay the same: `Diamond_<scene>_<id>`.
- HUB is in Build Settings (verified), so `CountDiamonds` will see it.

**3. Dark / lit look.** Decision (user): `HubSocketGlow`.
- One per chip. It changes `_EdgeColor` and `_GridColor` (the NeonGrid colour properties, verified) with a MaterialPropertyBlock when its HubLock opens.
- `HubLock.ShowWhenOpen` / `HideWhenOpen` still handle the bridges, the CPU faces and the circuit traces.

**4. Orbit camera.**
- Today the camera is `CinemachineCamera` + `CinemachineFollow`.
- Plan: `CinemachineOrbitalFollow` (three rings, recentering after 2 s), `CinemachineRotationComposer`, `CinemachineInputAxisController` and `CinemachineDeoccluder`.
- The input asset already has a `Look` action (`InputSystem_Player.inputactions`).
- **Conflict:** `HubCameraFlip` requires `CinemachineFollow` and sets the camera rotation itself. It needs a small rewrite in Phase 1, for example changing the orbit's vertical axis or switching to a second camera while flipped.

**5. How the hub decides which powers the player has.**
- `OwnsPower` = (`PowerSave` `Unlocked_Powers` | `CheatOwnedPowers`) limited by the loadout mask.
- The HUB has no `LevelLoadout`, so every power the player owns is allowed.
- Boss rewards call `PowerSave.Unlock` (`BossReward`, `PowerReward`, `PowerUnlockCeremony`).
- Testing tools already exist (no new tool needed):
  - the `CC_ELEMENTO` Inspector toggles ("Own all four" / "Clear all", Electricity)
  - `PlayerLab` keys 1-7 (Editor only)
  - the menus `Elemento/Hub/Reset Hub Locks` and `Elemento/Clear Saved Powers`

**6. `GravityShaft` (new, `Assets/Scripts/Hub/`).** This can be done without changing `CC_ELEMENTO`.
- The hub's default loadout is all powers except Water, set with `CC_ELEMENTO.SetLoadout(PowerMask, freeMode, unlockAll)` (`CC_ELEMENTO.cs:2348`). It recomputes the powers immediately.
- Entering the first shaft allows Water.
- Leaving the last shaft calls `player.RequestGravity(false)` (the same call an Ice pad makes, `GravityPad.cs:56`), then removes Water again.
- A shared counter handles overlapping shafts.

## 5. Risks
- **Wall jump is always available**, so it can get around height gates. Give every gate face a lip or overhang, and test each one.
- **Glide (Air) makes gaps much easier** after Air. Secrets meant for later must use height or the gravity shafts, not distance.
- Dash (confirmed by user): it ignores gravity and is horizontal only, so it adds distance but never height. Height gates are safe from dash; distance gates must be longer than 13.1.
- Not verified: `RequestGravity(false)` might refuse during the flip cooldown when the ball leaves a shaft, leaving it flipped.
- Not verified: whether the power cross dims the flip icon from the loadout mask.
- The current KillY of -15 would kill the player in the Air chip until Phase 1 moves it.
- `CinemachineDeoccluder` in a big hub with many thin blocks: test that the camera never sits inside geometry.
- `HubContact` is not `IResettable`. This is fine because `HubLock` saves its open state (`HubOpen_<Id>`).
- Scene now: the chips are at ±22, `Lock_Water` and `Lock_Core` do not exist yet, and Water/Air are on the old sides.

- **Left/right is mirrored while flipped in 3D** (found in 1A by reading `CC_ELEMENTO.GetCameraPlanarRotation`,
  not play-tested). **Decision (user, 2026-12-10):** fix it in `CC_ELEMENTO` **after 1B**, only when
  `IsSideScroller` is false, so the 2.5D levels are untouched. No code changed yet.
- Wall jump on the 1 u face of `Water_TopLanding` may beat the double-jump gate: test.
- Done in 1A: `HubCameraFlip` now mirrors the three orbit ring heights. It belongs on
  `CameraRig/Cinemachine Camera` (it sat on `CameraRig`, where it did nothing).

## 6. Open questions for the user
1. Answered: the dash ignores gravity and only goes horizontal. The dash gap gate stays at 10 and the double-jump gap gate at 14.
2. Answered: WallStickTime 0.5 and GroundPoundRadius 1.5 are intended.
3. Answered: corner bridges, HubContact checks state, HubSocketGlow.

## 7. Phase checklist
- [x] 0 Audit + HUB_PLAN.md
- [x] 1A (code) `HubLayoutData`, `HubLayoutBuilder`, `HubLayout.asset`, `HubCameraFlip` rewrite, layout fixes
- [x] 1B (Antigravity, `CURRENT_TASK_1B.md`) build the greybox in HUB.unity, orbit camera, kill heights
- [ ] 1C (code, after 1B) fix mirrored left/right while flipped: `CC_ELEMENTO`, 3D only (`IsSideScroller` false)
  - [x] flip fix in `UpdateInputs` 3D branch (stick x is negated when the ball's up points against the camera's up); compiles, Console 0/0
  - [x] Water lip + 81 relief entries appended to `HubLayout.asset` (133 total; Unity loads it: 0 duplicate names, all solid sizes whole numbers)
  - [ ] user clicks `Elemento/Hub/Build Layout`, then lobby screenshot + play tests
  - Lip decision: `Water_TopLip` = 30 x 3 x 1 slab, tilted 15° (top leans toward the lobby), front top edge at y 20 just in front of
    the landing face. Its face is not a "wall" (the wall check needs a face within ~6° of vertical), its ends are 13 u away from
    Step_Water_9, and its bottom edge (y 17.1) is too low for a wall kick to clear y 20. It spans the return ramp with 1.1 u of
    clearance. Double jump still clears it (needs 20.26, reaches 21.6).
- [x] 2A (code) gaps 1, 3, 6: `HubContact.Mode`, `HubSocketGlow`, `GravityShaft` + shader; prefabs `ContactPad`, `GravityShaft`, `Lock_Water`, `Lock_Core`; `CURRENT_TASK_2B.md`
  - Shaft detection checks the ball's centre against the box every frame (no trigger events), so respawns cannot break the count.
  - The shaft look is a hand-written shader (`Elemento/HubGravityShaft`), not a Shader Graph.
  - Both Fire pads go on the NEAR side of the gap (left and right edge): the 20 u gap cannot be crossed before the lock opens.
  - Only 3 shafts for now (main, Secret E, Core). Earth nook and Water canopy shafts come with their interiors (phases 3, 4).
  - **Open question:** Earth's pad needs ground pound, but ground pound is earned in the Earth world. See `CURRENT_TASK_2B.md`.
- [x] 2B (Antigravity, `CURRENT_TASK_2B.md`) 5 locks wired; dark/lit states; CPU faces; shafts; portals and returns moved
- [x] 3A Fire + Earth interiors, design + data (section 8)
  - [x] design with every gate checked by calculation; `CURRENT_TASK_3B.md` written
  - [x] 55 entries added to `HubLayout.asset` (133 -> 188) and `Lock_Air` prefab Id = `Air` (0 duplicate names, all solid sizes whole numbers)
- [x] 3B (Antigravity, `CURRENT_TASK_3B.md`) build the layout, lava, pads, stash door, Secret B shafts, 2B fixes
  - Debris Scale X widened from 8.4 -> 24 on `Blocks`, `Blocks2`, `Blocks3` (pre-approved by user) after Play Mode test confirmed 8.4 could be bypassed around its ends with dash; retest confirmed 24 blocks the bypass.
  - Verified all 3 Fire lavas kill and respawn at `CP_Entrance_Fire` (`-74, 0.01, 74`), clear of `Rail_Fire_Far_L`/`R` (3.30 u away).
  - Verified `NeonGrid` lava reads clearly as bright orange-gold next to the dark red Fire floor, and Secret B camera stays inside the room (`y=13.84`, dist 10.36 u).
- [x] 4A Air + Water interiors, design + data (section 9)
  - [x] design with every gate checked by calculation; `CURRENT_TASK_4B.md` written
  - [x] `HubLayout.asset`: 93 entries added (188 -> 281), 2 resized (`Chip_Air`, `Air_Lid_South`); 0 duplicate names, all solid sizes whole numbers
- [x] 4B (Antigravity, `CURRENT_TASK_4B.md`) build the layout, hatches, lifts, fans, pads, ice, shafts
  - Placed `Air_Interior` (2 hatches, 3 lifts, `OneWay_Air_Lid` with `AllowDropThrough=false`, 2 fans, 2 gusts, 2 spots), `Water_Interior` (2 canopies, 3 static ice, 2 moving ice with `IceSurface`, 4 Vapor pads, 4 Ice pads, 3 spots), and 4 `GravityShaft` instances under `GravityShafts`.
  - Play Mode verified: `Lift_Lobby` carries player through `OneWay_Air_Lid` and leaves player standing on the lid (`y=0.01`); `Vapor_1_In` / `Ice_Pad_1_In` flip gravity and seam crossing `Canopy_1 -> Canopy_2` stays flipped; `FlipReady` is false on open Water chip floor & portal court and true inside all 4 new shafts; camera line-of-sight unblocked in Air tunnel (4.6 u), Water hall (4.6 u), and Secret D dome (3.1 u).
- [x] D Dark hub (section 10, brief `HUB_DARK_BRIEF.md`), before the fun pass
  - [x] D1 (Claude Code, 2026-12-18) code, shaders, layout numbers, builder; tried in Play mode in an unsaved copy of HUB
  - [x] user clicks `Elemento/Hub/Prepare Dark Hub (step 1)` (writes `HubLayout.asset`, materials, `HubDark.prefab`)
  - [x] user opens HUB.unity and clicks `Elemento/Hub/Build Layout`
  - [x] D2 (Antigravity, `CURRENT_TASK_D2.md`) wiring, portal move, hint, platter, fog, Play-mode tests (see section 10 D2 numbers)
- [ ] 5 Lobby details, conduit, shop chip, gap 2, 20 diamonds, 3 atoms, 5 star gates
- [ ] 6 Verify (Console clean, every gap against the reach table, every lock, every respawn)

## 8. Phase 3 design: Fire and Earth interiors (3A, 2026-12-12)
Heights are the TOP of a block. "Max" is the computed reach for that rise, walking / running.
Exact boxes: `HubLayout.asset` (55 new entries, 188 in total). Placements: `CURRENT_TASK_3B.md`.

**Wall-jump facts read in `CC_ELEMENTO` (they decide every gate below)**
- One wall alone gives at most **6.01** (jump 3.15 + kick 2.86). The kick throws the ball 12 u/s away, so a second kick on
  the same wall starts lower. Coming back at the top of the kick needs a dash.
- **Facing walls less than about 8 u apart, or an inner corner, are an endless climb.** Never put one next to a gate.
- A face tilted 15° is not a wall (the check accepts about 6°), so it cannot be kicked.
- Jump + kick + dash (6.01) and double jump (6.3) are almost equal: height alone cannot separate them. A double-jump gate
  needs lips that cannot be kicked.
- `BouncePad` removes the Z part of a tilted launch: pads stay flat in the hub. Normal launch = 4.83 (+ 0.4 pad height).

### Fire: main route (jump only; no dash on the first visit)
Two lava rivers cut the portal corner off. Terrace C is the dry way over.

| From -> to | Rise | Gap | Max gap | OK? |
|---|---|---|---|---|
| Floor 0 -> Terrace A 1.5 -> B 3 -> C 4.5 -> Ledge D 6 | 1.5 each | 0 | 5.3 / 7.7 | easy (rise <= 1.9) |
| Ledge D 6 -> Down 1 (4.5) -> 2 (3) -> 3 (1.5) -> floor -> portal | -1.5 each | 0 | – | easy, and 1.5 each on the way back |
| River W / River N (no crossing) | 0 | 12, 14 with kerbs | 6.1 / 8.9; with dash 13.1 | blocked on the first visit |
| Side path over the pit: rim E -> 2 steps -> rim W (all 1.5) | 0 | 3 each | 6.1 / 8.9 | easy |

### Fire: Secret A (needs double jump)
| From -> to | Rise | Gap | Max gap | OK? |
|---|---|---|---|---|
| Pit rim W 1.5 -> Step 1 (3.1) -> 2 (4.7) -> 3 (6.3) -> 4 (7.9) -> Launch (9.5) | 1.6 each | 1, 1, 2, 2, 1 | 5.3 / 7.6 | easy |
| **GATE** Launch 9.5 -> platform 14.05 | **4.55** | 2.9 | – | in 3.6 to 5.3; single jump stops 1.4 short |
| Cheat: lip | – | – | – | 8 panels tilted 15° all around (octagon, no exposed ends): no kick |
| Cheat: Tower_5 side, from Tower_4 top 8 | kick to 14.01 | – | – | the kick is under the platform (underside 13.05, lip bottom 10.9): the ball bumps its head |
| Cheat: side of the launch slab | kick to 12.4 | – | – | under 14.05 |
| Cheat: from Tower_3 (22) without Air | – | 20 | about 17.6 with run + dash | too far |

### Fire: hidden stash (needs dash)
Closed vault (walls, back, roof) in the SW corner at (-164, 80); the only opening (4 wide, 3 high, facing east) is the
`DashWall_DashOnly` door. Empty diamond spot at (-164, 1, 80).

### Earth: main route (bounce pads)
A rampart (top 11) closes the portal corner. The way over it starts on Mesa B. The holes are the gaps between floating
isles; the chip floor below is the safe floor.

| From -> to | Rise | Pad centre to edge | Max walking / running | OK? |
|---|---|---|---|---|
| Floor 0 -> Mesa A 1.5 -> B 3 | 1.5 each | 0 | 5.3 / 7.7 | easy |
| Pad 1 (B, 3) -> Isle 1 (6), hole 3 | 3 | 4.7 | 6.4 / 9.4 | 50 % running, 73 % walking |
| Pad 2 -> Isle 2 (9), hole 3 | 3 | 4.7 | 6.4 / 9.4 | same |
| Pad 3 -> Isle 3 (11), hole 3 | 2 | 4.7 | 6.9 / 10.0 | easy |
| Isle 3 -> rampart (11), hole 5 | 0 | gap 5 | 6.1 / 8.9 | easy (<= 5.3) |
| Court 0 -> 6 stairs (1.6 / 3.2 / 4.8 / 6.4 / 8 / 9.5) -> rampart 11 | 1.6 max | 0 | 5.3 / 7.6 | easy way back |
| Shortcut: Mesa C 4.5 -> rampart 11 | 6.5 | – | 6.01 with kick + dash | closed. With Isle 3's side a skilled player may manage it: harmless, not a gate |

### Earth: Secret B (needs gravity flip)
A floating closed room in the SE corner, with one hole (6 x 6) on its underside and a hood hanging under the hole. Flip under
the hood, fall up through the hole, walk the ceiling (y 18) over a divider to the end. Spots for Atom 28 and the portal at x 163.

| Attempt without flip | Reaches | Needed | OK? |
|---|---|---|---|
| Double jump from the floor | 6.3 | 12 (room floor) | blocked |
| Glide from the Crag / rampart, then double jump under the hood | enters below 5.2, then +3.15 = 8.3 | 12 | blocked |
| Wall kicks inside the hood | – | – | panels tilted 15°, no pillar anywhere near: no kick |
| Pad launch | – | – | nearest pad is over 40 u away |

Both shafts overlap over the hole, and the second one covers the whole room, so the ceiling walk never leaves a shaft.

### Decisions and open checks
- Holes: the Earth chip is one slab, so real holes meant editing it. Raised isles keep 1C's rule (append only) and no deaths.
- Nothing existing moved. Secret A's platform is centred on the portal (-165, 99).
- The 3 platform slabs differ by 2 cm in height so their faces do not flicker.
- The hood and the room of Secret B are purple, the hub's gravity colour.
- Not play-tested: the camera in the Secret B room (12 x 26, 6 high) and behind the court walls; `NeonGrid` on the lava quad.
- Not verified: whether the Earth debris can be passed around its ends (wall stick + the bridge edge). 3B tests it.

## 9. Phase 4 design: Air and Water interiors (4A, 2026-12-12)
Heights are the TOP of a block (ceilings: the UNDERSIDE). "Max" = computed reach, walking / running.
Boxes: `HubLayout.asset` (93 new entries, 281 in total). Placements: `CURRENT_TASK_4B.md`.

### Do the prefabs work in 3D? (read in code; not play-tested)
| Prefab | 3D? | What to know |
|---|---|---|
| `MovingPlatform` | yes | Moves in any direction; runs without a `LevelManager` (the hub has none). A ball under a descending lift could be crushed: every lift stops 1.2 above the floor below |
| `OneWayPlatform` | yes, with 1 change | Solid when the feet are above its top, open from below. In 3D, "down" is the stick pulled toward the camera, so stick back + jump would DROP through it: **Allow Drop Through must be off** |
| `IceSurface` | yes | Also works on a ceiling, and on a `MovingPlatform` (add the component) |
| `GravityPad` | yes | Only X (`Width`) can grow, Z is always 2. Width 8 fills the corridor, so a pad cannot be missed |
| `UpdraftFan`, `GustLane` | **partly** | They ignore their own blue axis (local Z): the wind is an **endless wall of wind** in that direction, through walls and other rooms. Used only in Air layer 3, at heights where this does no harm |
| `GravityShaft` | yes | Leaving the last shaft while flipped brings the ball down, even if a pad flipped it |

### Air: main route (one ground pound, jump only)
| From -> to | Rise | Gap | Max | OK? |
|---|---|---|---|---|
| Entrance (-76, -76) -> follow the white trace -> Hatch 1 (-125, -123), 4 posts | 0 | 0 | - | easy |
| **GATE** Hatch 1 (6 x 6, pound only) -> tunnel -32 | -7 | - | - | not breakable by dash; nothing breakable below, so the slam stops here |
| Tunnel trace west, then south -> step -31 -> Lift_Court -29.8 | 1, then 1.2 | 0.5 | 3.15 | easy |
| Lift_Court -> portal court -25 -> AirPortal | +4.8 | 0 | - | lift stops flush |
| Court -> Lift_Lobby -> lid 0 | +25 | 0 | - | drop onto it in its hole; it runs from -36.8 to 0 |

The court walls go up to the lid, so the only ways in are the two lifts (and `Air_Return`).

### Air: layer 3 (second ground pound, off the main route)
Hatch 2 is at the north dead end of the tunnel (-125, -90). It drops on `Air_Deep_1` (-39), with its own checkpoint. Islands over the void:
a fall there is a death, back to that checkpoint.

| From -> to | Rise | Gap | Max gap | OK? |
|---|---|---|---|---|
| Deep_1 -> Deep_2; Deep_3 -> 4 -> 5 -> Dock | 0 | 4 each | 6.1 / 8.9 | easy |
| Deep_2 -> Mover_Deep -> Deep_3 | 0 | 0.5 each side | 6.1 / 8.9 | easy (15 without the platform: too far even with dash, 13.1) |
| Dock -> step -38 -> Lift_Lobby -36.8 | 1, then 1.2 | 0.5 | 3.15 | easy; also passes the portal court |
| Deep_1 -> fan island | 0 | 4 | 6.1 / 8.9 | easy; shows the wind, useless without glide |

### Air: Secret C (needs glide = Air power)
| From -> to | Gap | Reach without Air | OK? |
|---|---|---|---|
| **GATE** Deep_1 or fan island -> Secret C island (-110, -132), top -39 | 28 / 29 | 13.1 (run + jump + dash) | blocked |
| Cheat: running drop through the lift hole from the court | 46 | about 21 | blocked |
| Cheat: Dock -> island | 42 | 13.1 | blocked |
| Cheat: climb the pit corner to -26, hop along the south wall | 30 from that wall | about 16 | blocked |
| With Air: fan (hover at -33) + gust lane south at 18 | - | - | release glide above the island |
| Way back: second fan + lane west -> Dock -> Lift_Lobby | 42 | - | fan holds the height all the way |

The endless direction of each wind only crosses layer 3 (ball centre below -32; the lowest ball in the tunnel is at -31.5).

### Air: can anybody get in without ground pound?
- Second lid hole (7 x 7 at -165.5, -151.5): covered by the one-way platform, solid from above, drop-through off. Lift_Lobby is 6 x 6:
  the 0.5 ring stops the ball being pinched against the edge.
- Under the pit walls (bottom -40, layer 3 is open below): a ball passing under is below -41 and nothing there lifts it. Closed
  without Air, and Air is earned inside.

### Water: main route (the gravity lesson, no power needed)
Follow the trace to a glass hall on the east edge (inside 8 wide, floor 20, ceiling 30). It leads into the closed glass portal court.

| Step | Detail | OK? |
|---|---|---|
| Vapor -> ceiling 1 (mild ice 40/20) over barrier 1 -> Ice pad -> floor | barrier top 28, slot of 2 | double jump stops at 26.3 |
| Vapor -> ceiling 2 (very slippery 40/8) over barrier 2, jump a 1 high ridge upside down -> Ice pad | ridge 1 | max 3.15 |
| Way back | a second pair of pads on the other side of each barrier | never stuck |

**Barriers are a lesson, not a lock:** jump + wall kick + double jump (9.2) can pass one. That skips nothing but the lesson.
Two shafts overlap over the hall, so both ceilings are inside. The court roof is outside on purpose: the ball comes down there.

### Water: ice path (optional, jump only)
Along the north edge, over the chip floor (a fall costs nothing).

| From -> to | Rise | Gap | Max gap | OK? |
|---|---|---|---|---|
| Floor 20 -> Ice_1 21.5 -> Ice_2 23 (mild) | 1.5 each | 0, 3 | 5.4 / 7.8 | easy |
| -> Ice_3 24.5 (mild, moving) -> Ice_4 26 (very slippery) | 1.5 each | 2 at the near end | 5.4 / 7.8 | easy |
| -> Ice_5 27.5 (very slippery, moving) -> look-out 29 | 1.5 each | 2 at the near end | 5.4 / 7.8 | easy |

### Water: Secret D (needs the flip power)
A closed dome on its own canopy (floor 32, ceiling 38), hole at (84, -146), same hood as Secret B. Flip under the hood, rise to the dome
ceiling, flip down past the hole, walk under the curtain, flip up over the kerb, flip down: you stand on top of the canopy.

| Attempt without flip | Reaches | Needed | OK? |
|---|---|---|---|
| Double jump from the chip floor | 26.3 | 32 | blocked |
| Glide from the tower or the tall pipe (40), double jump under the hood | 25.2 + 3.15 = 28.3 | 32 | blocked |
| Wall kick in the hood | - | - | panels tilted 15° |
| Pad flip, then walk over | comes down when it leaves the hall shafts | - | no pad near Secret D |

### Decisions and open checks
- Digging down needs real holes: `Chip_Air` and `Air_Lid_South` are resized and the rest of each slab is new entries. No other existing entry changes.
- Hatches are green (ground pound = the Earth power).
- Lift_Lobby comes out far from the bridge: about 8 s of running over the lid, the same distance as the other portals.
- Not play-tested: the lift passing through the one-way platform, camera in the tunnel (8 x 6) and the hall (8 x 10), look of a wind wall with one arrow sheet.

## 10. Phase D design: the dark hub (D1, 2026-12-18)
"d" = distance from the lobby centre along a bridge, "side" = to the right of the way out. Heights are TOPS.
All block numbers live in `HubDarkBuilder.PhaseDEntries()`; the builder writes them in `HubLayout.asset` (281 -> 332 entries,
0 duplicate names). This section replaces, in section 2: the Fire portal place, the Water stair, the Air hatch, the Earth debris.

### Light
| What | Value | Where |
|---|---|---|
| Lobby light, 0 worlds -> 5 worlds | 0.06 -> 0.9 | `HubLightDirector`. The brief said 0.15 to 0.2: tried 0.17, the lobby looked fully lit |
| Closed world | 0 + faint outline 0.01 | `HubSocketGlow.ClosedLight`, `FaintOutline` |
| Opened world | 1, rises in 3 s with a flash of 0.8 | `HubSocketGlow` |
| Halo | inner 3, outer 9, strength 0.8 | `HubLightDirector` |
| 8 short lights | music 3, pads 2, arcs 2, burst 1 | fixed places, nobody can steal another's |
| Distance fade of the blocks | 110 to 340 (was 60 to 140) | so a chip 170 u away is still a silhouette |

- `NeonGrid` got ONE property, `_ZoneLight` (-1 = off, the default). Tutorial: 3 still views before/after, in dark and normal mode,
  0 pixels different. The 2 views with animated objects differ as much as two "before" pictures do.
- `TutorialLightDirector` is untouched: the hub has its own director that sends the same globals.
- `MusicFlash` is not reused (it thinks in 2D: depth = Z). The aurora, the motes and the glimmers read the music engine directly.
- In the dark hub `HubSocketGlow` hides what it cannot dim (signs, wind arrows, gate pictures) until its world opens.

### Fire conductors
| Check | Value | Rule |
|---|---|---|
| Pad A, on the north dais | (5.5, 1.5, 27) | behind the CPU cube: 0 of 25 points seen from the spawn camera |
| Pad B, on the south-west pylon (raised to 4.5) | (-15, 4.5, -26) | beside the spawn, out of the picture; 2 steps of 1.5 |
| To the bridge start | A 26.4, B 46.3 | >= 25 |
| Between the pads | 56.9 | >= 35 |
| Route between them | about 54 u = 3.6 s running, about 4.2 s with the climb to B | 51 to 60 % of the 7 s charge |
| `ChargeSeconds` | **7** | the default of the brief (8) would give 45 to 52 % |

- Standing on a pad keeps it full. The 7 s start when the ball leaves it (measured 6.99 and 7.00).
- Fire portal at (-82, 1.6, 82), return point 4 u further in at (-84.83, 0.05, 84.83). Bridge gap unchanged: 20 (max 13.1).

### Earth landslide (13 rocks, group `Earth_Landslide`, d 47 to 59)
| Check (physics test on the built blocks) | Result | Rule |
|---|---|---|
| Lowest crest, side -12.5 to 12.5 | 9.08 | >= 7.5 |
| Width | over 25 | >= 24 |
| Lowest place to stand | 5.10 | floor jump 3.15, from a rail 4.14 |
| Most upright face | 7.9 degrees of tilt | a wall kick needs under about 5.7 |
| A path for the ball between the rocks, below 7.5 | none | none |
| Dash from the bridge, side -3 to 1.5 | meets the keystone first | at side 3 it meets a side rock: nothing breaks |

- Only the keystone answers to a dash (`HubLandslide`). The chain reaction of `DestructibleObject` only goes forward, so it could
  never reach the sides. The whole pile is down in 0.57 s.

### Air pins (group `Air_Pins`)
Solid 8 x 8 hatch in the hole. Pins 3 x 2 x 3: (-73.5, 1, -88), (-90, 1, -73), and (-92, 2.5, -92) on a ledge of 1.5. Pound only
(a dash does nothing: tested). Nothing else breakable within 1.5. The ring around the hatch has no open point.

### Water climb (group `Water_Climb`)
| From -> to | Rise | Gap | OK? |
|---|---|---|---|
| Lobby -> Step 1 (1.8) -> Step 2 (3.6) | 1.8 each | 3 each | easy |
| **GATE** Step 2 -> Lily 1 (8.3) | 4.7 | 2.96 | in 3.6 to 5.3 |
| **GATE** Lily 1 -> Lily 2 (13), to the south-west | 4.7 | 2.6 | same |
| **GATE** Lily 2 -> Lily 3 (17.7) | 4.7 | 2.6 | same |
| **GLIDE** Lily 3 -> landing (20) | 2.3 | 21.5 | double jump + glide running: about 31 (70 %). Best without glide, with dash: about 20.3 |
| Cheat: kick off the lower edge of a lip | ends 1.4 under the top | - | a second kick needs the ball 0.8 under the top |
| Cheat: kick off Step 2 from Step 1 | 6.46 | 8.3 | blocked |

Walking (no run) the glide reaches about 21: run, or add a dash. The lilies are the octagon of Secret A with lips 4 high.

### Solid blocks (brief 7)
Every layout block is solid now (alpha 1, depth write). The 8 `M_Hub_*` block materials become solid too.
`M_Level_Air`, `M_Level_Water` and `M_IceSurface` already were.

### D2 Play-mode measurements (Antigravity, 2026-12-18)
- `ChargeSeconds` set to **8** on both `HubDark/Conductor_A` and `Conductor_B` (scene override, user decision).
- **Light**: Spawn dark verified (`Alive=0`, dim lobby/CPU cube, subtle aurora, 4 chips outlines only, signs hidden). Each opened world raises `Alive` by `0.2`; `TestOpenedWorlds = 5` reaches `Alive = 1` within 15 s. `Flashes = false` suppresses burst flash power to `0`.
- **Fire (no power)**: Neither pad visible at spawn (`Conductor_A` occluded by `CPU_Cube`, `Conductor_B` off-screen). One pad alone drains dark in `8.34 s` (including walk-off; `ChargeSeconds = 8`), fires discharge event, bridge stays closed. Run `A -> B`: `5.04 s` after leaving pad (`5.41 s` total, `36.5 %` charge left); `B -> A`: `3.92 s`. Both charged: arcs fire across gap, `Bridge_Fire_Gap` rises `-10.29 -> -0.51`, pads stay lit after 10 s, persists on Play reload with no arc. `FirePortal` opens `C:\FIRE\...` list; `Fire_Return` at `(-84.83, 0.05, 84.83)` is `4.29 u` from portal center, outside trigger (`extents 2.12`).
- **Earth (dash)**: Dashing `Slide_Front_L`/`R` does nothing. Bypass attempts (jump, wall-kick, dash over/around both ends without keystone) reached max `d = 50.95` (back = 59) and max `y = 4.97`. Keystone dash collapses all 13 rocks in `0.56 s`, opens `Lock_Earth`, hides pile/platter/hint/dark face after 1 s.
- **Air (ground pound)**: `0/50` unoccluded rays from lobby to under-lid `Air_Interior`; `Air_Hatch` blocks hole. Dash on `Air_Pin_1` does nothing. Ground-pounding all 3 pins lights traces 1–3, drops `Air_Hatch` (`y: -0.50 -> -14.50`), hides hatch & pins, frees hole.
- **Water (double jump + glide)**: Without Air, max `y = 6.81` vs Lily 1 top `8.30` (stuck after Step 2). With Air: all 3 lily double-jumps succeed (`y = 10.0, 14.7, 19.4`); running double-jump + glide from Lily 3 lands at `d = 101.61` vs edge `92.25` (**`9.36 u` spare distance**). **FLAG (item 16)**: running double-jump + late dash (`0.50 s` after DJ) **without glide** from Lily 3 **reached `Water_TopLip`** (`d = 92.45` vs edge `92.25`, `y = 20.15`, by `0.20 u`; blocks not moved per brief). Earlier dash delays (`0.12 s` -> `d = 86.24`, `0.30 s` -> `d = 89.83`) fell short. Slamming `Contact_Water` opens `Lock_Water`; `Contact_Core` opens `Lock_Core` and stays on.
- **Title screen (Boot with save)**: With 2 worlds open (`Alive = 0.40`), lobby grid, pedestal, pylon, CPU cube, and Earth rail are readable behind `EKA-87`. With 0 worlds open (`Alive = 0.00`), the upper half (sky/aurora) and CPU cube behind `EKA-87` become very dark / nearly flat black; only the bottom grid, pylon, and pedestal steps clearly read. Also noticed `"CHIPS: 0"` HUD text faintly showing behind `EKA-87`.

### Not verified
- Human play-feel test (automated virtual gamepad inputs used in D2; GPU frame-rate profiling not measured).
- Entering a Fire level and returning through the full pause/exit scene load back to `Fire_Return` (trigger clearance and spawn position were verified in `HUB.unity`).
