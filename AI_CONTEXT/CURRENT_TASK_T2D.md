# Current task (fill in, 9 lines max)

Goal: Tutorial step T2d "INTRO + MUSIC" (Claude Code). Start a fresh session. Build TUTORIAL_BRIEF 5.4 (logo video -> real cube on the same pixels -> orbit + dolly zoom -> the ball shatters it, white shards stay on the floor -> gameplay camera) and 5.7 (the user's `ElementoMusicEngine`: per-layer hit events, `MusicFlash`, flow from progress, climax, carry into the hub). Then write `AI_CONTEXT/CURRENT_TASK_T3.md` (dressing + place `HubFadeIn_White` in HUB).
Why: the first 15 seconds must make the player think "that logo is an object in this world, and I break it"; then the music makes the dark machine feel alive.
Mode: build
Files you may touch: `Assets/Scripts/Flow/IntroSequence.cs`, `Assets/Scripts/Flow/Tutorial/**`, `Assets/Scripts/Audio/**`, `Assets/Scripts/Flow/PowerUnlockCeremony.cs` (one new event only), new files in `Assets/ART/Shaders/Tutorial/`, `Assets/ART/Materials/Tutorial/`, `Assets/Prefabs/Tutorial/`, `Assets/Audio/MusicTracks/00_Tutorial_And_Hub/00_Tutorial_The_Void_64bpm.asset` (layer ticks and orders only), `W0_Tutorial.unity`, `AI_CONTEXT/TUTORIAL_PLAN.md`, new `AI_CONTEXT/CURRENT_TASK_T3.md`
Files you must not touch: `CC_ELEMENTO.cs`, `DestructibleObject.cs`, `HUB.unity`, other level scenes (`W1_L04` and `Old_Tutorial` also use `IntroSequence`: keep its defaults working), existing prefabs, the hub track asset, Volume profiles, Project Settings
Exact values: the "Facts" list below, and TUTORIAL_BRIEF 5.4 and 5.7
Done when: overlay screenshot with the cube edges within 2 px of the last video frame at 1920x1080; the whole intro plays and can be skipped; shards stay; ticks enter at X 44, notes at X 110, gold at the base gate, everything at the climax; rim ticks and notes make flash points; the music goes into the hub without a cut; 0 GC alloc per frame and on the audio thread; Console 0/0; `CURRENT_TASK_T3.md` written
Docs to read: AI_CONTEXT/TUTORIAL_BRIEF.md, AI_CONTEXT/TUTORIAL_PLAN.md (sections T2a, T2c, T2b), AI_CONTEXT/CODING_RULES.md
Report: standard format from AGENTS.md; stop after T2d

## Facts (checked 2026-12-13, do not search for them again)

**Intro**
- `Assets/Video/INTRO_LOGO.mp4`: 1920 x 1080, 29.97 fps, 211 frames, 7.04 s, 1 audio track. Match the LAST frame.
- `W0_Tutorial` has no `IntroSequence` yet. Pad: X -10..14, top Y -58.5. `Player` starts at (0, -57.5, 0), look = `M_Ball_BrokenAether`. `StartPortal` visuals are off.
- `IntroSequence` fields: `Player`, `IntroCamera`, `Pivot`, `IntroCube` (DestructibleObject), `LandingPoint`, `GroundY`, `CubeTopY`, `IntroVideo`, `CubeHold` 2.5, `PostImpactHold` 1, `BlendTime` 0, `SkyDropHeight` 22, `DropSpeed` 32, `Distance` 32, `CameraYaw` 0, `CameraPitch` 4. The camera never moves today: the orbit and dolly zoom are new, and must be off by default.
- Read in the code, not tested: `Run()` calls `IntroVideo.Play()` and then waits `while (isPlaying)`. A video that is not prepared yet is not "playing", so the wait can end at once. Call `Prepare()` first and wait for `isPrepared`, then for the end of the clip.
- The intro plays once per Play session (`s_Played`).
- Cinemachine camera: position (0, -53.27, -31.92), rotation (4, 0, 0), FOV 28.08, distance 32. The `Player Camera` is PHYSICAL (sensor 21.95 x 16, gate fit Horizontal): half width seen = tan(FOV / 2) x 1.3715 x distance, half height = half width / aspect. Use this for the pixel match.
- Isometric start: yaw 45, pitch 35.264. Cube and shards need their own shader (or `_LightGroup` geometry stays black): the tutorial darkness only acts on `NeonGrid`.
- The drawn ball is 0.5 lower than the controller thinks (see the plan, T2b, "Problem found"). Ask the user if it was fixed before tuning the impact height.
- `ShellShatter.cs` + `ShellShatter.shader` already cut a mesh into pieces with straight edges and move them in one draw call. The intro shards must settle on the floor and stay, so the movement needs a floor; the cutting can be reused.

**Music**
- No scene or prefab has an `ElementoMusicEngine` yet, HUB included. `LevelCore/Music` (AudioSource + `MusicVolume`, no clip) is another object: leave it alone.
- Tutorial track, layer index: 0 and 1 hum (`StartActive` 1), 2 ticks (now 1 -> set 0, `UnlockOrder` 1), 3 notes (now 1 -> set 0, order 2), 4 gold (0, order is 0 -> set 3). As it is today, `UnlockNextLayer()` would play the gold first.
- Engine calls: `LoadTrack(track, resetClock)`, `UnlockNextLayer()`, `UnlockAllLayersImmediate()`, `OverrideFlowManually`, `ManualFlowSlider`, `MasterVolume`, event `OnBeat(bar, beat)`.
- Hit counters: copy the kick pattern of `ElementoSynthDsp` (`_kickPulseCounter`, `Interlocked.Increment` in `TriggerDrumEvent`, read by `ConsumeKickPulses()`). Note events are started in `TriggerEventsInRange`.
- Found in the engine: a duplicate destroys its whole GameObject (`Awake`); a destroyed duplicate also resets `_BeatPulse`; the menu option MUSIC (`GameSettings.Music`) is ignored; `LoadTrack` creates garbage (call it while the screen is white); after a scene change `PlayerTransform` is lost.
- Triggers: X 44 -> `UnlockNextLayer()`; X 110 -> again; `ElementGate_Base` > `OnPowerGiven` -> again (the list already has `TutorialLightDirector.BaseGateCrossed`).
- Climax: `PowerUnlockCeremony.OnClimax` (already has `TutorialLightDirector.Climax`) -> `UnlockAllLayersImmediate()` and flow 1. There is no event at the START of the ceremony: add one (`OnCeremonyStart`) if the swell must begin with the rise.
- Seconds from the trigger: charge 2.0, break 4.8, title move 10.2, white 14.9 to 15.4, HUB loads 15.7.
- Flow: `TutorialLightDirector.WorldLight` is 0 to about 0.13 before the climax, then 1. Too small to drive the filter directly: use the ball's X (0.15 at X 14 -> 1.0 at X 346).
- Flashes: `TutorialLightDirector.Flash(position, radius, strength, seconds)`, 8 at a time, no garbage.
