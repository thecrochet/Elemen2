# CURRENT_TASK: Hub portals + level list + SECTORS page (Claude Code)

Mode: claude-code-build
Three phases here (A, B, C), ONE phase per session. Stop and report after each phase; the user commits, then says "next phase".
PHASE D (unlock cameras) has its own file, `HUB_UNLOCK_CAMERA_TASK.md`: do not read or build it here. It needs Phase A first.
Checked against branch `hub-work-ClaudeCode` at commit 29eeb87 (Dec 24 2026). If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md` (Performance, Shader Rules). Nothing else unless a step names it.

Permission: this is a Claude Code build task. The user allows code, shader, material, prefab and scene changes, ONLY for the files
listed in each phase (the user confirms this in the chat message that starts the task). All other AGENTS.md limits stay:
no Git writes, no packages, no Project/Quality/Build Settings, never delete or rename assets, never leave Play mode on.
Scenes, prefabs, materials and data assets are changed through the Unity Editor (`unity-pipeline` skill), never as text files.
A menu that opens a dialog blocks the CLI: ask the user to click it. Builder menus list what they create or change and ask first. `HUB.unity` is the only scene to edit.

## Decisions (user, 2026-12-23)
| Portal | Look |
|---|---|
| Fire | the Fire boss portal (`Portal_FireCore.shader`, end of W1_L16) |
| Earth | `Portal_HexGate` in Earth green |
| Air | NEW: ghostly cooling fan (nods to the boss FAN.DRV) |
| Water | `Portal_Vortex` in Water blue |
| Aether (Core) | a floating SPHERE showing the universe, like the Aether ball |
| Secret | `Portal_Singularity`: black hole, cold white ring, mysterious (never orange: that is Fire) |

- Level names: the user types them in `World_Fire > Level Names`. Never invent names.
- The menu page that shows progress is called **SECTORS**, one world at a time, in that world's colour (`SectorsPanel`, already written).
- Reference for Phase B: the OVERHEAT mockup the user attaches in the chat.

Defaults the user can veto after seeing them: world portals about 8 u tall, secret about 5 u; visuals turn softly toward the
camera; a closed world shows a dim, sleeping portal that ignites when its lock opens; an atom not found yet is a grey icon.

---------------------------------------------------------------------------------------------------
# PHASE A: portals

## How it is today
- A hub portal = `HubPortal` + trigger box (3 x 3.2 x 3) + 3 cube posts (`Post_L`, `Post_R`, `Top`). No portal surface.
- In `HUB.unity`: `FirePortal` is an instance of `Portal_Fire.prefab`. `EarthPortal`, `AirPortal`, `WaterPortal`, `CorePortal` are
  plain scene objects, not prefab instances. `CorePortal` is upside down at y 58.4. One `SecretPortal` instance (StarGate, 15 chips).
- Every X portal is in its `HubLock.ShowWhenOpen`, so a closed world shows no portal at all.
- Legacy shaders draw on a Quad covering -1.25 to +1.25 in shape space: visible size is smaller than the Quad.

## Files you may touch
- New: `Assets/ART/Shaders/Portal/Portal_CoolingFan.shader`; `Assets/ART/Materials/Portal/Hub/M_HubPortal_*.mat`;
  `Assets/Scripts/Hub/HubPortalVisual.cs`; `Assets/Prefabs/Hub/Places/Visuals/PortalVisual_{Fire,Earth,Air,Water,Aether,Secret}.prefab`;
  `Assets/Data/Worlds/World_SecretA.asset`
- Edit: `HubPortal.cs`; `Portal_Fire.prefab`, `SecretPortal.prefab`, the 4 prefabs in `Places/Variants/`; `HUB.unity`;
  `World_Core.asset`
- Do NOT edit any existing shader or shared material (the boss uses `M_Portal_FireCore`). Duplicate materials instead.

## A1. `HubPortalVisual` (small, on the visual only, never on the trigger)
- Turns the visual around the portal's OWN up axis toward the camera, limited to `MaxTurn` (default 60 degrees each way from the
  portal's facing) with light smoothing. Must work upside down (CorePortal). Skipped for the Aether sphere.
- `Ignite()`: opacity from sleeping to full with a short overshoot, about 1.2 s. Plays only when the lock opens during play;
  a world already open at load is simply on. Make `Ignite()` public and start it from ONE place: Phase D will delay it until its camera
  is looking at the portal. No new sound: `HubLock` already plays `HubLockOpen`.
- Wakes as the ball approaches: `NearDistance` 12, brightness x1.25 at most.
- Sends `_Opacity` and, for the fan, `_Phase` (accumulated angle, so the speed can change with no jump). No allocation per frame.
- All values in the Inspector with tooltips.

## A2. Materials: starting values (tune by screenshot, HDR)
| Material | Values |
|---|---|
| Fire | copy of `M_Portal_FireCore`, same values |
| Earth | HexGate: Edge (0.3, 2.6, 0.6), Node (2, 5, 2.5), Fill (0.01, 0.10, 0.03), Fill Alpha 0.25, Frame Width 0.04, Hex Scale 7 |
| Water | Vortex: Flame (0.25, 1.0, 2.6), Core (1.5, 3.2, 5), Interior (0.01, 0.06, 0.18), Hex (0.4, 1.6, 3) |
| Secret | Singularity: Ring (2.2, 2.5, 3), Hot (4, 4.3, 5), Disk (0.25, 0.3, 0.6), Spin 0.35, Inflow 0.5 |
| Aether | copy of the Aether ball's material on a sphere mesh, more stars, slow own rotation |

Tunnel Slices: start at 3 on Earth, Water and Secret.

## A3. `Portal_CoolingFan.shader` (Air)
Quad shader like `Portal_FireCore`: include `Legacy/PortalLegacyCommon.hlsl` the same way, SRP Batcher ready, `_Opacity`, pure light.
- A thin round housing ring, 4 small screw marks, a small centre cap.
- 7 curved blades drawn as ghosts: bright leading edge, soft trailing fade, see-through between them.
- Thin wind streaks flowing INTO the fan, with a little parallax depth.
- Pale Air white (0.81, 0.88, 1), HDR only on edges. Slow at rest, faster when the ball is near (`_Phase`).
- It must invite the player in. It must NOT read as a saw or a hazard: rounded blade tips, no teeth, no red.

## A4. Size and placement
- Size the Quad so the VISIBLE shape is about 8 u tall (secret 5 u). First guesses for the Quad: Fire 11.5, Earth 13, Water 12, Air by eye,
  Secret 9. Aether sphere: 6 u across. The bottom of the ring sits about 0.3 u above the floor so the ball rolls in, not under.
- Posts: set inactive, do not delete.
- Trigger: about 5 wide, still 3 deep, does not rotate. IMPORTANT: every `*_Return` point must stay at least 2 u outside
  the trigger, or coming back from a level fires the portal again.
- `Fire_Return` is wrong today: (-84.8, 0.05, 84.8), about 41 u away from `FirePortal` (-55.5, 1.6, 55.5), which moved. Put it
  about 4 u from the portal on the lobby side like the other worlds (about -52.7, 0.05, 52.7), on solid floor. Check it.
- Aether returns to the LOBBY, beside the gravity elevator to the Core (user decision Dec 23), not at the ceiling. `Core_Return`
  (12, 0.05, 2) already sits about 4 u from the edge of `Shaft_Grav_Main` (centre (10, 0, 10), 8 x 8) and faces it: keep it. Check
  that the ball lands outside the shaft on solid floor.
- `HubArrival > Returns` is EMPTY in `HUB.unity`, so every return from a level lands at the normal spawn and no list reopens. Fill it
  with 5 entries (World -> Point): World_Fire -> `Fire_Return`, World_Earrth -> `Earth_Return`, World_Air -> `Air_Return`,
  World_Water -> `Water_Return`, World_Core -> `Core_Return`. Keep Reopen Level Select ON.

## A5. Sleeping portal of a closed world (no code)
Next to each world portal add `X_Portal_Asleep`: the same visual, no trigger, about 12 % opacity, slow. Add it to that lock's `HideWhenOpen`.
The real portal stays in `ShowWhenOpen` as today. It must respect the dark hub: only a faint silhouette from the lobby.

## A6. Secret portal
- The two cubes `Locked_Visual` / `Open_Visual` become the Singularity: locked = small, dim, slow, with the chip count readable;
  open = full size.
- It opens the WATER level list today. Create `World_SecretA` (Level Count 1, Scene Prefix `SECRETA_L`, Folder `C:\???`,
  Title `UNKNOWN`, cold white) and assign it. The scene does not exist: the list must show NO FILE and never load or throw.
- `HubPortal.OnTriggerEnter` still runs when StarGate disables the component (Unity calls it anyway): return early if `!enabled`.

## A7. World data fixes
- `World_Core` is a copy of Water. Set: Alert `SYSTEM ALERT // 005`, Title `BSOD`, Subtitle `FATAL SYSTEM ERROR`, Status
  `SYSTEM HALTED`, Folder `C:\AETHER`, Color (0.65, 0.35, 1). Keep Level Count 1 and Scene Prefix `BSOD_L`.
- Do not change the Level Count of any world.

## Done when (Phase A)
1. Screenshots 1920x1080: each of the 6 portals from the front at 15 u, from 60 degrees to the side, and asleep from the lobby.
2. Rolling into each open portal opens the right list; back out, roll in again, it opens again.
3. Return from W1_L01: the ball lands next to the Fire portal, the list opens once, closing it does not reopen it.
4. Lock test: `Elemento/Hub/Reset Hub Locks`, solve Fire: asleep -> ignite, seen in Play. Warn the user first: it clears their open worlds.
5. GPU cost: compare the frame time with each portal filling the screen against looking away. If one costs more than 1 ms, lower
   Slices first; for the Aether sphere write a cheaper star shader (its Voronoi is heavy). Report the numbers.
6. Console 0 new errors / warnings.

---------------------------------------------------------------------------------------------------
# PHASE B: the level list

## How it is today
`LevelSelectTerminal` draws the whole screen as ONE TextMeshPro text (`TerminalCanvas.prefab`: Panel 1400 x 850, font 30, 8 rows).
Keep: input, menu sounds, unlock rule, `LastRow`, time freeze, CabinetMenu switched off while open, the fade on Run, and the public API
(`Instance`, `IsOpen`, `Open`, `OpenAt`, `Close`, `DebugUnlockAll`). Replace only the drawing.

## Files you may touch
- New: `Assets/Scripts/UI/LevelProgress.cs`, `Assets/Scripts/UI/ProgressIconGraphic.cs`, `Assets/Scripts/Hub/LevelRow.cs`,
  `Assets/Scripts/Hub/Editor/LevelListBuilder.cs`
- Edit: `LevelSelectTerminal.cs`, `WorldData.cs`, `TerminalCanvas.prefab`, the `World_*.asset` files (atom list only)

## B1. One source of truth: `LevelProgress` (static, read only)
Chips, diamonds, best time, atom present / found for one level; the totals of a world; the totals of the game.
- Reuses `LevelManager.GetSavedStars`, `Diamond.CountCollected`, `BestTime_<scene>`, `NoteLibrary.IsRecovered`. No new save keys.
- Reads PlayerPrefs only when a screen opens or changes world, never per frame.
- `WorldData` gets `Atoms`: a list of { Level, NoteNumber }, because a level's atom cannot be known without opening its scene. Fill it with
  a menu `Elemento/Level/Refresh Atom List` (says which scenes it scans and which assets it changes, asks first). Expected today:
  Fire 4 -> note 1, 7 -> note 5. The user is removing the atom of 16 (note 4): no atoms in boss levels. If it is still in the
  scene, say so in the report.
- Atom found = `NoteLibrary.IsRecovered(NoteNumber)`.

## B2. Icons (code drawn, no textures)
Chips and Diamonds = the existing `SectorMarks` (same marks as the SECTORS page, so both screens speak the same language; do not edit it).
`ProgressIconGraphic` draws only the Atom (3 orbits + nucleus, same look as the end card). Found = bright, missing = grey outline.

## B3. Layout (canvas 1920 x 1080, world colour as accent)
- Dark see-through panel over the hub, thin corner brackets. Header on the left: alert line, big Title, Subtitle.
- Small column labels above the list, always visible: `LEVEL   CHIPS   DIAMONDS   ATOM   BEST`.
- Normal row, size about 30: `C:\FIRE\14_NAME` | chip icon `2/3` | diamond icon `1/3` | atom icon only if the level has one | best time.
- Selected row, size about 52, in the world colour, with `>` and a bracket frame: 3 separate chip icons, 3 separate diamond icons, atom, best time.
- The selected row stays near the middle and the list slides under it (about 0.12 s, unscaled time). At both ends of the list it moves
  instead. Rows fade with distance. `... more above / below` when needed.
- Locked = dark grey, small padlock or `[LOCKED]`, no icons. Missing scene = `[NO FILE]`. Last level of a world = a small `[ALERT]` mark (never the word BOSS, DESIGN.md).
- Empty level name: show only the number (`C:\FIRE\15`), never the word LEVEL. Names up to 18 characters must fit in the selected row.
- Bottom left: status line and the keys (`ENTER / A = EXECUTE   ESC / B = BACK`). Bottom right: this world's totals, chips / diamonds /
  atoms, each with a thin bar.
- Overlay canvas = no Bloom: draw the glow in the UI. The game is frozen while it is open: animate with unscaled time only.
- Rows are pooled and built by the builder. No allocation while idle. Sizes, colours and row count are Inspector fields.

## Done when (Phase B)
Screenshots of Fire with row 1, 8 and 16 selected, a locked row, a fresh save, and Water. Numbers match the end card for 2 levels. Keyboard and
gamepad: tap, hold to repeat, wrap around. Return from a level selects the right row. All worlds' titles readable. Console clean.

---------------------------------------------------------------------------------------------------
# PHASE C: finish the SECTORS page (small)

## How it is today
The page is already WRITTEN: `SectorsPanel`, `SectorMarks`, `MenuTotals`, `ElementoMenuUpgradeBuilder`. Rows show the number, Chips, Diamonds and best
time in the world's colour; the totals show Chips, Diamonds and Atoms. But in `ElementoMenu.prefab` the `Sectors Panel` slot of
`CabinetMenu` is EMPTY and its `Worlds > Data` slots are empty: it is not built into the menu yet. Do not redesign it.

## Files you may touch
Edit: `SectorsPanel.cs`, `CabinetMenu.cs`, `ElementoMenuUpgradeBuilder.cs`, `ElementoMenu.prefab`.

## Steps
1. Add the two missing pieces to the script and the builder: an atom mark at the end of a row, only if the level has an atom
   (`LevelProgress`, `ProgressIconGraphic` from Phase B), and the level's name from `WorldData` (empty name = number only).
2. Check if the slot is still empty. If so, ask the user to open `ElementoMenu.prefab` and click
   `GameObject > Elemento > UI > Menu Upgrade (Controls, Totals, Sectors)` (it opens a dialog). If the page is already built, only add the new parts.
3. Check that `Worlds > Data` holds World_Fire, World_Earrth, World_Air, World_Water, in that order.
4. Totals keep the rule already decided: only levels in the Build Settings count (`Count Only Built Levels` ON). Never type a total.

## Done when (Phase C)
Screenshots in the hub and in W1_L04 (pause) for Fire and Earth. Same numbers as the hub list. Keyboard, gamepad and mouse all work. Every
other menu page still works (Archive, Powers, Controls, Options, Confirm). Console clean.

---------------------------------------------------------------------------------------------------
## Report (each phase)
AGENTS.md format, plus the screenshots, the values you changed from this file and why, and what the user must do by hand.
