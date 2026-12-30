# CURRENT_TASK: Hub fast travel (Claude Code)

Mode: claude-code-build
Branch: `fast-travel` (same commit as `main` on Dec 29 2026: e3d9fbf). Three phases, ONE PER SESSION. The user confirms the phase in the chat. Do only that phase, report, stop.
Written by reading files, never tested in Unity. If the project disagrees with this file, trust the project and say so.
Version 5 (Dec 29, evening). **Phase 1 is DONE** (report of Dec 29): do not run it again. **Next = phase 2.** Phase 3 is decided.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`.

`[USER]` = decided. `[DEFAULT]` = proposed, waiting for the user. No open question is left. **Phase 3 must not start before the user has approved phase 2.**

## The idea
- [USER] **Level portals** = travel from world to world. The level list can change world, and going back from it moves the ball to that world's portal.
- [USER] **Electric cables** = the reward for finishing the parkour of a world. They link the centre of each world, the lobby and the skin shop. Mostly a fast travel option, not a challenge.

---------------------------------------------------------------------------------------------------
# PHASE 1: change world in the level list, and travel

## Files you may touch
- New: `Assets/Scripts/Hub/HubTravel.cs`
- Edit: `LevelSelectTerminal.cs`, `HubPortal.cs`, `HubArrival.cs`, `HubVoidFade.cs`, `Editor/LevelListBuilder.cs`, `TerminalCanvas.prefab`
- `HUB.unity`: only new Inspector values on objects that already exist
- `RespawnManager.cs`, `CC_ELEMENTO.cs`: read only. If one must change, stop and ask.
- The Start menu and its Sectors page do not change.

## The rule "reached"
- [USER] A world is REACHED when the ball has rolled into its level portal once. An open lock is not enough.
- Save key: `HubReached_` + `WorldData.ScenePrefix` (example `HubReached_W1_L`), through `SaveFile`, never `PlayerPrefs`. Never use the world's title or asset name: they will be renamed.
- Old saves: a world with at least one finished level counts as reached.
- `HubPortal` writes it, just before it opens the list. If `HubPortal` contains `DemoEndCard.TakesPortal` (web demo), the key is written only when the real list opens, not when the demo card takes over.
- `HubTravel` (static) owns the rule: `IsReached`, `MarkReached`, `ReachedCount`.

## 1A. Change world
- [USER] The list opens at the level portals only, as today.
- LB / RB and Q / E, like the Sectors page. It wraps around.
- World order and arrival points: use `HubArrival.Returns`. It already holds the 5 worlds (Fire, Earth, Air, Water, Core) and their points. Do not make a second list.
- LB / RB works as soon as 2 worlds are reached. With only 1, the buttons do nothing and no hint is shown.
- Each world remembers its selected row (`LastRow` already does it).
- Redraw everything: color, title, rows, totals. Remember that `_titleMaterial`, `_focusMaterial` and the pooled rows are reused.
- Small animation on the change: the list slides sideways and the new color washes over the screen, about 0.2 s, unscaled time, Inspector field. A second press during it is accepted at once.
- 5 small marks near the title show which world is on screen. Unreached = hollow and grey.

## 1B. A world that is not reached
- [USER] It shows its real title, but looks not discovered: all grey, status `SECTOR NOT DISCOVERED`, no level names, no count, no world color. Every text is an Inspector field.
- A / Enter: the deny sound. Back: closes, the ball does not move.

## 1C. Back = travel
- [USER] If the world on screen is reached and is not the one the list opened on, Back moves the ball to that world's point in `HubArrival.Returns`.
- The key hint must say it before the press: `ESC / B = BACK` becomes `ESC / B = TRAVEL TO {title}`. Nobody is moved by surprise.
- Back on the world the list opened on: closes, exactly as today.
- Aether: its point is `Core_Return`, in the lobby beside the gravity elevator. Keep it (user decision of Dec 23).

## 1D. The travel animation
- Reuse `HubVoidFade` (dissolve, dark dip, reform). Add one public method to travel to a point. No second fade system.
- The particles and the dip take the color of the world you go to. The world title shows for about 1 s on arrival. Whole trip about 1.5 s, times in the Inspector. The fall in the void keeps its own look and times.
- `GameSettings.Flashes` off: soft fades only.
- Traps, already seen in the code:
  1. `FinishQuietFall` puts objects back to the last checkpoint. Call `CommitAll()` first, as `HubRace.EnterWorld` does, or things done since then are undone.
  2. Set the return point to the arrival point, so a fall after the trip comes back there and not to the old world.
  3. The trip is not a death: no death sound, `Attempts` and `PlayerKilled` unchanged.
  4. The list must not open again on arrival.
  5. `HubVoidFade` does nothing while `Time.timeScale` is 0 or while the list is open (`Busy`). Close the list first.
  6. Leaving the Core ceiling with gravity flipped: the ball must land upright. See `GravityShaft.Reapply`.
  7. If `HubVoidFade` is missing or disabled, the ball is simply placed at the point.

## Done when (Play mode; copy the `Saves_Editor` folder first and put it back at the end)
1. New save: only Fire reached, no hint, the list looks and works as before.
2. Fire and Air reached: from the Air portal, RB to Fire, A starts a Fire level. Leaving that level lands at the Fire portal.
3. Air to Fire with Back: the ball arrives at `Fire_Return`, controls back, the list stays closed. Then fall in the void: it comes back to Fire.
4. An unreached world is grey with its title only, and cannot be entered or travelled to.
5. From the Core ceiling to Fire, then to Aether: always upright, camera behind the ball.
6. Break a block or touch a contact just before a trip: still done after it.
7. Two save files with different reached worlds do not mix. An old save with finished levels shows its worlds as reached.
8. Keyboard and gamepad. Mashing LB / RB / A / B never freezes the game or leaves `Time.timeScale` at 0.
9. 0 garbage per frame while the list is open and nothing changes. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
# PHASE 2: the electric cables (reward for the parkour)

## First, one small fix from phase 1
- The arrival title (`OVERHEAT` in orange) is hard to read over the lit Fire portal. Put a soft dark band behind it, like the band of the level list. `LevelSelectTerminal.cs`, `LevelListBuilder.cs` and `TerminalCanvas.prefab` may change for this only. Same rule as before: compare the prefab with the builder first, stop if a hand edit would be lost.

## Decided
- [USER] A cable activates only when the parkour of its world is finished. Reaching the portal is not enough.
- [USER] Finish Fire: Fire and the lobby are linked. Finish Earth: Earth joins the network. Same for Air and Water. The skin shop is in the network too.
- [USER] A small animation shows that the cable is now active.
- [USER] No U-turn and no jump out during a hub ride. Level cables do not change.
- [USER] Fast rides: 3 to 4 s.

- [USER] "Parkour finished" = the hub race of that world is won (`HubRaceData.HasBest`, saved under `BestTime_RACE_<Id>`). A race already won in an old save lights its cable at load, with no animation.
- [USER] Star layout: the world cables meet in the lobby, one node per place around the CPU cube, each on the side of its world. World to world = two rides. No ring.
- [USER] A small cable links the lobby and the skin shop. It is always on: the hub starts after the tutorial.
- [USER] World end: exactly above the centre of the race vortex, reached by a jump at its apex. The ball rolls under it to open the race, and jumps into it to ride. The Fire portal will move later: do not place anything from its position.
- [USER] Animation: the node ignites and a pulse of light runs along the cable toward the lobby. About 2 s, once, the controls stay on, no camera shot.
  It plays when the player is back in the normal hub after the race (the cables are hidden during it), so also if he leaves before touching the real atom.
- [USER] Aether has no cable for now: the gravity elevator is its link. Later it gets its own race and diamonds, so its cable must only be one more object.
- Later, not now: cables to hidden islands. So a `HubCableLink` can also have no race at all (always on).

## The node above the vortex (numbers read in the code, to check in Play mode)
- Vortex at (-120, 4.5, 130). A full jump is 3.15 u (JumpStrength 21, gravity 70): the ball's middle reaches 3.65 above the floor. Start with the node's middle 4 u above the floor, (-120, 8.5, 130), and lower it if a normal jump misses it.
- Conflict: `HubRacePortal` opens the race card when the ball is closer than Radius 2.5 and lower than Height 2.5. A jump toward the node would open the card first. Set `Height` to about 1 on the race portal (Inspector value, no code), so only a ball on the floor opens it. Make sure `Build Races` does not put 2.5 back.
- Coming out at the vortex: the ball must land more than 3.5 u from the middle, on solid floor, or every arrival opens the race card. It leaves flat, in the direction it was travelling, with enough End Speed.
- After CANCEL the ball stands at the edge: a jump from there must also reach the node.
- Hidden, with no trigger, as soon as `HubRace.State` is not Off: the camera of the suck-in looks down from above, through the node. It comes back after the ball has landed from LEAVE.
- Lobby node: same idea, it floats and the ball jumps in.

## Facts
- Only the Fire race exists on `main` (`Race_Fire.asset`, vortex at (-120, 4.5, 130)). Build Fire and the shop now. Earth, Air and Water: one new object each, after their race is built. No new code for them.
- Straight lengths to the middle of the lobby: Fire 177 u, the other centres about 170 u, shop 57 u. At today's 30 u/s Fire takes about 6 s. 3.5 s needs about 50 u/s.
- `ElectricCable` has a 3D steering path, but it is only placed in demo scenes. Not tested in the hub.
- The node picture is a flat Quad: seen from the side it disappears.
- `HubCable.cs` already exists (the conductor wires). Do not reuse the name.

## Files you may touch
- New: `Assets/Scripts/Hub/HubCableLink.cs`, `Assets/Scripts/Hub/Editor/HubCableLinkBuilder.cs`
- Edit: `ElectricCable.cs`, `ElectricCableNode.cs`, `CC_ELEMENTO.cs` (state Cable only), `HUB.unity`
- `HubRace.cs`: at most one event when a race is won, if nothing usable exists.

## Build
- `ElectricCable` new options, all OFF by default so levels do not change: `Ride Time` (above 0 = the speed comes from the length), `Locked Ride` (no U-turn, no jump out), nodes that face the camera.
- `HubCableLink`: which race data lights it (empty = always on, like the shop). Not active = a dead dark wire, no trigger. Active = lit in gold, with the existing `M_Cable_*` materials, like every electric cable of the game (also the shop cable). See `race_charges_ending.png`, picture 4.
- Nodes sit off the main paths, outside every trigger, with solid floor at the exit. Lobby nodes: the ball must not be able to roll from one into the next by accident.
- The cable never crosses a playable path, a secret portal or a hub diamond.
- The builder says what it creates and asks first. Objects go in the existing hub folders, never in `HUB_LAYOUT`, `HUB_BG_PROPS` or an `X_Interior`.
- Fire first. The user rides it and says yes before the shop cable is placed.
- The race itself (its atom, card, hatch) does not change in this phase.

## Done when
1. Fire race not won: dead wire, nothing catches the ball. Win it: the animation plays once. Stop and Play again: lit, no animation.
2. Ride both ways in 3 to 4 s (the shop may be shorter). The camera stays behind the ball, no wall in front of the picture.
3. The ball leaves on solid floor, upright, never caught again at once.
4. A ride never starts the void fall. A cable in a level behaves exactly as before.
5. During a race the cables are hidden and cannot be used. Unlock shots still look right.
6. Frame time with the cables lit, compared with before. The target is a Web build.
7. Fire node, 10 jumps from different sides, walking and running: the ride starts and the race card never opens. Rolling over the vortex still opens the card, sealed or not.
8. New save: the shop cable is lit and works at the first arrival in the hub.

---------------------------------------------------------------------------------------------------
# PHASE 3: the race gives the cable, not an atom

## Decided
- [USER] Winning a hub race no longer gives a story atom. Its reward is the cable.
- [USER] The story atoms of the races become the reward for finishing the secret portals.

- [USER] The 30 mini atoms become 30 electric charges. The last one makes them fly together into one big spark at the centre, with the same camera moment as today.
- [USER] The player touches the big spark to end the race, with no time limit. It jumps into the cable node and the cable animation plays.
- [USER] Notes 11, 12, 28, 29 and 30 go to the 5 secret portals, one each. The secret levels do not exist yet: only free the notes here, place nothing.
- Pictures to match, in `AI_CONTEXT/hub_refs/`: `race_charges_looks.png` and `race_charges_ending.png`. They show the look and the order of events, not exact sizes or positions.

- [USER] Look A, ION ORB: a ring, a white core, small moving arcs inside.
- [USER] The charges are gold in every world, like all the electricity of the game. The blocks, walls and trail keep the world color.
- [USER] Race already won: the same ending, shorter as today, but the spark goes into the ball and the cable only flashes.

## The charge
- One flat quad that faces the camera, one shader, one shared material for the 30, arcs animated in the shader. No script per charge, no Unity light. Keep the instancing and the `_Light` value of `HubRaceAtom.shader` (next 3 bright, later ones faint).
- Small arcs must still read from far: never thinner than about a pixel and a half, as in `HubRaceAtom.shader`.
- `GameSettings.Flashes` off: slow arcs, no flicker.
- The big spark is the same drawing, larger, with more arcs. It is not an `Atom` any more: it saves no note.

## The end of the race
1. 30th charge: the clock stops, the best time is saved, the charges fly to the centre (the comets of today).
2. The big spark waits above the vortex with the light column of today. The dead cable node can be seen right above it: the two must not overlap. (Phase 2 hides the cable during a race. From this step on it is drawn again, still with no trigger.)
3. Touch: it goes through the ball and shoots straight up into the node, about 0.5 s. Then the result card opens.
4. LEAVE: back in the normal hub, the phase 2 animation runs to the lobby. It plays once, never twice.
5. Leaving before touching the spark: the race counts as won and the cable lights up, as in phase 2.

## Words
- `ATOMS 12 / 30` becomes `CHARGES 12 / 30`. `ATOM SECURED` becomes `CABLE ONLINE`. The `ATOM` line of the card becomes `CABLE`: `OFFLINE` or `ONLINE`.
- `TrialCatalog.asset`: `Win the atom of the Fire race` becomes `Win the Fire race`. Its condition is the race won, not the note. Never lose a trial already done.

## What depends on the atom today
- `HubRace.cs`: `RealAtom`, `Arm`, `DressRealAtom` (ghost), `AtomWord`, the texts of the cards, `Win` through `RealAtom.Taken`.
- `HubRacePortal.cs`: the hatch is sealed when the atom is owned. It becomes: sealed when the race is won. The lock drawn on it becomes a lightning bolt.
- `HubRaceBuilder.cs`, `HubRaceHud.cs`, `HubRaceCard.cs`, `HubRaceData.NoteNumber`, `NoteLibrary` (where each note is hidden), `Progress/Trials.cs`.
- An old save that owns note 12 keeps it. An old save with a best time and no note 12 is now sealed with its cable on.

## Files you may touch
- The files of the list above, `Race_Fire.asset`, the race prefabs in `Assets/Prefabs/Hub/Race/`, `TrialCatalog.asset`, `HUB.unity` through the builder, `HubCableLink.cs`.
- New: one shader for the charge and its material. Do not delete the old atom shader, mesh or materials: list them as unused in the report.

## Done when
1. Full race on a new save: the 5 steps above in order, cable lit, no note given.
2. Race already won: shorter ending, best time updated, no second cable animation.
3. Leave before touching the spark, then Stop and Play: hatch sealed, cable lit.
4. Lose on time, retry, die in the lava: same as before.
5. The 30 charges can be told apart from the fire jets and the lava, from the start and from far.
6. Trials, Archive and menu totals are right on a new save and on an old one that owns note 12.
7. Frame time compared with the old atoms. Console: 0 new errors or warnings.