# BOSS_EYE_WALL_TASK: new look of OVERHEAT.SYS, the wall with the eye (Claude Code)

Mode: claude-code-build
TWO PHASES, one per session. The user confirms the phase in the chat. Do only that phase, report, stop.
This file replaces `CURRENT_TASK.md` for these sessions only (the shop task waits).
Written on Dec 29 2026 against `main` at `f12b86e`. The scripts and shaders of this pack were written in chat: the C# compiled against stand-ins, the shaders passed an HLSL compiler, a preview was drawn in a browser. They have NEVER run in Unity. If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`.
Pictures, in `AI_CONTEXT/refs/boss_eye/`: `goal.jpg` and `goal_motion.jpg` = the look to reach (user). `preview_calm.jpg`, `preview_frenzy.jpg`, `preview_finale.jpg` = what the code of this pack drew in a browser.

## The idea (user's decisions)
- Calm: a wall of dark red blocks with thin glowing edges, a long black slot, a white-hot pupil that watches the ball.
- Frenzy: the slot opens into a mouth with teeth, everything gets brighter. Opening = `HeatWave.Intensity` (zones), a little with `Surge`.
- Only the eye and the throat are films (Code-Visual). Blocks, frame, teeth, cubes are real 3D. Never send the whole boss through a film.
- **What you see is what kills.** Rows of blocks slide in and out, the eye section lunges too, and the ball dies exactly at the edge drawn at its height. NOT a straight line.
- Look B (jagged slabs) stays in the project: one dropdown (`HeatWaveLook > Active`) brings it back, with its own kill.

## How the pack works
- `HeatEyeWallMesh` makes one mesh of boxes once. Each corner carries the centre, size and kind of its box. `HeatBossWall.hlsl` places every box in the vertex shader. Kinds: 0 wall, 1 frame / lips, 2 tooth, 3 leaning block, 4 flying cube, 5 ends of the slot.
- `HeatEyeWall` sends a few numbers per frame to its own material copies (in edit mode: a MaterialPropertyBlock, so the material files stay clean).
- `HeatBossEye` = a black plate behind the hole, showing `CodeVisualPlayer.Picture` of two players. No film = a simple drawn eye.
- `BossDefeatFinale` measures the boss in `Start`. In `Awake`, `HeatEyeWall` gives it a box around the eye, so the open mouth is in the middle of the screen. Keep this.
- `BossDefeatFinale` writes property blocks (`_EdgeColor`, `_Tint`) and clears them. So nothing of ours may live in a property block in Play mode, and `CodeVisualPlayer.Surfaces` stays empty.
- Known gap: in the pack the kill of Look C is still the straight front. Phase 1, step 3 replaces it.

## Files you may touch
Code:
- `Assets/ART/Shaders/Boss/`: `HeatBossWall.shader`, `HeatBossWall.hlsl`, `HeatBossEye.shader`, `HeatBossEye.hlsl`
- `Assets/Scripts/Level/Hazards/`: `HeatEyeWall.cs`, `HeatEyeWallMesh.cs`, `HeatWaveLook.cs`, new `HeatWaveEdge.cs`
- `Assets/Scripts/Level/Hazards/HeatWave.cs`: ONLY the type of the field `Profile`
- `Assets/Scripts/Level/Hazards/HeatWaveShardWall.cs`: ONLY its base class and the `override`
- `Assets/Scripts/Level/Builders/ElementoHeatWaveBuilder.cs`: only Look C, and the wiring of the edge for Look B

Assets, through the Unity Editor (`unity-pipeline`, `eval` allowed), never as text:
- `Assets/Prefabs/LEVEL/Hazards/HeatWave.prefab` (used by `W1_L16`, `FIRE_BOSS` and both boss templates: they all change, this is expected)
- new `Assets/ART/Materials/Level/M_HeatBoss_Blocks.mat` and `M_HeatBoss_Eye.mat`
- new films `Assets/Cinematics/CodeVisual/BOSS_EYE_CALM/` and `BOSS_EYE_FRENZY/`

Off limits: every scene (open and play them, never save them), the speed design of the boss (`SpeedZones`, `CatchUp...`, `StartDelay`, `RestartGap`, `EndX`), `BossDefeatFinale.cs`, `CodeVisualPlayer.cs` and the Code-Visual window, NeonGrid and all existing materials, volumes, `Player.prefab`, shop files. No Git writes, no packages, no Project / Quality / Build Settings, no build. If one of these blocks you, stop and report.

## Rules
1. A value that can be tuned in the Inspector is tuned there, not in code. New values get a `[Header]` and a `[Tooltip]` in plain English.
2. A menu or a window that opens a dialog blocks the CLI. NEVER call it yourself: ask the user to click it, and wait. This is the case for `Heat Wave: Build Look C`, and for Import and Bake in `Elemento > Cinematics > Code-Visual Studio`.
3. Never run the GPU profiler. Never draw the play camera into a render texture. Screenshots = the Game view at 1920x1080, saved in `Recordings/BOSS_EYE/`.
4. Every test loop waits a frame and stops after 90 s. Never leave Play mode on. If a Play test writes to the save, copy the `SaveFile.Folder` folder first and put it back.
5. 0 allocation per frame in `Update` and `LateUpdate`. Property ids cached. Must also work in a Web build (WebGL2: no geometry shader, no compute, no structured buffer).

## PHASE 1: it runs, and it kills where it is drawn
1. `git status`. Only the files of this pack may be new or changed. Anything else: stop and ask.
2. Compile: 0 errors, 0 new warnings, both shaders without error. Fix errors in the allowed files only.
3. **The kill edge**
   a. New `HeatWaveEdge.cs`: `public abstract class HeatWaveEdge : MonoBehaviour` with `public abstract float ForwardOffsetAt(float yLow, float yHigh);`. `HeatWaveShardWall` and `HeatEyeWall` inherit from it. `HeatWave.Profile` becomes a `HeatWaveEdge`. Check in the prefab that the old link to the ShardWall is still there.
   b. `HeatWaveLook.Apply()` also sets `Wave.Profile`: the ShardWall for B, the EyeWall for C, empty for A (add `EdgeB` and `EdgeC`, wired by the builder. `EdgeB` empty in an old prefab: find it in `LookB`).
   c. Rows: the front of the wall becomes a band of rows, fixed in the world. Row height 2, so `PieceHeight` must stay a multiple of it. Each row is made of 1 to 3 blocks side by side, long enough that no hole shows behind them when the row is fully out or fully back. The wall behind them does not slide.
   d. Movement: the same as Look B, so the difficulty does not change. Read the values on the ShardWall of the prefab (on Dec 29: `JagDepth` 4, `Step` 1, `JagSpeed` 0.9, `JagScale` 0.8, frenzy depth +0.75, frenzy speed +1.5). Offset 0 = at the HeatWave position, negative = behind. It is NEVER positive.
   e. The eye section (frame, both ends, lips, teeth, plate and films) moves as ONE piece with one offset, same range and same steps. It should read as a lunge: a short pull back, then a bite forward. Zero offset during the finale.
   f. One source of truth: `HeatEyeWall` computes the offsets in `Update` (it runs at -50, before `HeatWave`), keeps them in an array, sends THAT array to the shader and answers `ForwardOffsetAt` from it. If a step is smoothed on screen, the kill uses the smoothed value.
   g. `ForwardOffsetAt`: inside the height of the eye section (its real opening at the front now, frame included) = the eye offset. Elsewhere = the row. If the ball touches several, the most forward one wins. An open mouth kills at the line of its front, the ball never flies into it.
   h. The turning and the small movements of the front blocks may not move the visible front more than 0.2 away from the kill. Leaning blocks and flying cubes stay harmless, behind the ball in depth, and darker.
   i. In the Scene view, when the EyeWall is selected, draw the real kill edge as a line, in Play mode too.
4. Open the HeatWave prefab, select its root, then STOP: ask the user to click `GameObject > Elemento > Hazards > Heat Wave: Build Look C (eye wall)`. Check: no empty slot, no missing script, no pink. Save the prefab.
5. Play tests in `W1_L16` (do not save the scene):
   - Measure the kill, not by eye: put the ball in front of the wave at 5 different heights, calm and frenzy, on a row and on the eye. Log the X where it dies, the drawn edge at that height (from the array and the block sizes) and the difference. Goal: 0.2 or less everywhere. Check it also on a screenshot with the line of 3i.
   - Same measure with Look B: exactly as before the task.
   - The eye follows a ball that jumps and falls. No gap in the wall above or below at any height of the level (Y 0 to 77) and at the closest and widest camera zoom.
   - Die and respawn 5 times, from low and high places: the eye is at the right height at once, nothing stuck.
   - The mouth opens in the zones with Intensity and closes after. The blocks he eats still dissolve in front of him (`MeltOffsetC` 12).
   - Play the end of the boss once: hidden during the reveal, then the open mouth in the middle of the screen.
6. Report with screenshots: calm, frenzy, the edge with its line, the finale. Then stop.

## PHASE 2: the films and the look (the user judges)
1. Films. The sources are ready in `CinematicSources`: `BOSS_EYE_CALM.ascii.json`, `BOSS_EYE_FRENZY.ascii.json`, `Eye_Calm_Loop.mp4`, `Eye_Frenzy_Loop.mp4`. They are the user's export (`CINE_EYE_FRENZY_LOOP`), split in two films, with the example text removed and the glitch ramp on both. STOP: ask the user to import the two .json (`Import`, never the old combined file) and to press Bake on each, with 24 pictures per second and 240 columns kept. Then put them in `Calm Film` and `Frenzy Film` of the EyeWall, in the prefab.
2. Check the loops: no jump and no black picture at the end of a loop, no visible border of the picture, the pupil of the film exactly where `Calm Pupil Spot` says, the core where `Frenzy Core Spot` says. Correct the spots in the Inspector.
3. **240 or 72 columns.** One bake is enough: only `Columns` of the shot changes. Same place, same camera, screenshots of both, calm and frenzy, at the usual zoom of `W1_L16`, plus a crop at 100 %. Watch it moving: fine characters may shimmer. If they do, try another `Picture Size` on the players before judging. Show them, say which you would keep and why, then WAIT for the user's choice.
4. The look. Same framing as `goal.jpg`. Make a list of the differences, the biggest first, and show it with your screenshots BEFORE changing anything. Wait for the user's choice. Look at these first:
   - Thin sharp edges, nearly black faces, only some blocks hot. The glow never washes out the shapes, also with the game's own Bloom.
   - Calm: the light of the eye falls on the blocks around the slot. The slot reads as deep and black.
   - Frenzy: clearly brighter, the teeth read well, the fire is not a white blob, the ball stays easy to see.
   - The harmless cubes and leaning blocks never look like something that kills.
   - Already seen, `goal.jpg` against `preview_calm.jpg`: the goal has many more flying cubes, bigger and spread over the whole height, more broken blocks at the front, thinner and softer edges, and thin smoke along the top and bottom of the slot.
   At most 3 rounds in the session. Materials and Inspector first, code only if they cannot do it.
5. The finale with the films: rise, loom, lunge, death. Films still play, the colour drain works, nothing white or pink.
6. `GameSettings.Flashes` off: no strong flicker from the films or the lunge.
7. Cost, same view of `W1_L16`, Look B then Look C: frame time (log `Time.unscaledDeltaTime`), batches, garbage per frame. The film that is not visible must be paused. Goal: not slower than Look B by more than 0.5 ms, 0 garbage. Not reached: say what costs, do not cut the look alone.
8. Open `FIRE_BOSS` and `LEVEL_TEMPLATE_BOSS`: the boss shows the new look, no error. Do not save them.

## Done when
Every point of the phase is checked, 0 new errors or warnings, Play mode off, the save as before, and `git status` lists only allowed files.

## Report
AGENTS.md format. For each point: tested in Play mode, only read, or not tested. In phase 1, include the table of the measured kill.
