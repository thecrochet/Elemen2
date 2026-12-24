# CURRENT_TASK: Hub unlock cameras D2 = Earth, Air, Water, Core (Claude Code)

Mode: claude-code-build
ONE WORLD PER SESSION, in this order: **D2.1 Earth** (+ the shared code), **D2.2 Air**, **D2.3 Water**, **D2.4 Core**. Stop and report after each; the user
tests and commits. **Build only the world the user names in the chat message. No world named: ask, do not start.**

Docs to read: this file (sections 1 to 4, the section of your world, 9 and 10), `AI_CONTEXT/CODING_RULES.md`. Nothing else unless a step names it.

Recommended for the user: Opus 5.6. Earth and Air = high reasoning. Water and Core = medium.
Phase E (void fade) is done: its text was in `CURRENT_TASK.md` before this one. Do not build it again.
This file replaces PART D2 of `HUB_UNLOCK_CAMERA_TASK.md` (D1 = shared system + Fire, done).
Checked against `main` at commit ff271be (Dec 24 2026), by reading files only, never in Play mode. If the project disagrees with this file, trust the
project and say so.

Permission: a Claude Code build task. The user allows changes ONLY to the files of section 3 (confirmed in the chat message that starts the task).
All other AGENTS.md limits stay: no Git writes, no packages, no Project/Quality/Build Settings, never delete or rename assets, never leave Play mode on.
Scenes, prefabs and assets are changed through the Unity Editor (`unity-pipeline` skill), never as text. `HUB.unity` is the only scene to edit.
Builder menus list what they create or change and ask first. A menu that opens a dialog blocks the CLI: ask the user to click it.

NEVER run the GPU profiler and NEVER draw the play camera into a render texture: it crashed Unity on Dec 24. Screenshots = the Game view at 1920x1080.
Frame times = the line `HubUnlockDirector` already logs at the end of each shot.

## 1. Decisions (user)
- 2026-12-23: controls locked, no skip, once per save, the ball is never teleported, each world has its own big moment.
- 2026-12-24: a shot may last up to **9 s**. Nice and smooth, slowly uncovering the world. Never rushed, never jerky.
- 2026-12-24: the music layer may come in a little after the world lights up. It is subtle: do not stretch or bend a shot for it.
- 2026-12-24: Core has **no camera roll**. The horizon stays level during the whole shot.
- 2026-12-24: the user types `Unlock Line` himself in each World asset. Never write, change or invent a card text.
- 2026-12-24: one world per session.

## 2. How it is today (read in the code)
- `HubUnlockDirector` finds a shot by its lock, starts it from `HubLock.Open()`, and waits for the ball to stand still (`MaxSettleWait` 0.6 s).
- `HubUnlockShot`: beats, camera keys (point, FOV, beat, place in the beat), and optional zap, cable and bridge build. With no build, the reveal is
  `RevealDelay` after the start of beat `Max(BuildBeat, CableBeat) + 1`. A shot can be made with camera keys only: set `ZapBeat`, `CableBeat`, `BuildBeat` to -1.
- The camera path is a smooth curve that ends on the live gameplay view. `up` is interpolated too: keep every key level (no roll) and its pitch
  between -75 and +75 degrees, and never put two neighbour keys that look in opposite directions.
- `HubLock.Reveal()` does nothing before `Open()`.
- `HubSocketGlow` lights every object of a world together, in `RiseTime` (3 s).
- `HubBridgeBuild`: works with any number of segments, `Spark` and `Sparks` may be empty. The build order is the order of the `Segments` array.
- `BeginTest` / `EndTest` (Test Shot) put back the lists of the lock, but NOT broken blocks and NOT the fallen Air hatch.
- `HubUnlockBuilder` refuses to run twice (its Fire objects exist). D2 needs its own menu.
- `HubCameraFlip` never rolls the camera: on the ceiling it goes under the ball and looks up.

## 3. Files you may touch
- `HubUnlockShot.cs`, `HubUnlockDirector.cs`, `HubLock.cs`, `HubSocketGlow.cs`, `HubBridgeBuild.cs`, `HubLandslide.cs`, `HubDropHatch.cs`,
  `Editor/HubUnlockBuilder.cs` (all in `Assets/Scripts/Hub/`), `HUB.unity`
- New, only if nothing existing can do it: `Assets/Scripts/Hub/HubRockWave.cs` (Earth: the extra rocks), `Assets/Scripts/Hub/HubPulseRing.cs` (Water: the ring)
- Not allowed: `CC_ELEMENTO.cs`, `DestructibleObject.cs`, `HubPortal.cs`, `HubPortalVisual.cs`, `HubCameraFlip.cs`, `HubVoidFade.cs`, any shader, any
  shared material, the World assets, `HubLayout.asset`.
- Every new field: Inspector, tooltip, and a default that leaves the FIRE SHOT EXACTLY AS IT IS.

## 4. Shared code (build it in D2.1, reuse it after)
1. **Reveal beat**: `RevealBeat` on the shot (-1 = today's rule). Otherwise the reveal is `RevealDelay` after the start of that beat.
2. **Uncover slowly**: on `HubSocketGlow`, `SpreadFrom` (Transform) and `SpreadSeconds` (0 = today, all together). Above 0, each object starts to rise later
   the farther it is from `SpreadFrom` (the farthest starts at `SpreadSeconds`). Keep one computation per object and no allocation per frame. One big floor
   slab is one object and lights in one go: check the look, and report it if it breaks the wave. No shader change.
   `Lit`, `ZoneLight` and the hidden objects must still end at exactly today's values. "Already open at load" = all lit at once.
3. **Early start** (Earth): a shot can start before its lock opens. `HubLock.Open()` then finds its own shot already playing: that counts as taken (no second shot,
   no immediate reveal). If the lock has not opened after `OpenTimeout` (3 s), end the shot cleanly: controls back, no reveal, no music layer, no text.
4. **Test Shot** also puts back what the shot broke or moved: `ResetObject()` on the lock's blocks, the hatch to its place. A block saved as broken by a checkpoint
   in the same Play session stays broken: that is accepted, log one clear warning ("stop and start Play").
5. **Builder**: new menu `Elemento/Hub/Build Unlock Shot (D2)/Earth`, `/Air`, `/Water`, `/Core`. Each lists what it creates and changes, asks, refuses if already built,
   touches nothing of the other worlds, and adds its shot to the `Shots` list of the director. Objects go under `HubUnlock_<World>`.
6. **Music**: ask for the layer at `RevealTime - MusicLead`, or as soon as the lock is open if that is later.

All camera numbers below are STARTING values in world units. Run `Check Camera Path` on each shot, then tune by screenshots.
Every ending is like Fire: the world lights up, the portal ignites as a bright point far away, the card shows at least 1.6 s, the card is gone before the
camera is back. The portals are far behind their chip: frame the whole world, not the portal.

---------------------------------------------------------------------------------------------------
## 5. D2.1 EARTH: the collapse goes on (9.0 s)
Where: the bridge runs along the line x = z. `Bridge_Earth` is centred on (46.5, -0.5, 46.5), 8 wide, 75 long. Keystone (35.5, 2.7, 35.5). Portal (160, 1.6, 160).
Below, "d" is the distance from the lobby centre along that line (x = z = d x 0.707). Pile: d 48 to 60. Free bridge behind it: d 64 to 100.

| Beat | Seconds | What we see |
|---|---|---|
| 0 Hit | 0.4 | The keystone cracks open. The shot starts AT THIS HIT, with no settle wait. The camera drops low in front of the pile. |
| 1 Fall | 1.6 | The pile comes down block by block, heavy. Camera near d 38, y 2.2, 3 u to the side, looking at the pile. |
| 2 Wave | 2.4 | 12 to 16 EXTRA rocks blow up one after the other, away from the player. The camera flies through the opening behind the wave: d 62 y 5, then d 88 y 9. |
| 3 World | 2.6 | `RevealBeat` 3. The camera slows down and rises (about d 105, y 28), looking at (125, 0, 125): the green world lights up from the entrance to the back. Card. |
| 4 Back | 2.0 | Smooth move back to the ball, controls on. |

- `HubLandslide`: an event when the keystone breaks. Slower fall: `Collapse Speed` 22 -> about 7.8 in the Inspector (the farthest block is about 12.4 u away = 1.6 s). No code for that.
- The ball may still be moving from its dash: it must stop safely on the bridge. Controls are off from the hit. If it falls or dies, the shot ends as in D1.
- Extra rocks: d 64 to 98, mixed sizes and tilts, same look as the pile. Decoration only: NO collider, not `DestructibleObject`, never in the lock's `Blocks`.
  Switched off when the world is already open. Each one bursts with the pile's own break effect and sound (prepared at start, quieter with distance).
- The wave stays at least 8 u ahead of the camera. No rock ever goes through the lens.
- `Slide_Platter` and the pile are hidden by the lock 1 s after it opens: nothing may pop on screen.
- `SpreadFrom` = the chip's entrance (74, 0, 74), `SpreadSeconds` about 1.5.
- Special checks: 2 minutes of jumps, wall kicks and dashes, no way past the closed pile. Dashing any other rock does nothing. Die after the hit: the pile is back or the
  world is open, never in between.

---------------------------------------------------------------------------------------------------
## 6. D2.2 AIR: the dive (9.0 s)
Where: the hole and `Air_Hatch` are at (-76, -0.5, -76), 8 x 8. Pins: (-73.5, 1, -88), (-90, 1, -73), (-92, 2.5, -92). World floor y -25. Portal (-160, -23.4, -160).

| Beat | Seconds | What we see |
|---|---|---|
| 0 Pin | 0.6 | The pin just broken bursts. |
| 1 Trace | 1.4 | Its trace lights up to the hatch. The camera glides with it and ends above the hole, looking down at about 65 degrees. |
| 2 Dive | 2.4 | The hatch drops, the camera follows it through the hole, slows down under the lid and lifts its look toward the world, still dark. |
| 3 World | 2.8 | `RevealBeat` 3. The camera stays just under the hole (about (-76, -8, -76), drifting slowly) looking at (-125, -25, -120). The white motherboard lights up from under the hole to the back. Card. |
| 4 Back | 1.8 | Back up through the hole to the ball. |

- The camera goes down AND up through the 8 x 8 hole: at least 2 u from its edges, never through the lid.
- `HubDropHatch` starts its fall at the open today. New option: the shot starts the fall (with no shot: as today). The hatch hides itself at the end of the fall; the lock's 1 s `Hide Delay`
  must not hide it before or during the fall.
- It must not vanish in mid air in front of the camera: make it fall to the floor (about 24 u, about 1.2 s) and end in a burst of dust. Keep it at least 5 u ahead.
- Which pin was last: three possible starts, all must look good. The ball stays where it slammed, away from the hole.
- `SpreadFrom` = under the hole (-76, -25, -76), `SpreadSeconds` about 2.
- Special checks: all three pins as the last one. Before the open, nothing under the lid can be seen from the lobby.

---------------------------------------------------------------------------------------------------
## 7. D2.3 WATER: the wave (9.0 s)
Where: pad `Contact_Water` (69.5, 20.5, -69.5). `Bridge_Water`: 8 wide, 83 long, from about (84, 19.5, -70) at the top down to about (27, -0.5, -13) in the lobby. World floor y 20. Portal (160, 21.6, -160).

| Beat | Seconds | What we see |
|---|---|---|
| 0 Slam | 0.8 | A ring of blue light leaves the pad and spreads. |
| 1 Bridge | 2.8 | Side view: the return bridge builds itself DOWNWARD to the lobby, fluid, like a wave. The camera glides along with it. |
| 2 World | 3.4 | `RevealBeat` 2. The camera turns back and skims over the world as it lights up: about (90, 32, -90) to (112, 36, -108), looking at (150, 22, -150). Card. |
| 3 Back | 2.0 | Back to the ball, controls on. |

- `HubBridgeBuild`: 16 to 20 segments, ordered from the TOP to the lobby. No `Spark`, no sparks, no wiring, `Alternate Sides` off, small overshoot, soft flash, `Fly From` straight from below,
  long `Fly Time` so several segments move together. A soft sound, not the Fire click. If empty `Wires` or a missing `Spark` break something, fix it with the smallest change.
- The ring: reuse an existing effect or material first. One ring, prepared at start.
- The turn between beats 1 and 2 is wide: at least one key in the middle, no whip.
- `TextOutBeat` = 3 (this shot has 4 beats).
- Heights to clear: `Water_Tower_Top` and `Water_Court_Roof` (y about 30), both at the back of the chip.
- `SpreadFrom` = the pad, `SpreadSeconds` about 2.
- Special checks: walk the finished bridge both ways, no step, no hole. The ball on the pad is not pushed by the build.

---------------------------------------------------------------------------------------------------
## 8. D2.4 CORE: the machine is whole (9.0 s)
Where: `Contact_Core` (10, 59.5, 10), ceiling at y 60 (50 x 50), portal (-16, 58.4, -16), CPU cube (0, 4, 0) 8 x 8 x 8, main shaft (10, y, 10) 8 x 8 wide.

| Beat | Seconds | What we see |
|---|---|---|
| 0 Contact | 0.8 | The contact bursts in purple, seen from under the ball. |
| 1 Core | 3.0 | `RevealBeat` 1. The camera sinks slowly away from the ceiling, looking up: the purple light spreads over the upside-down world. About (20, 34, -22) looking at (0, 60, 0). The portal ignites. |
| 2 Lobby | 3.2 | The look comes down smoothly past the horizon to the lobby: about (24, 22, -24) looking at (0, 4, 0). The CPU cube, its purple face lit. The machine is whole. Card (`Text Delay` so it shows in this beat). |
| 3 Back | 2.0 | Back up to the ball, controls on. |

- NO ROLL. Add a key looking level between beats 1 and 2, so the look goes up, level, down. The same on the way back.
- The purple face of the cube lights at the reveal, before we see it. Add a soft glow or light pulse on the cube when it comes into frame.
- The other CPU faces show what is really open. Do not fake them.
- The ball is held on the ceiling by the gravity shaft. It must still be there, still flipped, when the shot ends. Do not touch the shaft or the gravity.
- `TextOutBeat` = 3 (4 beats). `SpreadFrom` = the contact, `SpreadSeconds` about 2.
- Special checks: print `IsGravityFlipped` before and after. The first jump after the shot goes the right way. The camera never passes through hanging structures.

---------------------------------------------------------------------------------------------------
## 9. Done when (each world)
1. Real play once: the user clicks `Elemento/Hub/Reset Hub Locks` (it closes ALL their worlds: warn them) and has the power (Inspector or the existing cheat). The shot plays to the end.
2. `Play Test Shot` three times in a row: same result each time, the world is put back.
3. Screenshots of every beat, 1920x1080, and one with Flashes OFF (no hard flash anywhere).
4. Smooth: no visible stop, jerk or fast swing. Log the camera's biggest turn speed (degrees per second). Above 90: slow it down with keys or beat times.
5. Mashing every button and the stick changes nothing. Holding Jump and Dash at the end does nothing. Esc / Start opens no menu during the shot, and works right after.
6. Stop Play in the middle, play again: the world is open and lit, the portal is on, no shot, no sound.
7. The FIRE shot is unchanged (one Test Shot). The worlds not built yet open as before, with no shot.
8. The world's music layer is on after the shot, still on after coming back from a level.
9. Longest frame below 25 ms, or the cause is found and reported. Console: 0 new errors / warnings.
10. Any save key written by a test is put back, and the report says so.

## 10. Report
AGENTS.md format, plus the screenshots, the final time of each beat, the values changed from this file and why, and what the user must do by hand.
Say clearly what was tested in Play mode and what was not.