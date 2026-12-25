# CURRENT_TASK: Hub race R4, the sealed hatch (Claude Code)

Mode: claude-code-build
One short session. Start only when R3 and the ghost core fix are committed. This goes into the shared race system: Earth, Air and Water will use it with their colour.
Written on Dec 25 2026 without seeing the race code (not on GitHub yet). If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`. Picture: `AI_CONTEXT/hub_refs/race_hatch_sealed.png` (left: at rest, right: ball near). It shows the idea, not the final quality.

Permission: the user allows changes ONLY to the files listed below (confirmed in the chat message that starts the task). All other AGENTS.md limits stay:
no Git writes, no packages, no Project/Quality/Build Settings, never delete or rename assets, never leave Play mode on.
Scenes, prefabs, materials and data are changed through the Unity Editor (`unity-pipeline` skill), never as text. `HUB.unity` is the only scene to edit.
Save only the assets you changed, one by one. A menu that opens a dialog blocks the CLI: ask the user.
NEVER run the GPU profiler and NEVER draw the play camera into a render texture. Every test loop waits a frame and stops after 90 s (a bot froze Unity in R3).

## Files you may touch
- Everything the race already created: `HubRace*.cs`, `HubRaceBuilder.cs`, the `HubRace*` shaders, `M_HubRace_*`, `Assets/ART/Meshes/Hub/HubRace_*`, `Assets/Prefabs/Hub/Race/`, `Race_Fire.asset`.
- New: one shader `Assets/ART/Shaders/Hub/HubRaceHatch.shader`, its materials `M_HubRace_Hatch*` and meshes.
- Edit, small: `SfxType` (append at the END) and the stand-ins in `Sfx.cs`, `HUB.unity`.
- Do NOT edit `CC_ELEMENTO`, `Atom.prefab`, any existing shader or shared material.

## Decisions (user, 2026-12-25)
- Once the atom of a race is owned, its portal in the normal hub looks SEALED, but the race stays replayable.
- Look = the hatch: a metal iris shut over the hole, with the atom as its lock. It opens when the ball comes near.
- The card's button is `SEAL` the first time and `BREACH` once the atom is owned. `CANCEL` does not change.

## 1. The hatch
- 8 curved metal blades that close like a camera iris, just above the floor and under the top of the rim. Dark metal, thin seams in the world colour, dim. A few rivets are enough detail.
- The broken blocks of the rim are now lined up in a clean, even ring: it looks repaired.
- In the middle a round lock plate with the atom on it: 3 orbits, 3 electrons and the nucleus, white, softly lit, still. It must read as an engraved sign, not as an atom to collect.
- No embers, no fire light on the floor. From far away: a dark closed disc with a small white sign.
- Visual only: no collider changes, the ball can roll over it.
- Colour comes from the world of the race. All sizes, colours and times in the Inspector.

## 2. The ball comes near (the same distance as the hole wakes up today)
- The lock lifts: the engraved atom rises about 1.7 u and turns slowly as a thin hologram. The blades turn and open to about half: the fire hole shows behind them, the seams light up.
- The ball goes away: everything goes back, the blades shut, the lock comes down. About 0.5 s each way. Coming and going many times in a row must never look broken.
- The card opens at the same distance as today, with `BREACH`, `ATOM` found and the best time.

## 3. BREACH
The blades are torn open in about 0.25 s, the hologram goes out, then the suck-in plays as today.

## 4. The sealing (the reward moment)
- The first LEAVE after winning the atom: the hole throws the ball out as today, then the ball stops being locked and the hatch shuts behind it: the rim blocks jump into line one after the
  other, the blades slam shut, the atom sign lights up from the nucleus outward, one ring of light in the world colour runs over the floor. About 1.2 s.
  The camera turns softly toward it if the player does nothing, and never fights the player's stick.
- Winning, then RETRY, then LEAVE: it still plays at that LEAVE.
- Every later LEAVE: throw, then a simple shut in 0.5 s.
- Hub loaded with the atom already owned: shut from the start, no animation.
- Atom not owned (also after LEAVE with a best time but no atom): the open hole of today, unchanged.
- A new game: the hole is open again.
- `GameSettings.Flashes` OFF: soft light, no flash.

## 5. Sounds
`RaceHatchShut`, `RaceHatchOpen`, `RaceBreach` at the end of `SfxType`, existing sounds as stand-ins. The half-open is quiet: it happens often.

## Done when
1. Screenshots: shut from near and from far, half open with the ball near, 4 moments of the sealing, the card with `BREACH`, and the open hole with an atom not owned.
2. Test with a save that does not own the atom: first win, LEAVE, sealing, away, back, BREACH, LEAVE. Then reload the hub.
3. Win, touch the atom, RETRY, LEAVE: the sealing plays. LEAVE without the atom: the hole stays open.
4. BREACH and the sealing cut by Stop Play or a scene change: nothing stuck.
5. The user's save is exactly as before the tests: take a snapshot of ALL race, note, atom, power and `HubOpen_*` keys first, compare at the end, and show the comparison.
6. Frame time within +1 ms, no new garbage per frame, Console 0 new errors or warnings. `git status`: only the files allowed here.