# CURRENT_TASK: Hub world unlock cameras = PHASE D of the hub portals task (Claude Code)

Mode: claude-code-build
Run it AFTER Phase A of `HUB_PORTALS_PROGRESS_TASK.md` is done and committed (it films the new portals). B and C can come before or after.
Two parts, ONE part per session: **D1** = shared system + Fire. **D2** = Earth, Air, Water, Core. Stop and report after each; the user commits.
Checked against `main` at commit cfdcb45 (Dec 21 2026), before Phase A. If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`. Nothing else unless a step names it.

Permission: a Claude Code build task. The user allows code, prefab, material, data and scene changes ONLY for the files listed below (confirmed in the
chat message that starts the task). All other AGENTS.md limits stay: no Git writes, no packages, no Project/Quality/Build Settings, never delete or
rename assets, never leave Play mode on. Scenes, prefabs and assets are changed through the Unity Editor (`unity-pipeline` skill), never as text.
A menu that opens a dialog blocks the CLI: ask the user to click it. Builder menus list what they create or change and ask first.
`HUB.unity` is the only scene to edit.

## Goal
When a world opens, the player cannot miss it. Reference: Mario 64, the first time a world is shown.

## Decisions (user, 2026-12-23)
- Controls locked during the whole shot. It CANNOT be skipped. It plays once per save.
- Fire: ONE continuous camera move, no cut: pad -> along the cable -> the bridge builds itself -> zoom out on the Fire world -> back to the ball.
- The bridge is built by segments that fly in one by one from the lobby side, with the electric wiring running along them.
- Every world has its own big moment. The other worlds are a bit shorter than Fire, controls locked too.
- Earth: more blocks get destroyed, then the world is shown.
- Text on screen. Fire: `OVERHEAT` / `SYSTEM ACTIVATED` / `THERMAL PROTECTION FAILURE`.
- The ball stays where it was (Fire: on the electrode). Never teleport it.
- Music: the world's own music layer opens up during its cinematic, and stays for good.

## How it is today
- `HubLock.Open()` saves `HubOpen_<Id>` and shows / hides everything in the same frame. `HubSocketGlow`, `HubLightDirector`, `HubBridgeSpark`,
  `HubDropHatch` and (after Phase A) the portal's `Ignite()` all start at that moment: a camera would arrive too late.
- `HubBridgeSpark`: the gap (`Bridge_Fire_Gap`, one slab, about 20 u long) rises in 1.2 s.
- `HubLightDirector` puts the "world opens" burst of light around the BALL, not on the world.
- `TitleScreen.cs` already does what we need. Copy its approach, do not edit it: `LockInput` / `UnlockInput`, pause and cabinet menus off, its own
  Cinemachine camera on the gameplay camera's channel, `StandbyUpdate = Always`, landing on `GameplayCamera.State`, `CutTo` with no blend.
- `CC_ELEMENTO.BeginScriptedExit` can only be ended by `Respawn` (it also resets the gravity flip): do NOT use it. Do not edit `CC_ELEMENTO`.

---------------------------------------------------------------------------------------------------
# PART D1: shared system + Fire

## Files you may touch
- New: `Assets/Scripts/Hub/HubUnlockDirector.cs`, `HubUnlockShot.cs`, `HubBridgeBuild.cs`, `HubUnlockText.cs` (same folder; merge them if simpler),
  `Assets/Scripts/Hub/Editor/HubUnlockBuilder.cs`, `Assets/Prefabs/Hub/HubUnlockShots.prefab`
- Edit: `HubLock.cs`, `HubSocketGlow.cs`, `HubLightDirector.cs`, `HubBridgeSpark.cs`, `HubPortalVisual.cs`, `WorldData.cs`, the `World_*.asset` files
  (new text field only), `HUB.unity`; `Assets/Scripts/Core/Sfx.cs` (step 0 only)

## 0. The weird sound on the Fire bridge (small, do it first)
The user hears it when rolling onto the bridge. Very likely cause: `CP_Bridge_Fire`, an INVISIBLE checkpoint across the start of the bridge
(`CP_Entrance_Fire` is a second one, after it). It plays the `Checkpoint` chime (0.57 s, 880 / 659 / 440 Hz) with nothing to see, and again each time the
ball comes back from another checkpoint.
- Fix, Inspector only, no code: `HUB.unity` > `Sfx` > `Sounds` > `Checkpoint` > `Volume` = 0. The user may have done it already: check first. Never change the
  `Sfx` prefab (levels keep the chime). The checkpoints themselves stay: they are the respawn points.
- If the user still hears it with Volume 0: `Sfx` > `Log Sounds` ON, roll over the bridge, report the lines. Do not guess another fix.
- For the shot: `Sfx.PlayAt` ignores Z and pans with world X, wrong in the 3D hub. If the bridge sounds are too loud, silent or on the wrong side when the camera
  is there, add a `Use 3D Distance` tickbox in `Sfx.cs` (default OFF = levels unchanged, ON in the hub only, pan from the camera's right side).

## 1. Two moments instead of one
- `HubLock.IsOpen`: as today, true and SAVED at once. Closing the game in the middle of the shot loses nothing.
- New `HubLock.IsRevealed` + an event: the world lights up. A shot calls it at the right beat. With no shot (or no director) it is the same frame as
  `IsOpen`, so the hub works exactly as today. A world already open at load is revealed at once, with no shot, sound or animation.
- These wait for `IsRevealed`: `HubSocketGlow`, the opened count and the burst of `HubLightDirector`, the portal's `Ignite()`, the lit CPU cube face.
  The objects of the obstacle (bridge piece, pile, hatch) belong to the shot's own beats.
- The burst of light goes on the world being shown, not on the ball, when a shot plays.

## 2. `HubUnlockDirector` (one in the hub) and `HubUnlockShot` (one per world)
- The shot: its lock, its `WorldData`, a list of camera points (empty objects, position + rotation + field of view), the time of each beat. All in the
  Inspector with tooltips. Selecting the shot draws the path and the view of each point in the Scene window.
- The camera follows a smooth curve through the points (no stop at each point, ease in and out at the ends), then lands exactly on the gameplay view.
- Start: input off at once; wait until the ball stands still on the ground (0.6 s at most), then the camera leaves. The ball must be safe: it never rolls
  off, never dies. If it does die or respawn anyway, end the shot cleanly, reveal the world and give the controls back.
- End, and also `OnDisable`: input, pause menu, cabinet menu and mouse camera always come back. A button held or pressed during the shot must not make the ball
  jump or dash at the end.
- HUD and chip counter hidden during the shot. The game is not paused: effects and music go on.
- Two locks at the same moment: the second shot waits for the first.
- TEST: a `Test Shot` field / context menu that plays any shot in Play mode WITHOUT saving, as often as wanted, then puts the world back as it was.
- No allocation per frame. Everything is prepared at scene start (the switch must not cost a long frame).

## 3. Fire: starting times (about 9 s in total)
| Beat | Seconds | What we see |
|---|---|---|
| 1 Zap | 0.6 | The pad just touched bursts, arcs around the ball. |
| 2 Cable | 2.2 | The camera flies behind a bright pulse that runs along the cable of the pad touched LAST, up to the gap. Ease in and out. |
| 3 Bridge | 2.6 | Low view from the side of the gap: the bridge builds itself. |
| 4 World | 2.4 | The last segment locks: big arc, the wiring reaches the portal, the portal ignites, `IsRevealed`. The camera pulls back and up until the whole Fire chip is in frame, lighting up. The text shows. |
| 5 Back | 1.2 | One smooth move back to the ball, controls on. |

- The path follows `HubCable.Points` of cable A or cable B: two routes, both must work. The camera never goes through walls, pylons or the CPU cube.
- Total time identical for both pads.

## 4. `HubBridgeBuild`: the bridge
- About 10 visual segments covering `Bridge_Fire_Gap` exactly, same material. Built by the builder from the real size of the piece.
- From the lobby side to the Fire side: each one flies in from below and the side with a small turn, overshoots a little, then locks with a click, a spark and a
  short flash. The rhythm speeds up toward the end.
- Two wiring lines (`HubCable`, one per pad) run along the segments as they lock, then on to the portal. They stay lit for good.
- When it is finished, the segments are switched off and the real slab shows: no visible change, no gap, no z-fighting. The slab's collider is the only
  collider, on from the moment the build ends.
- Already open at load: only the slab and the lit wiring.
- `HubBridgeSpark` keeps the arcs; its single rising slab is not used when a build is linked.

## 5. The text
- New field in `WorldData`: `UnlockLine` (default `SYSTEM ACTIVATED`). The card shows `Title` (big, world colour), `UnlockLine`, `Subtitle`. Nothing typed in the code.
- Look: same family as the level list and the title frame (JetBrains Mono, thin corner brackets), left third of the screen, never over the portal.
- It types itself fast (about 0.4 s), stays, then cuts out before the camera is back. Readable for at least 1.6 s.
- `GameSettings.Flashes` OFF: no flicker, soft fades, no hard flash anywhere in the shot.

## 6. The music opens up
- The hub track (`01_Hub_Motherboard_5Quadrants_80bpm`) already has the layers of each world, off at the start. Use the existing
  `ElementoMusicEngine.SetQuadrantActive(quadrant, true)`: 0 Fire, 1 Earth, 2 Air, 3 Water, 4 Core. Do not edit the engine or the track.
- It enters on the next bar (a bar = 3 s at 80 bpm). Ask for it early enough in the shot that it is playing when the world lights up (`IsRevealed`),
  never after. Inspector field: seconds before the reveal.
- Worlds already open at load: their layers are on from the start (`immediate`), with no swell.
- With no shot (D2 worlds before D2 is built), the layer starts when the lock opens.
- The music of the tutorial can travel into the hub and the engine can be replaced: find it again like `HubLightDirector.FindEngine` does, then set the open
  worlds again. Only when the engine plays the hub track.
- `Test Shot` puts the layer back as it was.

## Done when (D1)
0. Rolling over the Fire bridge is silent (no chime), dying there still respawns at the bridge, W1 checkpoints still chime. `Log Sounds` is OFF.
1. Warn the user first (it clears their open worlds), then `Elemento/Hub/Reset Hub Locks`. Real play: A then B, and B then A. Both shots play to the end.
2. Screenshots of each beat for both routes, 1920x1080, and one with Flashes OFF.
3. Mashing every button and the stick during the shot changes nothing; holding Jump and Dash at the end does nothing.
4. Esc / Start does not open a menu during the shot, and works right after it.
5. Stop Play in the middle of beat 3, play again: the bridge is there, the world is lit, no shot.
6. Walk over the new bridge and along its edges: no step, no hole. The Fire portal opens its level list.
7. Return from W1_L01 and start from the title screen: both as before, no shot.
8. Earth, Air, Water and Core still open as today (they have no shot yet).
9. The Fire music layer is on after the shot, still on after coming back from W1_L01, and off with no world open (print `IsLayerActive` for each).
10. The longest frame during the shot. Above 25 ms: find it and fix it. Console: 0 new errors / warnings.

---------------------------------------------------------------------------------------------------
# PART D2: Earth, Air, Water, Core (about 5 to 6 s each)

## Files you may touch
The files of D1, plus `HubLandslide.cs`, `HubDropHatch.cs`.
Same system, same ending (world lights up, portal ignites, wide view, text, back to the ball). Only the middle is different.

| World | Its big moment |
|---|---|
| **Earth** | Dash the keystone: the shot starts AT THAT HIT, not when the lock opens. The pile comes down slower and heavier (about 1.6 s instead of under 1 s), camera low in front of it. Then the collapse goes on: 12 to 16 EXTRA rocks on the bridge behind it blow up one after the other, away from the player, and the camera flies through the opening behind the wave to show the green world. |
| **Air** | The third pin breaks: its trace lights up to the hatch, the hatch drops, the camera DIVES after it through the hole. The white motherboard world lights up below, spreading out from under the hole. |
| **Water** | The slam on the pad sends a ring of blue light out of it. The return bridge (`Bridge_Water`) builds itself downward with `HubBridgeBuild` (fluid, like a wave, no sparks). Then the camera skims over the world as it lights up. |
| **Core** | The contact on the ceiling: the camera pulls away from it, the purple light spreads over the upside-down world, then the camera rolls upright and shows the lobby below with the CPU cube's purple face lit: the machine is whole. Slow roll, no nausea. |

- Earth extra rocks: decoration only. They sit BEHIND the pile, never in the lock's `Blocks`, not breakable by the player, gone when the world is already open. They
  must not give a way over or around the pile: repeat the "nobody gets past" test.
- Earth: if anything stops the pile before the lock opens, controls come back and the pile resets as today.
- Air: the hatch falls for 0.8 s and the lock hides it after 1 s. Keep the fall in frame, change both times together if needed.
- Core: the ball is upside down, held by the gravity shaft. It must still be there, still flipped, when the shot ends.
- Air, Water, Earth and Core portals are far behind their chip (more than 60 u from the entrance): frame the whole world, the portal ignites as a bright point in it.
- Texts: from `WorldData`, whatever the user wrote. Never invent any.

## Done when (D2)
Screenshots of the beats of the 4 shots. The checks 3 to 5, 9 and 10 of D1 for each one. Every lock in real play once (the user grants the powers in the Inspector or by
the existing cheat). Core: ball still flipped. Earth: 2 minutes of jumps and dashes, no way past the closed pile.

---------------------------------------------------------------------------------------------------
## Report (each part)
AGENTS.md format, plus screenshots, the final times of each beat, the values you changed from this file and why, and what the user must do by hand.
