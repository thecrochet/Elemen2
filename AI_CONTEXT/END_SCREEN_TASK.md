# END_SCREEN_TASK — Level End Card + Core Chip HUD

Branch: ELEMENTO. Follow CODING_RULES.md. Read the files listed in §1 before writing anything.
Builder tools must say what they create and ask before creating it. Every tunable value is an Inspector field (no magic numbers in code).
All visuals are built inside Unity (UI Images, generated meshes or shaders). No imported PNG icons.

---

## 0. Goal (one paragraph)

Today a finished level shows a small panel and auto-loads the next scene after `NextLevelDelay` (1.5 s).
Replace this with a **full-screen terminal-style End Card** that stays until the player picks an option.
Also replace the gold-ball star core and the 3 star icons in the HUD with a **Core Chip triangle**
(3 PC chips joined by circuit traces inside a ring). Players still call them **Cores** in all text.

---

## 1. Files to read first

| File | Why |
|---|---|
| `Assets/Scripts/Core/LevelManager.cs` | `IsFinished`, `Stars`, `SavedStars`, `IsNewStarRecord`, `IsNewBest`, `BestTime`, `ThreeStarTime/TwoStarTime/OneStarTime`, `TryGetNextStarTime`, `GetStarsForTime`, `HoldFinishPanel`, `DelayNextLevel`, `LoadNextLevel`, `NextSceneName` |
| `Assets/Scripts/UI/LevelHUD.cs` | old `FinishPanel`, `PaceStarIcons`, `FinishStarIcons`, `NextStarTargetText`, attempts text |
| `Assets/Scripts/UI/NeonStarCore.cs` | current pace ring (arcs drain with the clock, `BonusPulse` from Time Orbs) |
| `Assets/Scripts/UI/TimeBonusHud.cs` | calls `NeonStarCore.BonusPulse` — must keep working with the new chip core |
| `Assets/Scripts/Flow/PowerUnlockCeremony.cs` | boss/power portal ceremony, calls `DelayNextLevel` |
| `Assets/Scripts/UI/PauseMenu.cs` | restart/quit code to reuse |
| `Assets/Scripts/UI/MainMenu.cs` + `CabinetMenu.cs` | terminal look: `TextColor (0.35,0.95,1)`, `ScreenColor (0.01,0.04,0.09)`, `Font`, button color blocks |
| `Assets/Scripts/Flow/Title/TitleScreen.cs` (CINE3) | the title + menu now live in HUB: `TitleScreen.RequestTitle` opens them. `MainMenu.unity` is no longer in the build |
| `Assets/Scripts/Level/Flow/Diamond.cs`, `Atom.cs` | `IsCollected(sceneName, id)`, they never respawn once saved |
| `Assets/Scripts/Hub/LevelSelectTerminal.cs`, `HubStarCounter.cs`, `HubArrival.cs` | Core text in the hub, return-to-portal behaviour |
| `Assets/Scripts/Core/Sfx.cs` | add new SfxType entries |
| `Assets/Settings/InputSystem_Player.inputactions` | existing `Restart` action |

---

## 2. Core Chip icon (shared by HUD and End Card)

New script **`CoreChipTriangle.cs`** (UI). One component, used small in the HUD and big on the End Card.

Look (see reference images from the user):
- 3 square PC chips with pins, in a triangle: top, bottom-left, bottom-right.
- Circuit traces join each pair of chips (3 trace bundles = a closed loop).
- An outer ring with tick segments around everything (HUD version only; optional on the card).

States:
- A chip is **lit** (bright fill + glow) or **dead** (dark fill, thin dim outline).
- A trace bundle is lit only when **both chips it joins are lit**. So 3 lit = full closed circuit, 2 lit = one bundle, 1 or 0 = no traces.
- Ring/outline color by Core count, all Inspector colors:
  - 3 = Blue `#2EE6FF`
  - 2 = Yellow `#FFD84A`
  - 1 = Orange `#FF7A3A`
  - 0 = Red `#FF2E3F`
- Chips themselves stay cyan when lit (like the reference), only the ring/frame changes color. Make this a tickbox `ChipsUseRingColor` (default off).

API (keep it simple):
- `SetCores(int count, bool animate)`
- `SetChipFill(int index, float 0..1)` for the draining arc/fill while playing
- `Disconnect(int bundle)` / `Connect(int bundle)` with a short spark/flicker
- `CircuitComplete()` — pulse that runs around the closed loop (used on the card when 3)
- `BonusPulse(Color c)` — same behaviour as `NeonStarCore.BonusPulse` (Time Orbs)

Build it with a builder (`Elemento > UI > Build Core Chip`) that lists what it will create and asks first.

---

## 3. HUD: replace the gold core + star icons

- Replace `NeonStarCore` in the HUD with `CoreChipTriangle` (top-left, same place).
- Keep the pace logic: the ring segment of the next Core drains with the clock. When a Core is lost: that chip dies, the traces touching it **disconnect with a spark**, the ring changes color (blue → yellow → orange → red), `SfxType.StarLost` plays as today.
- Time Orbs: a bonus can bring a Core back → chip relights, traces reconnect (reverse animation).
- Remove `PaceStarIcons` from the HUD scene setup (leave the field in code but unused, or delete it if nothing else uses it — check first).
- `TimeBonusHud` must target the new component (keep `NeonStarCore` file until everything is moved, then tell the user it can be deleted; do not delete it yourself).
- Tutorial / `EnableStars = false`: chip core hidden, exactly as today.

---

## 4. LevelManager changes (minimal)

Add Inspector fields:
```
[Header("End Card")]
public bool ShowEndCard = true;     // false = old behaviour: auto-load after NextLevelDelay (Tutorial)
```
- When `ShowEndCard` is true: on finish, do **not** auto-load. The End Card calls public methods:
  - `LoadNext()` (wraps the existing `LoadNextLevel`)
  - `RestartLevel()`
  - `LoadScene(string name)`
- `NextLevelDelay` stays for `ShowEndCard = false`.
- Boss levels: **no new code.** Set `NextSceneName = "HUB"` in their Inspector (HubArrival already puts the ball at the world portal with the level select open). Add this to the step guide.
- Expose for the card (read-only): previous best time **before** this run (`PreviousBestTime`, -1 if none), so "NEW BEST" can show the old time crossed out if wanted.

---

## 5. Order of events at the finish

1. Ball enters the goal. If a `PowerUnlockCeremony` / exit sequence runs, it keeps `HoldFinishPanel = true` until it's done (boss power portal → ceremony first → End Card).
2. Tutorial (`ShowEndCard = false`): unchanged, cinematic straight to the hub.
3. Otherwise: End Card opens. Music: use the same muffle the pause/menu uses if the music engine has one.

---

## 6. End Card — layout (full-screen terminal, matches MainMenu)

New script **`LevelEndCard.cs`** + builder `Elemento > UI > Build Level End Card` (lists what it creates, asks first).

Full screen `ScreenColor` background, faint grid, framed panel with corner brackets (as in the mockups). Top to bottom:

1. **LEVEL COMPLETE** (title, divider line with a small diamond in the middle)
2. **Run time** big white `0:10.15`
3. **BEST 0:02.15** (cyan). If new best: replaced by a **NEW BEST** stamp (see §7)
4. **Core Chip triangle** — big, centered
5. **CORES 2/3**
6. **Core timeline bar** (§8)
7. Row: **ATOM FOUND / MISSING** (atom icon) | **DIAMONDS ◆◆◇ 2/3** — hidden parts if the level has none
8. Small line: **Attempt 4** (from `RespawnManager.Attempts`)
9. Buttons (vertical list, terminal style, `>` cursor on the selected one):
   1. **NEXT LEVEL** (default selected; after a boss it goes to the HUB because of `NextSceneName`)
   2. **RESTART**
   3. **BACK TO HUB**
   4. **SAVE & RETURN TO MENU** → ask for the title (`TitleScreen.RequestTitle`, the same way `Boot` does) then load `HUB`: the player lands on the CINE3 title frame / menu pages, not in the hub
   5. **SAVE & QUIT** → `Application.Quit()` (stop Play mode in Editor, like PauseMenu)

Scene name is an Inspector field: `HubSceneName = "HUB"`. Do NOT load `MainMenu.unity` (out of the build since CINE3).
"Save" buttons just call `PlayerPrefs.Save()` — progress is already saved at the finish.

Input:
- Keyboard, gamepad, mouse (EventSystem navigation, like the main menu).
- `InputLockTime = 0.4` s: no button accepts input at first (stops Jump-mashing at the goal from choosing).
- Any confirm press during the reveal animation **skips to the end** of the animation.
- The existing **`Restart` action restarts instantly at any moment** while the card is open (speedrunner retry), no navigation needed.

---

## 7. Reveal animation (all timings are Inspector fields, total ≈ 2.5 s, skippable)

1. Panel boots in (scanline / terminal flicker, 0.25 s).
2. Run time counts up fast from 0:00.00 to the final time (0.6 s).
3. **Chip drain**: the big triangle starts with the ring full. The ring drains rapidly (≈1.2 s) down to the run time. As the drain passes each Core limit, the timeline pointer (§8) slides along in sync.
4. **Chips light up** in order (bottom-left, bottom-right, top):
   - Cores that were already in your **saved best** appear lit right away but dimmer, then brighten.
   - A **new Core** (this run beats `SavedStars`) lands with a **stamp**: scale 1.6 → 1.0 punch, white flash, small screen shake, chip-click + stamp SFX, and a tilted **+1 CORE** stamp label next to it.
   - Traces connect when both their chips are lit (spark travels along them).
   - **3 Cores**: `CircuitComplete()` — a pulse runs around the full loop, ring goes blue, "connected" SFX. This is the "you have more" moment.
5. **NEW BEST** (faster time, `IsNewBest` and a previous best existed): a separate tilted stamp over the BEST line, same punch. First ever finish: no NEW BEST stamp, just show BEST = this time.
6. Diamonds / Atom row fills in (new ones this run pop, §9).
7. Buttons fade in, NEXT LEVEL selected.

---

## 8. Core timeline bar (shows the times for the other Cores)

Horizontal bar like mockup 1: labels **3 CORES / 2 CORES / 1 CORE** with their limit times
(`ThreeStarTime`, `TwoStarTime`, `OneStarTime`), tick marks, and a pointer with the run time under it.

**Hide rule** — based on the best Core count **after** this run (`max(SavedStars, Stars)`):
| Best Cores | 1 CORE time | 2 CORES time | 3 CORES time |
|---|---|---|---|
| 0 | shown | `?:??.??` | `?:??.??` |
| 1 | shown | shown | `?:??.??` |
| 2 or 3 | shown | shown | shown |

When a time unlocks during this card (you just earned the level below it), it **decrypts** (scrambled digits settle into the real time) right after the chip stamp.

Under the bar, one line in the color of the next Core:
- `−2.15 s TO 3 CORES` (only if that time is visible; if hidden: `BEAT 0:12.00 TO REVEAL THE NEXT CORE`)
- 3 Cores: **ALL CORES**.

---

## 9. Diamonds & Atom = all-time for this level

- Find all `Diamond` and `Atom` components in the scene **including inactive ones** (collected ones may be hidden).
- For each: collected (saved, `IsCollected`) = **bright**, not collected = **grey/dim**. Ones collected **in this run** pop with a small scale punch during the reveal.
- `DIAMONDS 2/3` count = collected / total in the scene. No diamonds in the level → hide the diamond part. No Atom → hide the atom part.
- Atom shows `FOUND` or `MISSING`.

---

## 10. Other places

- `LevelSelectTerminal`: keep the text style `[CORE:n]` (name stays Core). Optional: draw it as `■■□` glyphs — ask the user before changing it.
- `HubStarCounter`: no change (text only).
- `LevelHUD.FinishPanel` / `FinishStarIcons` / `NextStarTargetText`: no longer used when `ShowEndCard` is on. Leave them working for `ShowEndCard = false`.

## 11. SFX (placeholders are fine, add SfxType entries)
`CoreChipLight`, `CoreStamp`, `CircuitComplete`, `NewBestStamp`, `TimeDecrypt`, `EndCardOpen`, `MenuMove`/`MenuConfirm` (reuse menu ones if they exist).

---

## 12. Acceptance checks (test each, report results)

1. Finish a level → card stays forever, nothing auto-loads.
2. Mash Jump through the goal → no button gets chosen by accident.
3. Restart action works instantly at any moment on the card.
4. 0 → 1 Core: chip stamps, "+1 CORE", 2-Core time decrypts, 3-Core time stays `?:??.??`.
5. Previous best 2 Cores, now 3: two chips appear already lit, third stamps, full circuit pulse, ring goes blue, all times visible.
6. Faster time → NEW BEST stamp; slower time → BEST shows the old time, no stamp.
7. Diamonds collected in an earlier run show bright, never-collected ones grey, ones from this run pop.
8. Boss level with `NextSceneName = HUB`: ceremony plays first, then the card; NEXT LEVEL goes to the hub at that world's portal.
9. Tutorial (`ShowEndCard = false`, `EnableStars = false`): unchanged.
10. HUD chip core during play: loses Cores with disconnect sparks and blue→yellow→orange→red; Time Orb bonus can relight a chip.
11. Keyboard, gamepad and mouse all navigate the 5 buttons.
12. Save & Quit stops Play mode in the Editor; Save & Return to Menu opens the title frame in HUB (no ball, menu pages), and Continue from there dives into the hub.
13. Tutorial (`W0_Tutorial`, `ShowEndCard = false`): ceremony → title reveal → HUB exactly as after CINE3, no card.
14. Flashes OFF: the stamps, the circuit pulse and the screen shake do not flash (one soft fade instead), like FIX5.

## 13. Deliver to the user
- Whole replacement scripts (no partial patches).
- A step-by-step guide in the chat with exact Inspector values (which levels get `NextSceneName = HUB`, Tutorial `ShowEndCard = false`, colors, timings).
- README lists files and destinations only.
