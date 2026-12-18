# CURRENT_TASK — POLISH1: seamless video intro, no skip, small chunks, dark ball (build)

Mode: build
Docs to read: `AI_CONTEXT/TUTORIAL_PLAN.md` (only sections T2c, T2d, FIX5 point 4, CINE1), `CODING_RULES.md`
Files you may touch: see "Allowed files" below. Build Settings exception (named by this task): remove `Assets/Cinematics/INTRO.unity` from the scene list.

Agent: Claude Code. Scene: `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity`.
Add a "POLISH1" section with a tick checklist at the end of `TUTORIAL_PLAN.md` and keep it updated, so a new session can resume.
Note: `TUTORIAL_BRIEF.md` 5.4 says the intro "allows skipping": this task overrides it (no skip).

## Rules
- No git writes. Do not edit `ProjectSettings/` or `Packages/`, except the scene list in `ProjectSettings/EditorBuildSettings.asset`.
- Before running any builder/editor script that creates or changes assets or scenes, list what it will create/change and WAIT for the user's OK.
- Prefer Inspector values. Every new number goes in the Inspector with a tooltip.
- 0 GC per frame from new code. Flashes OFF must still be safe.
- Agent tools go in `AgentScripts/` (ignored by git).

## Allowed files
`Assets/Scripts/Flow/IntroSequence.cs`, `Assets/Scripts/Flow/Tutorial/IntroCube.cs` (and any file of the intro), `IntroCube.shader`, `Ball_Broken.shader`, `M_Ball_BrokenAether.mat`, `M_Ball_BrokenSpark.mat`, `Assets/Scenes/Boot.unity`, `Boot.cs`, `W0_Tutorial.unity`, the video's import settings and render texture, `EditorBuildSettings.asset` (scene list only), `TUTORIAL_PLAN.md`.

## 1. Video intro, no cut, no black frame
The user will (or did) untick Player Settings > Splash Image > Show Splash Screen and replace `INTRO_LOGO.mp4` with a new H.264 Baseline copy (same name, same GUID). The video is 1920x1080, 29.97 fps, 7.0 s: black, "MADE WITH Unity" builds in, then it zooms to the Unity cube alone, centred, and HOLDS it still to the end.

Goal: Boot → W0_Tutorial → the video plays → on its held last frame our cube replaces it on the exact same pixels → orbit / dolly → the ball breaks the cube. **No visible cut, no black or coloured flash frame anywhere** (pure black before the video's first frame is fine because the video itself starts black).
- Use the T2d video path of `IntroSequence` again (it was switched off in CINE1): `Intro/IntroVideo` on, `IntroVideo` / `VideoGroup` / `VideoImage` filled, `MatchSplash` off. Keep everything CINE1 added that still helps (black camera background, no bloom during the logo, fade steps capped at 1/30 s) and keep the CINE1 cube height (`FloorBelow` 4.5) and the break.
- The video must be prepared (first frame decoded) before anything is shown; the screen stays black until then. Boot's camera is black too; check there is no non-black frame between Boot and the first video frame.
- Recalibrate the cube to the video's LAST frame (T2d measured 640 px different at 1080p; do at least as well) and re-check after the CINE1 changes (cube now floats 4.5 u up).
- Resolution: render texture = 1920x1080 (or the screen size), bilinear, no mipmaps, no compression; the RawImage covers the screen 1:1. Find why it looks pixelated in Play mode: report whether it is the Game view scale or a real low resolution, and fix it if real. Video importer: no transcode that lowers quality.
- The video's audio: keep it as it was in T2d (report if it has sound).
- `Assets/Cinematics/INTRO.unity` (old separate scene, its `VideoSceneTransition` still loads the dead name `00_Tutorial`): take it OUT of the build list. Do not delete the file.

## 2. The intro cannot be skipped
No key or button may skip the intro or the cube break: everyone sees it in full. Add an Inspector toggle `AllowSkip` on `IntroSequence` (OFF in W0_Tutorial). Report what the "already seen" rule of T2d does today, and do not change it without asking.

## 3. Small chunks that fly further
Today the cube breaks into 26 big pieces that land and can be pushed (FIX5). Add a second set of SMALL chunks:
- Inspector: `SmallChunkCount` (start 60), `SmallSizeRange` (about 0.06–0.25 u), `SmallLaunchBoost` (they are lighter: faster, higher, wider spread), `SmallBounce` (1–2 small bounces before resting), `SmallPushBoost` (the ball kicks them further than the big ones).
- They land on the floor, stay, and can be pushed like the big pieces, never through the floor or off the pad's top surface unless pushed off its edge.
- Same technique as today (moved by the shader from one number + the small float texture for pushes), one or two draw calls, no colliders, no Rigidbody, nothing created after Awake.

## 4. Dark ball (tutorial only)
The two tutorial ball materials (`M_Ball_BrokenAether`, `M_Ball_BrokenSpark`) are too lit. Target (user's screenshot): same colour, but only the CONTOUR of the ball glows (a thin bright rim), and the centre is almost transparent, with the aether cracks faintly visible inside.
- First check whether the current `Ball_Broken` properties can already do it. If yes, only change the two materials and report the values.
- If not, add to `Ball_Broken.shader`: `RimPower`, `RimStrength`, `FillOpacity` (start about 0.08), `InnerCrackStrength`. The ball must stay readable against black and on the grey splash cube; keep the halo light of the ball unchanged.
- Do NOT change `M_Ball_BaseSpark` (gold ball after the ceremony) or any ball outside W0_Tutorial. Check the ceremony (charge, shell shatter) still looks right.

## Done when
- Screenshots in `Recordings/POLISH1/`: video first frame, video last frame vs. our cube (same pixels), mid-orbit, the break with small chunks in the air, chunks resting, chunks pushed, the dark ball on the pad and in the well.
- Frame-by-frame capture of Boot → video → cube swap in the Editor: list any frame that is not black/video/cube.
- Console 0/0, 0 GC from new code, SRP Batcher compatible.
- ONE build in `Builds/POLISH1/`, then STOP and give the user a short checklist (first launch with no save: watch for any cut or flash; can't skip; chunks; ball).
