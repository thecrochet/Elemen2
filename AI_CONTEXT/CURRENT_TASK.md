# CURRENT_TASK: Hub race polish R3, after the user's playtest (Claude Code)

Mode: claude-code-build
One session. Start only when R1 and R2 are committed. Everything here goes into the shared race system: Earth, Air and Water will use it too.
Written on Dec 25 2026 without seeing the R1 / R2 code (not on GitHub yet). If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, the section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`.

Permission: the user allows changes ONLY to the files listed below (confirmed in the chat message that starts the task). All other AGENTS.md limits stay:
no Git writes, no packages, no Project/Quality/Build Settings, never delete or rename assets, never leave Play mode on.
Scenes, prefabs, materials and data are changed through the Unity Editor (`unity-pipeline` skill), never as text. `HUB.unity` is the only scene to edit.
Save only the assets you changed, one by one: never "save all assets" (it changed `FX_HazardHit.prefab` in R2). A menu that opens a dialog blocks the CLI: ask the user.
NEVER run the GPU profiler and NEVER draw the play camera into a render texture. Screenshots = Game view, 1920x1080.

## Files you may touch
- Everything R1 and R2 created: `HubRace*.cs`, `HubRaceBuilder.cs`, the `HubRace*` shaders, `M_HubRace_*`, the meshes in `Assets/ART/Meshes/Hub/`, `Assets/Prefabs/Hub/Race/`, `Race_Fire.asset`.
- New: one shader `Assets/ART/Shaders/Hub/HubRaceHole.shader`, its material and mesh, one fire jet variant in `Assets/Prefabs/Hub/Race/`.
- Edit, small: `HubLightDirector.cs`, `HubSocketGlow.cs` (only the race dim), `SfxType` (append at the END), `HUB.unity`.
- Do NOT edit: `CC_ELEMENTO`, `FireJet.cs`, `FireJet.prefab`, `Atom.prefab`, the input actions, any existing shader or shared material. Levels do not change.

## 1. The real atom is bigger
A bit bigger than the ball: about 1.4 u across (the ball is 1 u). Its trigger and its ghost follow. One size field in the Inspector. The mini atoms stay as they are.

## 2. Fire jets that you can see
Today the nozzle is flush with the block. In the race it sticks out: a raised collar about 0.4 u high and 1.4 u wide around the nozzle, solid, hot metal look with a bright rim
that heats up during the warning. The flame starts at the top of the collar (`FlameStart`).
- Race only: a variant used by `Race_Fire`. The level jets keep the embedded look the user approved.
- The mini atom above it moves up by the same height. The ball can roll or hop around it, is never blocked on the block, and never gets thrown.

## 3. The guide follows the player's order
Any order is allowed, so the guide must never point at something already taken or send the player back to the lowest number.
- It continues from the LAST atom taken: the next missing atom forward on the trail, skipping the taken ones, and wrapping from 30 to 1.
- The next 3 missing atoms in that direction are the bright ones. The line and the arrows are bright from the last atom to the next missing one, even across taken atoms.
- Other parts that still lead to missing atoms stay faint. Parts with nothing left to take go out.
- At the start, before any atom: it points at atom 1. After the 30th: everything goes out, only the light column of the real atom stays.
Report how it worked before.

## 4. Darker
The user still finds the race not dark enough. Target: the platforms are thin faint outlines, and only what is close to the ball or to a lit atom shows its surface.
- Lower the race dim (start at 0.08 instead of 0.25) and dim the background props, the other worlds and the fog glow with it.
- Must stay easy to read: lava, fire jets, atoms, the guide, the borders, and the edge of the platform you are about to land on.
- One dim value in the Inspector with a clear tooltip, so the user can tune it. Give before / after screenshots from the same places.

## 5. The portal is a hole
Today it is a flat disc. It must look hollow: a real well in the floor.
- `HubRaceHole.shader`: a tunnel seen through the floor with parallax, so it goes DOWN when the camera moves around it. Fire spirals turn on its walls and flow into the dark, embers near the rim.
  No hole is cut in the floor and no collider changes. A thin raised rim of broken blocks around it, visual only.
- Idle: breathes slowly. The ball comes near (about 8 u): it opens wider, turns faster, and pulls the embers in.

## 6. Sucked in (after SEAL)
Controls locked, no cut, about 1.3 s:
1. The rim stretches toward the ball and the picture leans in. The ball is pulled to the edge.
2. It goes around the hole one and a half turns, faster and faster, lower and lower, stretched along its path and shrinking.
3. It drops in. The hole closes behind it like an iris: circle, thin eye shape, bright line, gone. The closing flash IS the dip to dark.
The ball is moved by the script and must not fight the controller (see how `LevelExitSequence` and `HubVoidFade` do it).

## 7. The arrival
The camera is already on the ground of the dark hub, low, a few units from the start spot, looking up.
1. A small hole opens in the sky above. The ball comes out as a bright streak.
2. The start spot pulls it down: rings of light on the floor close toward the centre, and the ball is sucked straight to it, right past the camera, which follows it down.
3. Impact: a flat shockwave runs over the floor to the borders. As it passes, the trail lights up, then the borders show for a moment. The player sees the whole race.
4. The camera slides behind the ball, facing atom 1. Controls come back. The clock still waits for the first input.
About 2.2 s in total. No strong shake.

- Full length the first time in each play session, about half as long after that. RETRY skips all of it, as today.
- LEAVE: the hole opens again and throws the ball out softly beside it, about 0.6 s.
- `GameSettings.Flashes` OFF: soft fades instead of the closing flash and the shockwave flash.
- All times in the Inspector. Any interruption (scene change, Stop Play, disabled object) gives back controls, camera, ball size and time scale: use the existing `Cleanup()`.
- Sounds: `RaceSuck` and `RaceLand` at the end of `SfxType`, existing sounds as stand-ins.

## 8. The run button after a death (check, the user is fixing the setting)
The user holds Run, dies, comes back, and the ball no longer runs until Run is pressed again. Cause found by reading: `Sprint` has no Initial State Check, so when a script switches the
actions off and on (`HubVoidFade`, `HubUnlockDirector`, probably `HubRace`), a button that stayed held reads as not pressed. The user ticks Initial State Check on `Sprint`.
- Check that it is ticked in `InputSystem_Player.inputactions`. If not, stop and ask the user: do not edit it.
- List every moment where `HubRace` switches actions off. A lava death must not do it at all.
- Test with Run held the whole time: lava death, RETRY, pause and RESUME, the atom shot, a fall in the void of the normal hub. The ball runs at 16 u/s each time without pressing again.
- A Jump held through any of these must still NOT make the ball jump.

## Done when
1. Screenshots: the bigger atom beside the ball, a jet off / warning / on, the darker race from 4 places, the hole from 3 angles, 4 moments of the suck-in, 4 of the arrival.
2. Guide test: take 15 first, then 3, then 16. Say what was bright each time.
3. The run tests of section 8, with the speeds.
4. Enter, leave, enter, RETRY 3 times, Stop Play in the middle of the suck-in and of the arrival: nothing stuck.
5. Flashes OFF run. Frame time within +1 ms of the normal hub. No new garbage per frame. Console 0 new errors or warnings.
6. `git status`: only the files allowed here.