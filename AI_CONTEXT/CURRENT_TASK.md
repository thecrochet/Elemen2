# CURRENT_TASK: Travel rings, places and cinematic (Claude Code)

Mode: claude-code-build
Two steps, R4 and R5, ONE PER SESSION. The user confirms the step in the chat. Do only that step, report, stop.
R1, R2 and R3 are done and merged into `main` (c041816). Start from a `main` that also holds the menu work (`title-uniformity`, steps M1 to M4): it changes `HUB.unity`, `AutoPause.cs`, `HubRaceCard.cs` and `HubRaceHud.prefab` too.
Written by reading `main` at 87ed3cd (Dec 30), never tested in Unity. If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`.
`[USER]` = decided. `[DEFAULT]` = proposed: ask the user about every one of the step before you start.
All other AGENTS.md limits stay: no Git writes, no packages, no Project / Build Settings, never delete or rename assets, never leave Play mode on, put the save back after every test.
If a value exists in the Inspector, change it there, not in code.

## Decided (Dec 30)
- [USER] The rings stay. No orb, no cable in the hub.
- [USER] The travel map stays as it is. Do not change its look, its model, its traces or its controls. One exception: it never leaves by itself (R4, 3).
- [USER] You may move the hub blocks named in this file. For any other block: ask first.

---------------------------------------------------------------------------------------------------
# STEP R4: places and rules

## 1. Places (world positions). Show pictures and wait for a yes BEFORE you save the scene
| Object | Today | New |
|---|---|---|
| `Ring_Lobby` | (0, 4, -13) | [USER] on top of the CPU cube. [DEFAULT] (0, 12, 0): 4 u above the top (y 8), like the Fire ring over its floor |
| `Ring_Lobby` landing | (0, 1, -8.5) | [DEFAULT] the same place: the ball jumps down in front of the cube, on the spawn side |
| `Shop_Step_1` | x -2 | [USER] x 0 |
| `Shop_Step_2` | x 2 | [USER] x 0 |
| `Ring_Shop` | (-5.75, 4, -55) | [USER] on the line of the cube and the path, x 0. [DEFAULT] (0, 5.3, -72), above `Shop_Step_3`, the last block before the shop |
| `Ring_Shop` landing | (-5.75, 0, -59.5) | [DEFAULT] on the same block, about (0, 1, -74), looking at the shop |
| `Diamond_0` | (0, 14, 0) | [USER] Fire world, behind the small castle tower, see 4 |

- Why not over the old island: the gravity shaft is at (0, y, -60), and a jump from `Shop_Step_2` would go into a ring at its entrance by accident.
- Height of the shop ring: a jump is about 3.15 u. From the island or the shop floor (y 0) the ball must pass under the catch zone, from `Shop_Step_3` (y 1) it must reach it. Check it.
- `Landing` of the lobby ring: the ball must clear the edge of the cube. `Throw Up` is in the Inspector.
- Positions are written in `HubRingBuilder.cs` too: change them there as well, so a new build does not bring the old ones back.
- `Shop_Step_1` and `_2` keep their z, size and height. The path must stay easy: 5 walking + 5 running, no power, 0 falls on the way there.

## 2. When they appear
- [USER] The lobby ring and the shop ring do not exist before the Fire race is won. New save: no ring anywhere in the hub.
- [DEFAULT] Rule: they are lit as soon as ONE hub race is won, whatever the world. For the player it is the Fire race, but nobody can end up with a ring that leads nowhere.
- Do NOT put `Race_Fire` in their `Race` field: `HubRing.Of(race)` returns the first ring with that race, so the end of the Fire race could wake up the wrong ring. Use a separate field.
- They are far away when the race ends: lit without animation, no camera shot. Hidden during a race, as today.
- An old save with a won race: lit at load.

## 3. Always confirm [USER]
- `HubMap` leaves at once when only one other ring is lit (`OnlyOne`, `_only`). Remove it: the map always waits for A / Enter / Space, and B / Esc always comes back out. The two keys are always shown.

## 4. The diamond
- [USER] It goes to the Fire world, BEHIND the small castle tower: you have to go around the tower to find it.
- That tower = the one of the secret portal, `Fire_Tower_4` + `Fire_Tower_5` with its crown (`SecretA_Cap`, `SecretA_Lip`), at (-165, 99). Not the big one with diamond 5 (`Fire_Tower_1` to `3`).
- Behind = its west side, away from the lobby. The tower ends at x -169 and the ground of the chip at x -170: there is only 1 u to walk on.
- [DEFAULT] One small new block against the edge of the chip, 4 x 1 x 4, centre (-172, -0.5, 99), top at y 0, and the diamond at (-172, 1.5, 99). Move the block 0.03 if a line flickers.
- Base power is enough, there and back: walk around the tower on the north or the south side.
- Not seen from the Fire bridge, the level portal, the race vortex or the front of the tower. Seen as soon as you turn the corner. Pictures from these places.
- The block goes in `World_Fire` (never in `HUB_LAYOUT`) and in `Roots` of the Fire `HubSocketGlow`: dark until Fire opens.
- `Diamond_0` moves from the folder `Lobby` to `World_Fire`. Its Id stays 0 and `HubPlaced` stays 6: a save that owns it keeps it. Never use `Renumber Diamonds`.
- It is hidden during the Fire race like the others, and comes back after. Check it: start, fall, RETRY, LEAVE. The invisible race wall at x -170.5 must not be there outside a race.

## 5. Can he get on the cube?
[USER] Reaching the lobby ring with the dash is enough. Before that, it may be impossible.
Test with a bot, no element power, then with the dash only: walls of the cube, from the socket (y 2) to the top (y 8).
- With the dash it must work at least 8 times out of 10. If not, propose one small step block with a picture. Do not make it easy with the base power.
- Without the dash: say what happens, change nothing.

## Files you may touch
`HubRing.cs`, `HubRingBuilder.cs`, `HubMap.cs` (point 3 only), `HUB.unity` (the objects of the table, the new block and the `Roots` list of the Fire `HubSocketGlow`).

## Done when
1. New save: no ring. Win the Fire race: Fire, lobby and shop rings lit. Stop and Play: still lit.
2. Trips between the three rings, 10 each way, Jump and Dash mashed: always solid floor, never caught again at once.
3. A test with only one other ring lit: the map waits.
4. Path to the shop, cube and diamond tested as above. Diamond picked up once, still owned after Stop and Play.
5. Pictures: the lobby from the spawn, the line cube - path - shop from above, the shop ring from the island, the diamond.
6. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
# STEP R5: the way in and the way out, cinematic

## Wanted [USER]
The ring holds the ball and electrifies it, a bit longer than today. Another animation when the ball comes out. The camera plays with it, even for only 1 second.

Today: in 0.35 s, out 0.4 s, no camera move. Try first with only the numbers in the Inspector (`In Time`, `Out Time`, `Control Back`) and tell the user what is still missing.

## IN, about 1.0 s [DEFAULT]
| Time | Ball and ring | Camera |
|---|---|---|
| 0 - 0.25 | arcs grab the ball and pull it to the middle | starts to come closer |
| 0.25 - 0.8 | HELD: it hangs in the middle and trembles a little. Arcs from the ring hit it, change place about 10 times a second and get stronger. The ring turns faster, its light rises | goes round the ring by about 40 degrees, close, the ball in the middle |
| 0.8 - 1.0 | the ball comes apart into light, the light fills the picture | last quick push toward the ball |

Then the map, as today.

## OUT, about 1.0 s [DEFAULT]
| Time | Ball and ring | Camera |
|---|---|---|
| 0 - 0.3 | the light goes away. The ring is alone, it charges: arcs run to its middle | low, in front of the ring, looking up a little |
| 0.3 - 0.55 | a burst: the ball is there, white, covered with arcs | holds |
| 0.55 - 1.0 | the ring throws it. Its skin comes back, a few last arcs crawl on it and die when it lands | follows, and ends exactly behind the ball |

- The controls come back at the landing at the latest, never while the camera still moves on its own path.
- [USER] No skip: about 2 seconds is short enough. A button pressed during IN or OUT does nothing, and must not choose a destination on the map or make the ball jump at the end.
- [DEFAULT] B / Esc on the map: a short way out, about 0.4 s, no camera move.
- The end of the race (R3) does not change.

## Camera rules
- One `CinemachineCamera` of its own, off outside a trip, or a path like the shots already in the hub (`HubUnlockDirector`): look at how they do it first. The camera of the player is never edited.
- It never goes through a wall, a block, the cube or the kiosk, at the three places. Test the choice of the side: if one side is blocked, take the other one.
- No cut that shows the sky or the void. Back to the play camera with no jump: the last frame of the shot = the first frame of the play camera.
- Menu, focus lost, scene change, script disabled at any moment: the camera, the ball, the light and the controls are given back (`HubMap.Cancel` already does it for the rest).
- `GameSettings.Flashes` off: no flicker, no bright flash, arcs still or slow. If the camera shake option is OFF: no shake at all.

## Cheap
Web build is the target. Use the arcs that exist (`HubArc`, `HubRingArcs.shader`) and the fade of `BallVisuals`. No shader variants, no Unity light, no texture, 0 garbage per frame, nothing running outside a trip.
All times, angles, distances and strengths in the Inspector.

## Files you may touch
`HubMap.cs`, `HubMap.prefab`, `HubMapBuilder.cs`, `HubRing.cs`, `HubRing.prefab`, `HubRingBuilder.cs`, `HubArc.cs`, `HubRing.shader`, `HubRingArcs.shader`, `HUB.unity` (these objects only). New: one script for the camera of the trip if it is cleaner.
The map itself (its picture, its model, its controls) does not change. `CC_ELEMENTO.cs`, `BallVisuals.cs`, `RespawnManager.cs`: read only. If one must change, stop and ask.

## Done when
1. A row of 8 pictures for IN and 8 for OUT, at the three rings.
2. Trips in all directions, 10 each, with every button mashed: always solid floor, camera behind the ball, controls back.
3. Every button mashed during IN and OUT: nothing is skipped, nothing is chosen.
4. Pause in the middle of IN, map and OUT. Flashes off. Shake off.
5. Time of a full trip. CPU time and draw calls during IN and OUT.
6. Console: 0 new errors or warnings.