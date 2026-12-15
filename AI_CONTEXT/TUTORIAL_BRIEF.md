# TUTORIAL BRIEF: 00 "The Void" (EKA-87)

Read this file only when `CURRENT_TASK.md` names a tutorial step. Progress lives in `AI_CONTEXT/TUTORIAL_PLAN.md`
(created in T1, ticked as you go). Written 2026-12-12 from the user's answers; the repo (branch ELEMENTO) was checked.

Scene: `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity` (NEW, from `LEVEL_TEMPLATE`).
Never touch `00_Tutorial.unity` or `Old_Tutorial.unity`: they stay as they are until the user deletes them.

## 1. The feeling
"You think this is a logo of a cube? No: it is the start of the game, the cube is in our world, and you break it."
Then a long, lonely walk in the dark inside a dead computer. Limbo / Journey mood. Tension rises with the music.
The player learns by instinct: no UI, no prompts unless they are clearly stuck. The ball is the only light.
The ending gives the player their first permanent power and lights the world up.

## 2. Hard rules for this level
- **Nobody can die.** No kill pits, no hazards. Every gap has a catch floor under it with a way back up.
  Keep `RespawnManager.KillY` far below everything (-80, under the deep cube pad) only as a safety net. Disable the template KillPits.
- **No UI at all, ever, in this scene** (user, repeated 2026-12-12): no timer, no stars, no attempt counter, no power cross/HUD,
  no finish panel, no debug overlay, no pause-menu toast. Only world-space objects: the 3 hesitation signs (world text) and the title card.
- **No powers except the run wall jump:** the player starts with nothing (Aether look). `LevelLoadout` in this scene allows NO element power,
  and must win over the developer's own save (T1 measured a double jump in the well because the dev save owns Air: with it, D5 -> tower top is skippable).
- **No checkpoint.**
- **Prompts** (jump, wall jump, running jump) appear only when the player waits a long time or fails several times
  at that spot. Otherwise the screen stays clean.
- Starting power: `Aether` (dark ball). The base gate turns it gold (Base Spark) **and gives the wall jump**.
  The celebration portal saves the wall jump forever (`ElectricitySave`).
- The player MUST be able to try (and fail) the wall-jump climb BEFORE reaching the base gate.
- Only ONE wall-jump section. Then a running-jump gap. Then the celebration.
- Performance first: 60+ FPS, zero allocations per frame, no idle particles (short bursts only), no static batching on props.

## 3. Beat map (user-approved; about 2-3 min for a first-time player)
| # | Beat | What happens | Light | Music |
|---|---|---|---|---|
| 0 | Logo | `INTRO_LOGO.mp4` plays: "Made with Unity", the text fades, only the cube mark stays in the middle | black | silence |
| 1 | The cube is real | Seamless swap: a 3D cube sits on the EXACT pixels of the mark. Hold, then the camera orbits around it while a dolly zoom brings it into the world. The camera settles into the side view. The dark ball falls from the sky and shatters the cube. White shards stay on the floor | ball halo only | hum starts |
| 2 | Rising from the guts | The cube pad is deep inside the machine. One long 45° slope climbs out of "les entrailles de la machine" (60 u up, about 8 s). The first half is a closed conduit (sloped ceiling), the second half opens: props appear in the background and the dim light grows as the ball climbs. No jump needed | very faint outlines + ball halo, rising with height | hum, ticks enter halfway up |
| 3 | A little parkour | A short flat top (first look at the void), then only 3 jumps: the first ledge (1.5 up), one 4 u gap, one 1.5 step | same | ticks, notes enter |
| 3b | The shaft | A second long 45° slope (30 u up) inside a closed shaft, with 2 narrow windows where background flashes show through | darker inside, flashes through the windows | filter keeps opening |
| 5 | The well | The path drops the ball into a 4 u wide, deep well: trapped. The player tries to climb (cannot yet). A faint gold glow leaks from a low tunnel at the bottom: the base gate in a small room. Cross it: the ball becomes the **broken spark** (5.8: broken, glitchy, half-electrified), gets the wall jump, a SUBTLE light boost. Go back and climb out | +0.10 world light | gold swell layer |
| 6 | The running jump | A flat run-up, then a 7.5 u gap: walking jump (6.1) fails, running jump (8.9) works. Catch floor below, way back up on the left | same | |
| 7 | **The celebration (the big moment)** | See 5.5: the ball rises, charges, the broken shell cracks and SHATTERS off like the cube did (callback), revealing the real gold Base Spark; a light wave runs out from the portal across the whole level and every prop powers on in order; the camera pulls back to show the whole machine you climbed, now lit cold white-cyan | wave from the portal, world light to 1 | everything swells, then hub lobby chords |
| 8 | Title and hub | The camera tilts up over the lit grid to the world-space title "EKA-87" (style: neon periodic-table frame, "87" in the corner). Hold, white flash, the hub fades in from white | | hub lobby stem carries over |

## 4. Layout (world units, ball 1x1x1, Z = 0). T1 builds this.
Y = top surface of a floor. Catch floors fill exactly the gap width (no overlap with the blocks beside them). Ground pieces use the TopLeft anchor (position = top-left corner). Read `CellSize` on
every `NeonBlock` before sizing; whole-number `Size` only. Reach (verified in `DESIGN.md`): jump 3.15 high, flat gap 6.1 walking / 8.9 running,
step-up without jumping 0.5 (`MaxStepHeight`), slopes up to 60° are walkable, wall jump +2.4 to 2.8 per hop in a 3-5 u shaft.

| Step | Piece | X from..to | Y | Purpose / check |
|---|---|---|---|---|
| A | Intro pad (deep in the machine) | -10..14 | -58.5 | unchanged (T1b) |
| B1 / B1c / B2 | Long slope, conduit ceiling, top floor | 14..110 | -58.5 -> +1.5 | unchanged (T1b) |
| C1 | **First ledge** | 110..150 | +3 | jump 1 (1.5 step up) |
| C2 | Gap 4 | 150..154 | catch floor +1.5 (exactly 150..154) | jump 2 |
| C3 | Floor | 154..180 | +3 | |
| D1 | Step up | 180..195 | +4.5 | jump 3 (1.5 step) |
| S2 | **Second slope (the shaft)** | 195..225 | +4.5 -> +34.5 | 45°, 30 u up, about 4.5 s, no jump |
| S2c | Shaft ceiling (sloped, parallel) | 195..225 | 6 u above S2 | closed tube, with 2 windows (3 u long gaps in the ceiling) around X 205 and X 216 |
| D5 | Floor | 225..250 | +34.5 | ends at the well edge |
| E1 | **Well** | inside 250..254 (4 wide) | floor +25.5 | left wall = D5's face (from +25.5 up to +34.5) |
| E2 | Hanging left wall | 249..250 | from +36.5 to +41.5 | the 2 u opening (+34.5..+36.5) lets the ball roll in |
| E3 | Right tower | 254..280 | solid up to top +38.5; left face from +27 up | top is 4 above D5: not jumpable |
| E4 | Crawl tunnel | 254..266 | floor +25.5, ceiling +27 | |
| E5 | Gate room | 266..276 | floor +25.5, ceiling +30 | `ElementGate_Base` at X 271, dead end at 276 |
| F1 | Run-up platform | 254..300 | +38.5 | |
| F2 | **Running gap 7.5** | 300..307.5 | catch floor +34.5 (302..307.5) | |
| F3 | Return step | 300..302 | top +36.5 | |
| G1 | Finale floor | 307.5..360 | +38.5 | flat |
| G2 | Celebration portal | 350 | +38.5 | ceremony trigger just before it |
| G3 | Title card anchor | 350, about +73.5, Z +20 | | |

Layout revised again 2026-12-13 (user): "2 jumps too many" (old D1 gap 5 and D4 gap 5 removed) and a second long slope through a shaft
after a little parkour. Everything from the old D5 on (well, gate room, run gap, finale) keeps the exact same shape: it moves -20 in X and +28.5 in Y.

**Lesson, not lock (accepted risks, log them in the plan):** a skilled player can wall-kick off the face of F3 from the catch floor and
reach G1 without the running jump. It skips nothing but the lesson. Same idea as the hub water barriers.

Camera zones (T1 places, values are a first guess, tune in Play mode): a Climb-style zone on B1 that frames upward (the ball low in the frame, the slope ahead visible); Wide on B2; Tight in the tunnel B5; Climb on the well E1..E3
(the full climb from -3 to +13 must stay on screen); Wide on G1..G2.
Signs: place `TutorialSIgn_Jump` (C1), a `TutorialSign` "wall jump" (E1) and `TutorialSign_Run` (F2), **inactive**. T2a makes them appear only on hesitation.

## 5. Systems (code: Claude Code, steps T2a and T2b)
Inspector first: before writing code, check if a field already does it. Every number below is an Inspector default, never a constant.

### 5.1 Wall jump from the base gate (T2a)
- Today `CC_ELEMENTO.OwnsElectricity()` is true only from the save or the cheat box; the base gate only changes the colour.
- Add a "run electricity" flag: an `ElementGate` Inspector toggle `Grants Wall Jump` (default OFF, so other levels keep their behaviour).
  Crossing a gate with it ON gives the wall jump for the current run. It resets with the checkpoint/start state like the gate's colour does.
- `CC_ELEMENTO`: `hasWallJump = OwnsElectricity() || runElectricity`. No other movement change. Controls stay tight.

### 5.2 Darkness and light (T2a)
- `NeonGrid.shader` gets the tutorial light model, OFF by default (a global left at 0 = the shader looks exactly as today in every other level):
  - terrain is drawn at `FaintOutline` of its brightness, rising to 1 with the world light. **User 2026-12-13: almost pitch black.** Defaults:
    `FaintOutline` about 0.015, props (group 1) 0 except inside flash points, world light starts at 0 and stays under 0.15 until the base gate,
    halo smaller and softer (about 2 / 5 u). The ball and the music flashes must be the only things the eye follows;
  - a **halo** around the ball (inner/outer radius, about 3 / 7 u) shows nearby geometry at full strength;
  - **flash points**: a small global array (8 points: position, radius, strength) briefly lights props and terrain around a point.
    This is how music bursts reveal props in the dark. Globals only, no MaterialPropertyBlock (keeps the SRP Batcher).
  - a per-material group value (terrain / prop) so props can stay darker than terrain. Set it on `M_BG_Wireframe_Master` and `M_BG_Deep_Master`
    only by adding the property with a default; the user agrees to this master change. Report the exact property name.
- `TutorialLightDirector` (scene object): world light = max(already reached, curve of the ball's progress: X, and on the slope its height) plus event steps
  (base gate +0.10, climax -> 1 over a few seconds). It never goes darker (no deaths, so nothing to undo). Climax tint: cold white-cyan (decided).
  Halo radius can grow after the base gate (the gold ball is brighter).
- Check `NeonShape`, the gate shader and the ball: gates and the ball must stay fully visible in the dark (they are the light).

### 5.3 Hesitation prompts (T2a)
- Sign text shows the **button of the device in use**: "Space" / "Shift" on keyboard, "A" / "RT" on gamepad (read the real bindings with the Input System,
  `InputAction.GetBindingDisplayString` for the active control scheme; swap live when the player changes device). Wall jump = Space / A on a wall.
- `HesitationHint` (scene object, uses the existing `TutorialSign`): shows its sign when the ball has been inside its zone for `WaitSeconds`
  (about 8 s) without reaching the pass trigger, OR after `FailCount` fails (about 2; a fail = touching a catch-floor trigger linked to it).
  Hides for good once the pass trigger is touched. No UI, world text only.
- **No UI** (section 2 list): find the existing toggles first (`LevelUI`, Neon HUD, `LevelManager`, `DebugOverlay`, `PlayerLab.ShowPanel`); add one only if none exists. Verify in Play mode with a screenshot: nothing on screen but the world.
- **Loadout:** set this scene's `LevelLoadout` to allow no element power and confirm it beats a save that owns Air/Fire/Earth/Water (test with the CC_ELEMENTO "Own all four" toggle on: still no double jump, dash, pound or flip).

### 5.4 Intro v2: logo to real cube (T2b)
- `Assets/Video/INTRO_LOGO.mp4` (in the project) plays first. Its last frame is the white cube mark, centred.
- The 3D cube must land on the **exact pixels** of the mark. The mark is an isometric drawing, so:
  - start with a perspective camera far away with a very narrow field of view (almost orthographic), on the isometric angle (yaw 45°, pitch about 35.26°);
  - the cube is built in Unity: white faces with the mark's dark cut lines (procedural mesh or a hand-written shader; no imported model);
  - an Editor-only "match overlay" shows the last video frame at 50 % over the Game view to line it up. Target: edges within 2 px at 1920x1080.
- Swap from the video to the 3D cube in one frame (or a 0.2 s crossfade if 1-2 px differ). Hold about 1.5 s.
- **Dolly zoom**: the camera orbits around the cube while it moves closer and widens its field of view, then blends into the gameplay camera (side view).
- The dark ball falls and shatters the cube. **White shards stay on the floor** (particles with floor collision and a very long lifetime, or small
  pieces that settle then freeze). Nothing pops out of existence.
- Reuse `IntroSequence` (it already holds the ball, drops it, shatters a `DestructibleObject`, and allows skipping). Do not edit `DestructibleObject.cs`.

### 5.5 Celebration v3: big and memorable, reusable for every power (T2b)
User 2026-12-13: "this is where you get the base skin for real". About 8-10 s. Extend `PowerUnlockCeremony` (keep every existing field working).
1. **Rise:** the ball glides to the portal centre and rises (exists). Music: everything swells.
2. **Charge:** per-power profile (ScriptableObject): Base = gold arcs crawl over the broken shell, the pulse speeds up, cracks fill with light.
3. **Break free:** the broken shell **shatters off** in pieces, a callback to the intro cube, revealing the real gold Base Spark. Shockwave ring, white flash.
   The ball's look switches for good to the true Base Spark (5.8). Save the power (exists).
4. **The machine wakes up:** a light wave runs out from the portal across the whole level (NeonGrid global wave origin + radius, cold white-cyan tint):
   floors, walls, slopes and props power on in order as the wave reaches them (the "power on" idea, done in the shader, no per-object scripts).
   Background props flash on in a cascade.
5. **Reveal:** the camera pulls far back to show the whole machine you climbed (both slopes, the well), now lit. Then 5.6.
- UnityEvent `OnClimax` (light director and music listen). Placeholder profiles for Fire (ignites), Earth (particles grow), Water (ice crust),
  Air (vapour swirl): same steps, different effects; only Base must look finished now. In other levels the wave and the reveal are optional fields.
- Tutorial exit: no finish panel, no portal dive. Other levels keep `LevelExitSequence`.

### 5.6 Title card and hub (T2b)
- After the climax the camera tilts up over the now-lit grid to a **world-space** title: "EKA-87" in the style of the marketing slate
  (cyan neon frame like a periodic-table cell, small "87" top-left, thin ruler ticks). Built in Unity: TextMeshPro + neon line frame.
  Font (user 2026-12-13): **ITC Avant Garde Gothic** style (geometric sans). ITC Avant Garde is a paid Monotype font: use it only if the user owns a licence;
  otherwise use the free look-alike **TeX Gyre Adventor** (file in `Assets/Fonts/`). Make a TMP SDF font asset from it in Unity. Missing = default TMP font, listed under "Inspector slots".
- Hold about 2.5 s, white flash, load `HUB`. The hub fades in from white (one small fade component; placed in `HUB.unity` only in T3, after the
  hub work is committed).

### 5.8 Ball looks in the tutorial (T2c)
User 2026-12-13. Three looks, built in Unity (hand-written HLSL, based on `Ball_Aether.shader`):
- **Broken Aether** (start): like the dark Aether ball but broken: cracks, darker, a rare glitch flicker. Still readable in the pitch black (thin rim).
- **Broken Spark** (after the base gate): the same broken shell, now electrified but not fully: weak gold arcs that sputter, cracks glowing gold on and off,
  glitchy. Clearly "powered, but not yet whole".
- **Base Spark** (the existing gold ball): only after the celebration (5.5 step 3).
Inspector first: the tutorial can set these as scene overrides on `BallVisuals` (its Aether material = Broken Aether, its base material = Broken Spark),
so no other level changes. The ceremony then restores the true base material. Shop skins stay off in this scene (T2a decision).

### 5.7 Music, reactive (T2b): use the user's ElementoMusicEngine
The user built a real-time synth in Unity (`ElementoMusicEngine` + `ElementoSynthDsp` + `MusicTrackAsset`, namespace `Elemento.Audio`),
scripts in `Assets/Scripts/Audio/`, tracks in `Assets/Audio/MusicTracks/00_Tutorial_And_Hub/`.
Track: `00_Tutorial_The_Void_64bpm.asset` (converted from the Strudel sketch; layer index 0-1 hum, 2 data-bus ticks (rim),
3 lonely notes (follows the flow filter), 4 gold swell). No WAV files, no stems. Inspector first: most of it works with no code.

Data and Inspector only (no code):
- The engine sits on its **own** GameObject `Music` (never on LevelCore: a duplicate engine destroys its whole GameObject).
  Assign `PlayerTransform` (do not rely on the tag search). `MuffleOnTimeScaleZero` stays on.
- Tension = the flow filter (Strudel's `wake` slider, 120 -> 1200 Hz). Tick `OverrideFlowManually`; a small director (or the light director)
  writes `ManualFlowSlider` from the ball's progress (about 0.15 at the start -> 1.0 at the celebration). Walking speed must not drive it here.
- Layers that enter during the walk: in the tutorial asset set ticks `StartActive` off + `UnlockOrder` 1, notes off + order 2, gold order 3.
  Trigger volumes call `UnlockNextLayer()` at X 44 (ticks, where the conduit opens), X 110 (notes, first ledge); the base gate calls it a third time (gold swell).
  Layers enter on the next bar line by themselves. The level is linear, so the order cannot break.
- Climax: `UnlockAllLayersImmediate()` and flow 1.

Small engine changes (T2b, keep zero allocations on the audio thread and in Update):
1. **Per-layer hit events.** The DSP counts every event it fires per layer (Interlocked counter array, like the kick counter); the engine
   reads them in Update and raises `OnLayerHit(layerIndex)`. Reason: the tutorial has no kick, so `_BeatPulse` never moves; the props must react
   to the rim ticks (layer 2) and the lonely notes (layer 3).
2. **Flash points from the music.** A `MusicFlash` component listens to `OnLayerHit`: a rim tick = a short burst of spotted light (flash point,
   5.2) on a random nearby prop, sometimes with an `FX_SparkArc` burst; a note = a wider, slower glow far away. Frequency grows with progress.
3. **Carry the music into the hub.** Option `PersistAcrossScenes` + `FadeTo(volume, seconds)`. At the title card: fade out, `LoadTrack(hub track)`,
   fade in. When HUB loads and finds a persisting engine, the hub's own engine hands over its track instead of restarting the music.
4. Singleton safety: a duplicate removes only its own component, never its GameObject.
5. If `NeonGrid` should pulse with `_BeatPulse` later (hub Earth kick), note it; do not add it now.

Report any bug or allocation found in the engine (it is new code, not yet reviewed).

## 6. Dressing (T3, Antigravity, after T2b)
Use `PROPS_SHOWROOM.md` for names, bands and sizes. Tutorial palette everywhere (cold grey).
- Far: `BG_DeadRack_Unlit`, `BG_RAMStick_Tower`, `BG_CapacitorPillar`, `BG_ChipMonolith`, `BG_HeatsinkWall` (dead skyline, barely visible).
- Mid: `BG_BrokenBusLine`, `BG_LooseCable_Spark` (spark bursts), `BG_QFPChip`, `BG_ServerRack_Tall`, a few `BG_ElementVein_A` (glitch) near the well.
- Along the slope B1: props get denser and closer as the ball climbs (none inside the conduit part, a few far ones after X 44, more near the top).
- `BG_DistantGuideFrame` far behind the celebration portal: the faint landmark the player walks toward from beat 4 on.
- FG: very few (`FG_ChassisPost`, `FG_CableSwoop`) and never over a jump.
- Floor: `BG_DataGrid_FloorPlane_B` deep below, almost invisible until the climax.
- Every prop is a flash-point target for `PatternTrigger`. Bursts get more frequent from beat 4.

## 7. Who does what (same workflow as the hub)
| Step | Who | Mode | Work | Status |
|---|---|---|---|---|
| T1, T1b | Antigravity | level | Blockout, first slope, no-power loadout | done |
| T2a | Claude Code | build | 5.1 gate wall jump, 5.2 light model, 5.3 hints, no UI | done |
| T1c | Antigravity | level | Layout revision of section 4 (2 jumps out, shaft slope, move well..finale) | next |
| T2c | Claude Code | build | Pitch-black tuning, climax test bug, device-aware signs, 5.8 broken ball looks | |
| T2b | Claude Code | build | 5.5 celebration v3, 5.6 title card + hub, writes T2d | |
| T2d | Claude Code | build | 5.4 intro logo -> cube, 5.7 music engine wiring, writes T3 | |
| T3 | Antigravity | level | Dressing (6), music triggers, hub fade-in | |
| T4 | Claude Code | audit | Review, perf, fix list | |

Never two agents in the Editor at the same time. The user commits between every step.

## 8. Open taste questions (flag in every report, do not block)
1. DECIDED (user, 2026-12-12): at the climax the world lights up in **cold white-cyan** (like the inspiration art). Default `ClimaxTint` about (0.75, 1.0, 1.15) HDR, tune by eye.
2. Base gate light boost +0.10: subtle enough?
3. Title font (needs a font file from the user).
4. Hesitation timings (8 s, 2 fails): tune after the first playtests.