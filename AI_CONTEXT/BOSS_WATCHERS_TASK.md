# BOSS_WATCHERS_TASK: eyes in the shard wall of OVERHEAT.SYS (Claude Code)

Mode: claude-code-build
ONE PHASE, called WATCHERS, one session. The user confirms it in the chat.
This file replaces `CURRENT_TASK.md` for this session only (the shop task waits). It also replaces `BOSS_EYE_WALL_TASK.md`, if you see it anywhere: that design was tried and dropped. Do not use its files.
Written on Dec 29 2026 against `main` at `95c7cc7`. The script and shaders of this pack were written in chat: the C# compiled against stand-ins, the shaders passed an HLSL compiler, the look was drawn in a browser with similar code. They have NEVER run in Unity. If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`.
Pictures of the look to reach, approved by the user, in `AI_CONTEXT/refs/boss_watchers/`: `calm_far.jpg`, `frenzy_far.jpg`, `frenzy_near_1.jpg`, `frenzy_near_2.jpg`, `motion.jpg` (calm, then frenzy at the end).

## The idea (user's decisions)
- The user likes how the shard wall PLAYS. Its rows, movement, size and kill do not change at all. Only its look does.
- The body is dark: blocks with thin edges. The front of each row glows, with a thin bright line exactly where the ball dies. The kill must be easier to read than before.
- Calm: the eye of the row at the ball's height is open and looks at the ball. Change height: it closes, another opens. A few smaller eyes further back.
- Frenzy (`HeatWave.Intensity`): all the eyes near the ball open wide, the main one fills with fire, the wall heats up. There is NO mouth.
- The first look of the boss (Look A: `Mouth`, `Body`) is not used any more. The user asked to delete it.

## Files you may touch
New, in this pack: `Assets/ART/Shaders/Boss/HeatBossRow.shader`, `HeatBossWatchers.shader`, `Assets/Scripts/Level/Hazards/HeatWaveWatchers.cs`.
Replaced by this pack: `Assets/Scripts/Level/Builders/ElementoHeatWaveBuilder.cs` (Look A and HeatWaveLook removed, menu `Add Watchers` added).
Comments only: `HeatWave.cs` (above `Profile` and `MeltFrontOffset`), `HeatWaveShardWall.cs` (the SETUP lines), `ElementoLevelTableBuilder.cs` (the line that names HeatWaveLook).
Assets, through the Unity Editor (`unity-pipeline`, `eval` allowed), never as text:
- `Assets/Prefabs/LEVEL/Hazards/HeatWave.prefab` (used by `W1_L16`, `FIRE_BOSS` and the boss templates: they all change, this is expected)
- new `M_HeatBoss_Row.mat`, `M_HeatBoss_Cube.mat`, `M_HeatBoss_Watchers.mat` in `Assets/ART/Materials/Level/`
- new films `Assets/Cinematics/CodeVisual/BOSS_EYE_CALM/` and `BOSS_EYE_FRENZY/`

**Deleting.** The user allows it for this list ONLY, as an exception to AGENTS.md:
- in `HeatWave.prefab`: the objects `Mouth` and `Body`, and the component `HeatWaveLook`
- `HeatWaveMouth.cs`, `HeatWaveLook.cs`
- the materials `M_HeatWave_Core`, `M_HeatWave_Tooth`, `M_HeatWave_Wall`, `M_HeatWave_Maw`, `M_HeatWave_Fang`, `M_HeatWave_Rim`, `M_HeatWave_Eye`
Before each deletion, search its GUID in all scenes, prefabs, materials and assets. Used anywhere else than in what is being deleted: keep it and report it.
Keep `M_HeatWave_Shard` (the way back to the old look). Do not delete the inactive object `Visual` of the prefab, nor any other old `M_HeatWave_...` material: list the ones nothing uses in the report.

Off limits: every scene (open and play them, never save them), every value of `HeatWave` and `HeatWaveShardWall` (speed zones, catch-up, jag, size...), `BossDefeatFinale.cs`, `CodeVisualPlayer.cs` and the Code-Visual window, NeonGrid and all other existing materials, volumes, `Player.prefab`, shop files. No Git writes, no packages, no Project / Quality / Build Settings, no build. If one of these blocks you, stop and report.

## Rules
1. A value that can be tuned in the Inspector is tuned there, not in code. New values get a `[Header]` and a `[Tooltip]` in plain English.
2. A menu or a window that opens a dialog blocks the CLI. NEVER call it yourself: ask the user to click it, and wait.
3. Never run the GPU profiler. Never draw the play camera into a render texture. Screenshots = the Game view at 1920x1080, in `Recordings/BOSS_WATCHERS/`.
4. Every test loop waits a frame and stops after 90 s. Never leave Play mode on. Before Play tests, copy the `SaveFile.Folder` folder, put it back at the end and compare.
5. 0 allocation per frame. Must also work in a Web build (WebGL2).
6. If the open scene has unsaved changes, they are the user's: ask, never discard.
7. Nothing of ours in a MaterialPropertyBlock: `BossDefeatFinale` writes and clears them. The moving values are global shader values.

## Steps
1. `git status`. Only the files of this pack may be new or changed. Anything else (above all `HeatEyeWall`, `HeatWaveEdge`, `HeatBossWall`): stop and ask.
2. Compile: 0 errors, 0 new warnings, both shaders without error, desktop and WebGL2.
3. BEFORE changing the prefab, measure the boss as he is: in `W1_L16`, put the ball in front of the wave at 5 heights, calm and frenzy, and log where it dies compared with `FrontX + ForwardOffsetAt`. Also a screenshot, frame time, batches and garbage from one fixed view.
4. Delete Look A: first in the prefab, then the scripts and materials of the list. Check that `Melt Front Offset` of the HeatWave is still 12 and `Profile` is still the ShardWall. Update the comments. Compile again.
5. Open the prefab with its root selected, then STOP: ask the user to click `GameObject > Elemento > Hazards > Heat Wave: Add Watchers (eyes)`. Check: no empty slot, no missing script, no pink, 40 rows and 24 cubes with their new materials. Save the prefab.
6. Films. The sources are in `CinematicSources`: `BOSS_EYE_CALM.ascii.json`, `BOSS_EYE_FRENZY.ascii.json` and their two .mp4. STOP: ask the user to import the two .json in `Elemento > Cinematics > Code-Visual Studio` and to Bake each one (24 pictures per second, 240 columns kept). Put them in `Calm Film` and `Frenzy Film` of `Watchers`, in the prefab.
   Check the loops (no jump, no black picture) and that the pupil sits where `Calm Spot` and `Frenzy Spot` of `M_HeatBoss_Watchers` say.
7. Play tests in `W1_L16` (do not save it):
   - Same kill measures as step 3: identical. The bright line on the SCREEN: at 3 camera distances (32, 40, 90), project the ball's edge and the kill X at the ball's depth to the screen, and compare with where the line is really drawn. 3 pixels or less.
   - Main eye: it opens in the right row, no flicker when the ball rolls between two rows, no eye floating outside a row, no eye left open after a respawn. The pupil looks at the ball.
   - Frenzy near the ball in the zones with Intensity, also with the close camera. If the ball's row is far back, the eyes above and below are still on screen. Tune `Main Distance` and `Frenzy Rows` if not.
   - The eyes are drawn over everything (ZTest Always). If one shows through a foreground prop, a platform or the UI, use the normal depth test and move them forward just enough, but keep the front line visible.
   - The rows are solid now, before they were see-through. Check that nothing useful is hidden and that the ball is always visible.
   - The harmless cubes look less dangerous than the front.
   - The ceremony: when the arena goes dark (`CeremonyDarkness`), the boss must not stay bright alone. NeonGrid follows `_ElementoDark`, these shaders do not yet: add it simply if needed.
   - The finale once: hidden in the reveal, rise, loom, lunge, death. The main eye is in the middle of the screen and on fire, the blocks do not flicker while the boss changes size, the colour drain reaches the rows. If the eyes should drain too, say it, do not change `BossDefeatFinale`.
   - `GameSettings.Flashes` off: no strong flicker.
   - Cost, same fixed view as step 3. Goal: at most +0.5 ms, 0 garbage. The frenzy film is paused when calm.
8. The look. Same framing as the pictures. Show the user your screenshots (calm and frenzy, far and near) with the list of differences, the biggest first, AND the same calm view with `Columns` of the films at 240 and at 72. Then STOP and wait: the user chooses the changes and the columns. At most 3 rounds, materials and Inspector first.
9. Open `FIRE_BOSS` and `LEVEL_TEMPLATE_BOSS`: the new look is there, no error, no missing script. Do not save them.

## Done when
Every point is checked, 0 new errors or warnings, Play mode off, the save as before, and `git status` lists only allowed files (say so if a prefab outside the list was rewritten by Unity).

## Report
AGENTS.md format. For each point: tested in Play mode, only read, or not tested. Include the kill table before / after, and the list of old materials nothing uses.
