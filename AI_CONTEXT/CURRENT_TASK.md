# CURRENT_TASK: Hub travel rings (Claude Code)

Mode: claude-code-build
Branch: `fast-travel` (R1 is commit 2b6a4d0). Steps R1, R2, R3, ONE PER SESSION. The user confirms the step in the chat. Do only that step, report, stop.
Version 10 (Dec 29, night). **R1 and R2 are DONE** (reports of Dec 29): do not run them again. **Next = R3, the last one.** It replaces every earlier version and `HUB_CABLE_LOOK_TASK.md`.
Written by reading files, never tested in Unity. If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`.
Pictures to match, in `AI_CONTEXT/hub_refs/`: `hub_ring_travel.png`, `race_charges_ending.png`, `race_charges_looks.png` (look A). They show the look and the order, not exact sizes.
`[USER]` = decided. `[DEFAULT]` = proposed. Ask the user about every `[DEFAULT]` of the step he has not answered before you start.

## Done before (do not run again)
- Changing world in the level list, and travelling from level portal to level portal (e7575dc). It stays.
- An electric cable in the hub from Fire to the lobby (914efef). It works, but the user does not want a cable in the world any more: step R1 takes it out.

## The idea
- [USER] There is NO cable in the world. Only big electric RINGS (a nod to Sonic). You jump into one, you come out of another.
- [USER] The circuit exists only on a map seen from above: the hub drawn like a chip, traces with 45 degree bends.
- [USER] Travel is almost instant, like current. The ball becomes electricity and sparks along the trace to the destination.
- [USER] All lit rings are one network. You can go from one side straight to the opposite one, through the CPU.
- [USER] A world's ring lights up when its hub race is won (`HubRaceData.HasBest`). The lobby ring and the shop ring are always lit.
- [USER] Every trip shows the map. Aether has no ring for now. Later: Earth, Air, Water, Aether, hidden islands. Each must only be one more object, no new code.

---------------------------------------------------------------------------------------------------
# STEP R1: the rings

## Take the cable out
- Remove `CableLink_Fire` from `HUB.unity`.
- Put `ElectricCable.cs`, `ElectricCableNode.cs` and `CC_ELEMENTO.cs` back to their text of commit e7575dc (`git show` is allowed, it only reads). If one of them changed since 914efef for another reason, keep that change and say so. Level cables: as before.
- `HubCableLink.cs` and `HubCableLinkBuilder.cs` are not used any more. Do not delete them: the user will. Take what is useful first (states, hiding during a race, wake-up).
- Keep the arrival title fix and the race portal `Height` 0.7.

## The ring (new prefab, one small script `HubRing`)
- A thick 3D ring, about 3.5 u wide, tube radius about 0.3. Dark glass, thin gold edge, hot gold core. Never flat, from any side.
  The core and the edge come from the angle between normal and view, with the part along the ring removed first (mesh tangent): the core always faces the camera.
- Small electric arcs crawl on it (shader, on an extra low mesh). [USER] It turns slowly on itself, like a Sonic ring. The ball can enter from any side.
- States: NOT SHOWN (its world is not revealed), DEAD (dull grey, clearly readable, no trigger), WAKING (once, about 1 s: the core lights up around the ring, a short burst), LIT.
- [USER, during R1] A lit ring is small when the ball is far (about 1.2 u wide) and grows to its full size (3.5 u) when the ball comes near, like the race vortex. It starts at about 12 u and is full at about 6 u, soft but fast, all in the Inspector. Its middle and its catch zone never change. A dead ring stays small. It is at full size when the ball comes out of it.
- Which race lights it is a field. Empty = always lit.
- Hidden, with no trigger, as soon as `HubRace.State` is not Off. Back once the ball has landed from LEAVE. A ring just lit by a race wakes up then, once. Already won in the save: lit at load, no animation.
- Under 5 000 triangles, no Unity light, no texture, 0 garbage per frame, no particles while nothing happens. Web build is the target.

## Places
- Fire: exactly above the race vortex, middle at about (-120, 8.5, 130), as the cable's node today. Tested there: 10 jumps out of 10. Same catch zone. Its lowest point stays at least 1.6 u above the floor: the ball rolls under it.
- Lobby: [USER] ONE single ring, for ever, also when every world has its ring. The lobby must not get crowded. [DEFAULT] In front of the CPU cube, on the side of the spawn, seen at the first arrival, but not on the straight way to a bridge or to the shop.
- Shop: on the shop chip, near its entrance, outside every trigger and outside the gravity shaft.
- Propose the exact positions of the lobby and shop rings in your plan, with a picture. The user says yes before you place them.
- The builder says what it creates and asks first. Never in `HUB_LAYOUT`, `HUB_BG_PROPS` or an `X_Interior`.

## Travel in this step (before the map exists)
- Jump into a lit ring: the ball goes to another lit ring, with the trip of phase 1 (`HubVoidFade`) for now. From Fire and the shop: to the lobby. From the lobby: to the last ring used, or the shop. It is only a stand-in for R2.
- Way out: the ball leaves the ring forward, lands on solid floor at least 3.5 u from the middle, upright, camera behind it. It cannot be caught again until it has landed and moved away.
- Things done so far are kept, and a later fall comes back to this ring (same rules as `HubTravel.Place`).

## Done when
1. New save: lobby and shop rings lit, Fire ring not shown, then dead once Fire is open. Rolling over the vortex opens the race card.
2. Win the race: the ring wakes up once. Stop and Play: lit, no animation.
3. Trips in all directions, 10 each, mashing Jump and Dash: always solid floor, never caught again at once, no race card, no void fall.
4. Pictures of the ring from the front, the side, below. Dead, waking, lit.
5. A level cable in PrefabLab works as before the cable work.
6. Triangles, draw calls, CPU time. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
# STEP R2: the map

## What R1 left (report of Dec 29, trust the project if it differs)
- `HubRing.cs`: rings register themselves in a static list, sizes, states, catch by distance, landing point, throw. `HubRingBuilder.cs`. Three rings: Fire, lobby (exit toward the CPU cube), shop.
- Landings, throws, sizes and positions are tested and may have been tuned by the user: keep them.
- The trip is a stand-in made with `HubVoidFade.TravelTo`. R2 replaces it for the rings only. The travel between LEVEL PORTALS (level list) keeps the fade, with no map.
- `LaunchFromPad` ignores Z: the ring sets the speed of the ball itself.
- The last ring used is remembered until the game closes.
- Not checked in R1: keyboard. Check it here.

## Two small ring fixes, first [USER]
- A ring is HIDDEN until its race is won. No grey ring in the world any more. On the map its contact is grey, with no ring and no trace. When the race is won it appears and grows with the wake-up of today.
- Faint square patches can be seen around the arcs of the ring, close up. Likely cause in `HubRingArcs.shader`: the soft light uses the distance divided by the slope, and the slope jumps from one zigzag piece to the next. Use the plain distance for the soft light, keep the divided one for the line.

## What happens (times in the Inspector)
1. IN, about 0.35 s: arcs pull the ball to the middle of the ring, it turns into electricity, the light fills the picture.
2. MAP. [USER] The player chooses where to go. The ball waits on its own ring. Stick, d-pad or arrows / WASD: the frame jumps to the nearest lit ring in that direction, and the whole way to it brightens (see "The CPU on the map"). A / Enter / Space: go. B / Esc: out of the ring he came in.
   - The frame starts on the most likely one: the lobby when he is in a world or in the shop, the last ring he came from when he is in the lobby. So pressing A twice is enough.
   - Only one other lit ring: no choice, it goes at once.
3. CURRENT, about 0.5 s whatever the distance: a jagged flash runs along the traces, through the CPU, with sparks and a tail that dies fast. It is electricity, not a ball that rolls.
4. OUT, about 0.4 s: the other ring flashes, throws the ball out, it takes its skin back during the fall.
Without the time to choose, a trip is about 1.3 s.

## The CPU on the map [USER]
- Every trace ends on its own CONTACT, a small circle at the edge of the CPU: Fire top left, Earth top right, Air bottom left, Water bottom right, shop at the bottom. The lobby ring is the larger circle in the middle.
- The contacts exist only on the map. They are not rings and cannot be chosen: the lobby ring can.
- All circles are always visible. Lit = gold, dead = grey.
- While the player chooses, electricity jumps from circle to circle along the way: contact, middle, contact. It follows the choice at once. At rest there is no link inside the CPU.
- One jagged arc that changes shape about 10 times a second is enough. Flashes off: a still, soft line.

## Do not film the real hub from above: it cannot work
- `NeonGrid` blocks fade out between 110 and 340 u from the camera, the hub has fog, and the Aether world hangs at y = 60 over the lobby.
- Lines made for a camera at 10 u are thinner than a pixel from there.

## Build a small map
- A flat model made by a builder from `HubLayout.asset` (real positions, sizes and colors), far below the hub, out of sight: outline of each chip with legs, main blocks, bridges, faint circuit traces around, the network traces, one small ring per travel ring.
- One or two meshes, one unlit shader, no collider. States are a few floats: world lit or dark, trace live or dead.
- The rings on the map come from the `HubRing` objects of the scene: a new ring appears by itself. Its trace has 45 degree bends and goes to its contact on the CPU.
- While the map is open the camera draws only the map. It must cost less than the normal hub view: give the numbers.
- A closed world: dark outline, grey contact, cannot be chosen. No text except the two keys at the bottom (same style as the level list): the world names will change.
- Secret portals, diamonds and race vortexes are NOT on the map. North is up, always. No camera turn, no shake.
- The menu is off while the map is open (as `LevelSelectTerminal` does). The music goes on.
- `GameSettings.Flashes` off: soft fades, no flicker, no bright flash.
- Anything that interrupts it (scene change, script disabled) gives the ball, the camera and the controls back: the ball ends on solid floor, at the ring it came in or, once the current has left, at the other one.
- Focus lost or gamepad unplugged: the usual auto-pause opens over the map. Resume goes back to the map, with the same choice.
- The press that closes a menu, or that jumped into the ring, must not also choose a destination.

## Files you may touch
- New: `Assets/Scripts/Hub/HubMap.cs`, `Editor/HubMapBuilder.cs`, its shader, materials, meshes and prefab, and what its two key hints need.
- Edit: `HubRing.cs`, `HubRingBuilder.cs`, `HubRing.prefab`, the ring shaders, `HUB.unity` through the builder. `AutoPause.cs`: only if the pause over the map needs it.
- `HubVoidFade.cs`, `CC_ELEMENTO.cs`, `RespawnManager.cs`, `HubLayout.asset`: read only. If one must change, stop and ask.

## Done when
1. New save, from the lobby: straight to the shop, no choice. Fire won: choice between two.
2. Test save with test rings in Earth, Air and Water (removed after): Fire to Water in one trip, every ring reachable with stick, d-pad and keyboard.
3. B gives the ball back at its own ring. Mashing A, B and the stick never blocks the game.
4. Auto-pause in the middle of the map, then resume. Flashes off.
5. Time of a trip measured. Pictures of the 4 moments. Frame time of the map against the hub.
6. Console: 0 new errors or warnings, 0 garbage per frame while the map waits.

---------------------------------------------------------------------------------------------------
# STEP R3: the race gives the ring, not an atom

## Decided
- [USER] Winning a hub race gives no story atom any more. Its reward is the travel ring. The story atoms of the races go to the secret portals: notes 11, 12, 28, 29, 30, one each. Those levels do not exist yet: only free the notes, place nothing.
- [USER] The 30 mini atoms become 30 electric charges, look A ION ORB: a ring, a white core, small moving arcs. Gold in every world. The blocks, walls and trail keep the world color.
- [USER] Race already won: the same ending, shorter, the spark goes into the ball and the ring only flashes.
- [USER] No atom over the sealed vortex any more, and nothing else that floats there. ONE lightning bolt, flat, drawn ON the seal itself, as large as its inner circle, easy to read from the play camera. Ring above, bolt on the seal: never a third icon in the picture. The race can still be replayed (BREACH).

## The charge
- One flat quad that faces the camera, one shader, one shared material, arcs in the shader. No script per charge, no Unity light. Keep the instancing and `_Light` of `HubRaceAtom.shader` (next 3 bright, later ones faint). Never thinner than about a pixel and a half. Flashes off: slow arcs.
- The big spark is the same drawing, larger, with more arcs. It is not an `Atom`: it saves no note.

## The end of the race
1. 30th charge: the clock stops, the best time is saved, the charges fly to the centre (the comets of today).
2. The big spark waits above the vortex with the light column of today, no time limit. Nothing above it: the ring is still hidden.
3. Touch: it goes through the ball and shoots up, and the ring is born at that place, about 0.5 s. [USER] Then the result card.
4. LEAVE: the vortex shuts, the bolt lights up on the seal, the ring is lit. The wake-up plays once, never twice.
5. Leaving before touching the spark: the race counts as won, the ring wakes up as in R1.

The hatch still half opens when the ball comes near. The bolt is part of the blades and opens with them: it does not rise.

## Words
- `ATOMS 12 / 30` becomes `CHARGES 12 / 30`. `ATOM SECURED` becomes `RING ONLINE`. The `ATOM` line of the card becomes `RING`: `OFFLINE` or `ONLINE`.
- `TrialCatalog.asset`: `Win the atom of the Fire race` becomes `Win the Fire race`. Its condition is the race won. Never lose a trial already done.

## What depends on the atom today
`HubRace.cs` (`RealAtom`, `Arm`, `DressRealAtom`, `AtomWord`, card texts, `Win`), `HubRacePortal.cs` (sealed when the atom is owned: becomes sealed when the race is won), `HubRaceBuilder.cs`, `HubRaceHud.cs`, `HubRaceCard.cs`, `HubRaceData.NoteNumber`, `NoteLibrary`, `Progress/Trials.cs`.
An old save that owns note 12 keeps it. An old save with a best time and no note 12 is now sealed, with its ring lit.

## Files you may touch
The files above, `Race_Fire.asset`, the prefabs in `Assets/Prefabs/Hub/Race/`, `TrialCatalog.asset`, `HubRing.cs`, `HUB.unity` through the builder. New: the charge shader and material. Do not delete the old atom shader, mesh or materials: list them as unused.

## Done when
1. Full race on a REAL new save, really won: the 5 steps in order, the hidden ring appears, no note given. Then one trip through the map from it. (R2 only simulated both.)
2. Race already won: shorter ending, best time updated, no second wake-up.
3. Leave before touching the spark, then Stop and Play: sealed, ring lit.
4. Lose on time, retry, die in the lava: same as before.
5. The charges can be told apart from the fire jets and the lava, from far too.
6. Trials, Archive and menu totals are right on a new save and on an old one that owns note 12.
7. Frame time against the old atoms. Console: 0 new errors or warnings.