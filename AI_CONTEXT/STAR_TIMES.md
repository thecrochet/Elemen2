# Proposed Star (Chip) Times — All Build Levels

Read-only audit of every level in Build Settings except `Boot`, `HUB`, and `W0_Tutorial` (19 levels total).
Nothing in the Unity project was changed. Every level currently carries the same untuned default (`18.0 / 28.0 / 56.0`).

---

## Summary Table

| Scene | Route length | Played or estimated | Fast time | Proposed 3 / 2 / 1 | Current 3 / 2 / 1 | Flag + reason |
|---|---:|---|---:|---|---|---|
| `W1_L01` | ~25 u | estimated | 2.5 s | **3.0 / 4.0 / 8.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT** (target 10–15 s): tiny 22.5 u room with 0 hazards; current 3-star is 6x too loose. |
| `W1_L02` | ~47 u | estimated | 3.8 s | **4.5 / 6.5 / 13.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT** (target 10–15 s): upper `OneWay_16` skips the bottom wall-jump shaft (saves ~1.0 s); 0 hazards. |
| `W1_L03` | ~73 u | estimated | 5.3 s | **6.5 / 8.5 / 17.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT** (target 10–15 s): upper `OneWay` chain skips lower spikes (saves ~0.8 s). |
| `W1_L04` | ~55 u | estimated | 4.0 s | **5.0 / 6.5 / 13.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT / MAJOR SKIP** (target 10–15 s): open low road under `Wall_55` skips the upper moving platform (saves ~5.0 s). |
| `W1_L05` | ~113 u | estimated | 15.0 s | **17.5 / 24.0 / 48.0** | 18.0 / 28.0 / 56.0 | **SLIGHTLY SHORT / CYCLE-GATED** (target ~20 s): gated by two slow vertical moving platforms (missing `MP_37` costs +6.3 s). |
| `W1_L06` | ~125 u | estimated | 11.5 s | **13.5 / 18.5 / 37.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT** (target ~20 s): compact 3-tier S-curve tower; solid `Ground_16` prevents skipping floor 2. |
| `W1_L07` | ~144 u | estimated | 14.5 s | **17.0 / 23.5 / 47.0** | 18.0 / 28.0 / 56.0 | **SLIGHTLY SHORT** (target ~20 s): spiked left wall-jump shaft + 7-step middle zigzag (elevator route slower). |
| `W1_L08` | ~62 u | estimated | 6.5 s | **7.5 / 10.5 / 21.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT / MAJOR SKIP** (target ~20 s): `Ground_28 -> Crumbling_101 -> Ground_18` drops straight to goal, skipping upper rooms. |
| `W1_L09` | ~102 u | estimated | 10.5 s | **12.5 / 17.0 / 34.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT** (target ~20 s): 2 climbs + LavaLeaper gauntlet; replay Fire Dash through `DashWall` at start saves ~1.0 s. |
| `W1_L10` | ~237 u | estimated | 19.5 s | **22.5 / 31.5 / 63.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT vs TARGET / CURRENT 3* UNFAIR** (target ~30 s): first Fire Gate U-turn roof level; current 18 s is below fast time. |
| `W1_L11` | ~144 u | estimated | 16.5 s | **19.0 / 26.5 / 53.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT vs TARGET / CURRENT 3* TIGHT** (target 30–45 s): upper shaft + fast elevator skips slow bottom ferry (saves ~8 s). |
| `W1_L12` | ~180 u | estimated | 17.0 s | **20.0 / 27.5 / 55.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT vs TARGET / CURRENT 3* TIGHT** (target 30–45 s): hard synchronized LavaLeaper + dash-chain tunnels; current 18 s too tight. |
| `W1_L13` | ~212 u | estimated | 19.0 s | **22.0 / 30.5 / 61.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT / SKIP / CURRENT 3* UNFAIR** (target 30–45 s): direct drop from `(80,44)` to goal skips lower crumbling maze (saves ~8–10 s), yet current 18 s is still below fast time. |
| `W1_L14` | ~236 u | estimated | 18.5 s | **21.5 / 30.0 / 60.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT vs TARGET / CURRENT 3* UNFAIR** (target 30–45 s): 16-BouncePad spiked vertical loop; current 18 s is below fast time. |
| `W1_L15` | ~259 u | estimated | 24.5 s | **28.5 / 39.5 / 79.0** | 18.0 / 28.0 / 56.0 | **SLIGHTLY SHORT / CURRENT 3* IMPOSSIBLE** (target 30–45 s): 43 FireJets + 9 DashHolds + vertical tower; current 18 s is 6.5 s below fast time. |
| `W1_L16_BOOS` | ~650 u | estimated | 36.5 s | **42.0 / 58.5 / 117.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT vs BOSS TARGET / CURRENT 3* & 2* IMPOSSIBLE** (target 90–100 s): OVERHEAT.SYS chase + 42 u elevator + 19 DashZones; even current 1-star (56 s) is tighter than a clean first-time run. |
| `W2_L05` | ~170 u | estimated | 17.5 s | **20.5 / 28.0 / 56.0** | 18.0 / 28.0 / 56.0 | **OK vs TARGET / BUG FOUND** (target ~20 s+): stomp wave + laser shaft + Ground Pound drop; current 3* is tight, and `StompBlock_59` has `SlamSpeed = 2215`. |
| `W3_L01` | ~129 u | estimated | 9.5 s | **11.0 / 15.5 / 31.0** | 18.0 / 28.0 / 56.0 | **TOO SHORT / MAJOR SKIP** (target 10–15 s+): direct drop at `x=24` skips the right-side `GustLane` + `UpdraftFan` loop (saves ~6.5 s). |
| `W4_L01` | ~112 u | estimated | 13.0 s | **15.0 / 21.0 / 42.0** | 18.0 / 28.0 / 56.0 | **ON TARGET** (target 10–15 s+): swimming up left skips lower `MemoryLeak`s & `ShipCannon`; high swim in pool 2 clears both `RotatingBeam`s. |

---

## Top 3 Most Unfair Current Levels

Because every level still uses the default `18.0 / 28.0 / 56.0`:

1. **`W1_L16_BOOS` (most unfair overall)** — Fast time ~`36.5 s`, proposed `42.0 / 58.5 / 117.0`. Current **3 stars (18 s)** and **2 stars (28 s)** are both mathematically impossible, and even **1 star (56 s)** is tighter than a careful first-time no-death run (`58.5 s`).
2. **`W1_L15`** — Fast time ~`24.5 s`, proposed `28.5 / 39.5 / 79.0`. Current **3 stars (18 s)** is **6.5 s faster than an optimal run** through 43 FireJets and 9 DashHolds, and current **2 stars (28 s)** is tighter than a fair 3-star limit (`28.5 s`).
3. **`W1_L10`** *(closely followed by `W1_L13` and `W1_L14`)* — Fast time ~`19.5 s`, proposed `22.5 / 31.5 / 63.0`. Current **3 stars (18 s)** is **1.5 s faster than an optimal run** without TimeOrbs (and `W1_L13` at `19.0 s` / `W1_L14` at `18.5 s` have the exact same problem). On the opposite extreme, `W1_L01` (`2.5 s` fast) gives **3 stars for 18 s** (7x the fast time).

---

## Method, Verified Speeds & Assumptions

- **Why "estimated":** No reusable virtual-gamepad play driver script exists in the project from the tutorial T4 audit (`AgentScripts/` only contains Polish 1/2 scripts, and no general level player exists in `Assets/Scripts/`). Every scene was inspected read-only in the Unity Editor to read exact `LevelManager` values, start/goal coordinates, solid colliders, platforms, gaps, bounce pads, dash zones, destructibles, moving platforms, and timed hazards.
- **Verified physics read from `CC_ELEMENTO.cs` and scene instances (identical in all 19 scenes):**
  - Run speed: `16 u/s` (`UseRun = true` in every level), walk `11 u/s`, startup ramp `~0.20 s`.
  - Full jump: `3.15 u` high, `8.9 u` flat gap running (`JumpStrength = 21`, `Gravity = -70`, fall multiplier `1.4`, `MaxFallSpeed = 28 u/s`).
  - Fire Dash: `28 u/s × 0.15 s` (`4.2 u`), `0.25 s` cooldown; chain-breaking `DashWall_Cracked` boosts up to `40 u/s` (`+3 u/s` per block) and keeps 60% speed.
  - Wall-jump shaft climb: `~6.0 u/s` vertical gain (`WallJumpVerticalSpeed = 20`, matching T2c/T4 measured tutorial climb).
  - One-way vertical ladder climb: `~0.40–0.45 s` per `3 u` step.
  - BouncePad (`Spring`): `LaunchStrength = 26` (`4.8 u` high, `~0.68 s` arc; `28.98` in `W1_L16_BOOS`).
  - DashZone (`Hold` / `Boost`): exact per-object `HoldLaunchSpeed` / `BoostSpeed` (`26` to `215 u/s` × `0.25 s`) read from each scene, plus `~0.10–0.15 s` barrel reaction.
  - WaterZone (`W4_L01`): `Swim` mode with `MoveSpeedScale = 0.7` (`11.2 u/s` horizontal run-swim, `~7.5 u/s` vertical stroke climb).
  - Air Glide (`W3_L01`): `3 u/s` glide fall, `28 u/s` free-fall when folded; `GustLane` `18 u/s`, `UpdraftFan` `9 u/s`.
  - Timed hazards & platforms: exact `Speed`, `Travel`, `OnTime`, `OffTime`, `AirTime`, `RestTime`, `Delay`, `LeaveDelay` read from each scene (`FireJet`, `LavaLeaper`, `StompBlock`, `MovingPlatform`, `RotatingSaw`, `LaserBeam`, `PolarityPanel`, `CacheBlock`).
- **Star-time formula applied consistently:**
  - **3 stars** = `fast × 1.15`, rounded **up** to the nearest `0.5 s`.
  - **2 stars** = `fast × 1.6`, rounded **up** to the nearest `0.5 s` (matches a careful, no-death first-time run mostly at walk/cautious pace).
  - **1 star** = `2 stars × 2`.
- **Time Orbs excluded from fast times:** Per `TimeOrb.cs`, 3 stars must be achievable without collecting any Time Orb (orbs are a safety net, not a requirement). Note that `W1_L01..W1_L16_BOOS`, `W2_L05`, and `W3_L01` contain `+0.5 s` to `+4.5 s` of bonus orbs, which will give players extra breathing room.
- **Progression assumption on `W1_L09`:** `W1_L09` has no Fire gate and comes before Fire is introduced in `W1_L10` (in the current build scenes), so its fast time (`10.5 s`) assumes no Fire Dash; replaying with Fire Dash breaks the start `DashWall` and saves `~1.0 s`.
- **Not verified in Play mode:** Because times are route-estimated rather than driven live by a bot, exact cycle alignments on `W1_L05`, `W1_L12`, `W1_L15`, `W1_L16_BOOS`, and `W2_L05` could shift by `±1.0–2.0 s` in a real human run (especially if a player catches or misses a moving platform cycle by a fraction of a second). Recommend a quick human sanity pass on `W1_L05` and `W1_L16_BOOS` before locking final numbers.

---

## Extra Findings Spotted During Inspection

1. **Pacing vs `DESIGN.md`:** Almost every World 1 level runs **shorter** than its `DESIGN.md` speedrun target (especially `W1_L01..L04` at `2.5–5.3 s` vs `10–15 s`, `W1_L08` at `6.5 s` vs `~20 s`, `W1_L11..L14` at `16.5–19 s` vs `30–45 s`, and `W1_L16_BOOS` at `36.5 s` vs `90–100 s`).
2. **4 Major Unintended-Looking Skips:**
   - `W1_L04`: Low path under `Wall_55` (`y=3..5`) skips the entire upper moving platform (`~5 s` saved).
   - `W1_L08`: Jumping `Ground_12 -> Ground_28 -> Crumbling_101 -> Ground_18` skips the entire upper half of the level.
   - `W1_L13`: Dropping straight from `(80, 44)` to `End_Portal (89.5, 19.25)` skips the entire lower crumbling/dash maze at `x=85..113` (`~8–10 s` saved).
   - `W3_L01`: Dropping straight from `(24, 51)` to `End_Portal (18.25, -11.75)` skips the right-side `GustLane` + `UpdraftFan` loop (`~6.5 s` saved).
3. **`W2_L05` StompBlock bug:** `StompBlock_59` at `(34.5, -9.0)` has `SlamSpeed = 2215` (almost certainly meant to be `22` or `15`).
4. **Power Card metadata:** Every single inspected `LevelManager` currently has `LevelNumberInWorld = 0` (so Power Cards will show minimum charge until numbered).
