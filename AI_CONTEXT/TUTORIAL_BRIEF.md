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
  Keep `RespawnManager.KillY` far below everything (-40) only as a safety net. Disable the template KillPits.
- **No timer, no stars, no HUD, no UI** (the title card at the end is a world object, not UI).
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
| 2 | Waking up | Long dark walk. Slopes up and down "like conduits", a low tunnel. No jump needed (steps down only, slopes up) | very faint outlines + ball halo | hum, ticks fade in |
| 3 | The first ledge | A 1.5 u step up: the first jump, no prompt | same | ticks |
| 4 | Rising tension | Gaps of 4 and 5 u, steps of 1.5 u. Catch floors under every gap | prop bursts more often | lonely notes, filter slowly opens |
| 5 | The well | The path drops the ball into a 4 u wide, deep well: trapped. The player tries to climb (cannot yet). A faint gold glow leaks from a low tunnel at the bottom: the base gate in a small room. Cross it: gold ball, wall jump, a SUBTLE light boost. Go back and climb out | +0.10 world light | gold swell layer |
| 6 | The running jump | A flat run-up, then a 7.5 u gap: walking jump (6.1) fails, running jump (8.9) works. Catch floor below, way back up on the left | same | |
| 7 | The celebration | Flat stretch, celebration portal. The ball rises to its centre, electricity crawls over it, it pulses faster and faster, climax: burst, flash, wall jump saved, the world lights up | world light to 1 | all layers swell, then hub lobby chords |
| 8 | Title and hub | The camera tilts up over the lit grid to the world-space title "EKA-87" (style: neon periodic-table frame, "87" in the corner). Hold, white flash, the hub fades in from white | | hub lobby stem carries over |

## 4. Layout (world units, ball 1x1x1, Z = 0). T1 builds this.
Y = top surface of a floor. Catch floors fill exactly the gap width (no overlap with the blocks beside them). Ground pieces use the TopLeft anchor (position = top-left corner). Read `CellSize` on
every `NeonBlock` before sizing; whole-number `Size` only. Reach (verified in `DESIGN.md`): jump 3.15 high, flat gap 6.1 walking / 8.9 running,
step-up without jumping 0.5 (`MaxStepHeight`), slopes up to 60° are walkable, wall jump +2.4 to 2.8 per hop in a 3-5 u shaft.

| Step | Piece | X from..to | Y | Purpose / check |
|---|---|---|---|---|
| A | Intro pad | -10..14 | 0 | cube at X 0 on the floor; ball lands at X 0 |
| B1 | Floor | 14..60 | 0 | wake up |
| B2 | Drop to floor | 60..110 | -1.5 | walk off, no jump |
| B3 | Drop to floor | 110..150 | -3 | walk off |
| B4 | Slope up (Slope_45) | 150..153 | -3 -> 0 | 45° is walkable |
| B5 | Tunnel floor + ceiling | 153..215 | 0, ceiling underside +5 | conduit feeling; 5 u clearance so an instinct jump does not hurt |
| B6 | Drop to floor | 215..250 | -1.5 | |
| B7 | Slope up | 250..253 | -1.5 -> +1.5 | |
| B8 | Floor | 253..330 | +1.5 | long and quiet |
| C1 | **First ledge** | 330..370 | +3 | 1.5 step up: needs a jump (above 0.5 step height) |
| C2 | Gap 4 | 370..374 | catch floor +1.5 (exactly 370..374) | from the catch floor both sides are a 1.5 jump |
| C3 | Floor | 374..400 | +3 | |
| D1 | Gap 5 | 400..405 | catch floor +1.5 (exactly 400..405) | 5 <= 5.3 easy |
| D2 | Floor | 405..430 | +4.5 | +1.5 rise across the gap; way back: catch +1.5 -> +3 left |
| D3 | Step up | 430..460 | +6 | rise 1.5 |
| D4 | Gap 5 | 460..465 | catch floor +4.5 (exactly 460..465) | 1.5 jump back up on either side |
| D5 | Floor | 465..490 | +6 | ends at the well edge |
| E1 | **Well** | inside 490..494 (4 wide) | floor -3 | left wall = D5's face (from -3 up to +6) |
| E2 | Hanging left wall | 489..490 | from +8 to +13 | keeps the shaft going above +6; the 2 u opening (+6..+8) lets the ball roll in from D5 |
| E3 | Right tower | 494..520 | solid up to top +10; left face from -1.5 up | top +10 is 4 above D5 (more than 3.15): cannot be skipped by a jump |
| E4 | Crawl tunnel (in the tower foot) | 494..506 | floor -3, ceiling -1.5 | 1.5 clearance (capsule height 1.01) |
| E5 | Gate room | 506..516 | floor -3, ceiling +1.5 | `ElementGate_Base` at X 511 (trigger 1.2 x 3.2), dead end at 516. Its glow must be visible from the well floor |
| F1 | Exit / run-up platform | 494..540 | +10 | 46 u: the run-up is the last 20 u |
| F2 | **Running gap 7.5** | 540..547.5 | catch floor +6 (542..547.5) | 84 % of 8.9 running; walking 6.1 (+ up to 1 with coyote time) falls short |
| F3 | Return step (inside the gap) | 540..542 | top +8 | catch +6 -> +8 -> +10 (2 each). From F3 the gap to G1 is 5.5 with a 2 u rise: a walking jump reaches about 5.0, and 2 u of run-up is too short to reach run speed, so it still needs the run from F1 |
| G1 | Target / finale floor | 547.5..600 | +10 | flat, >= 6 u before the portal |
| G2 | Celebration portal | 590 | +10 | `PowerUnlockCeremony` trigger just before it |
| G3 | Title card anchor | 590, about +45, Z +20 | | T2b decides the exact framing |

**Lesson, not lock (accepted risks, log them in the plan):** a skilled player can wall-kick off the face of F3 from the catch floor and
reach G1 without the running jump. It skips nothing but the lesson. Same idea as the hub water barriers.

Camera zones (T1 places, values are a first guess, tune in Play mode): Wide on A..B1; Tight in the tunnel B5; Climb on the well E1..E3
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
  - terrain is drawn at `FaintOutline` (about 0.06) of its brightness, rising to 1 with the world light;
  - a **halo** around the ball (inner/outer radius, about 3 / 7 u) shows nearby geometry at full strength;
  - **flash points**: a small global array (8 points: position, radius, strength) briefly lights props and terrain around a point.
    This is how music bursts reveal props in the dark. Globals only, no MaterialPropertyBlock (keeps the SRP Batcher).
  - a per-material group value (terrain / prop) so props can stay darker than terrain. Set it on `M_BG_Wireframe_Master` and `M_BG_Deep_Master`
    only by adding the property with a default; the user agrees to this master change. Report the exact property name.
- `TutorialLightDirector` (scene object): world light = max(already reached, curve of the ball's X progress) plus event steps
  (base gate +0.10, climax -> 1 over a few seconds). It never goes darker (no deaths, so nothing to undo). Optional climax tint colour.
  Halo radius can grow after the base gate (the gold ball is brighter).
- Check `NeonShape`, the gate shader and the ball: gates and the ball must stay fully visible in the dark (they are the light).

### 5.3 Hesitation prompts (T2a)
- `HesitationHint` (scene object, uses the existing `TutorialSign`): shows its sign when the ball has been inside its zone for `WaitSeconds`
  (about 8 s) without reaching the pass trigger, OR after `FailCount` fails (about 2; a fail = touching a catch-floor trigger linked to it).
  Hides for good once the pass trigger is touched. No UI, world text only.
- HUD off in this scene (timer, stars, power cross): find the existing toggle first; add one only if none exists.

### 5.4 Intro v2: logo to real cube (T2b)
- `INTRO_LOGO.mp4` (the user drops it into `Assets/Video/`) plays first. Its last frame is the white cube mark, centred.
- The 3D cube must land on the **exact pixels** of the mark. The mark is an isometric drawing, so:
  - start with a perspective camera far away with a very narrow field of view (almost orthographic), on the isometric angle (yaw 45°, pitch about 35.26°);
  - the cube is built in Unity: white faces with the mark's dark cut lines (procedural mesh or a hand-written shader; no imported model);
  - an Editor-only "match overlay" shows the last video frame at 50 % over the Game view to line it up. Target: edges within 2 px at 1920x1080.
- Swap from the video to the 3D cube in one frame (or a 0.2 s crossfade if 1-2 px differ). Hold about 1.5 s.
- **Dolly zoom**: the camera orbits around the cube while it moves closer and widens its field of view, then blends into the gameplay camera (side view).
- The dark ball falls and shatters the cube. **White shards stay on the floor** (particles with floor collision and a very long lifetime, or small
  pieces that settle then freeze). Nothing pops out of existence.
- Reuse `IntroSequence` (it already holds the ball, drops it, shatters a `DestructibleObject`, and allows skipping). Do not edit `DestructibleObject.cs`.

### 5.5 Celebration v2, reusable for every power (T2b)
Extend `PowerUnlockCeremony` (keep every existing field working):
- the ball glides to the portal centre and rises (exists), then a **charge phase**: a per-power profile (ScriptableObject) with a charge effect prefab,
  a pulse that speeds up, and a duration. Base = electricity crawling over the ball, pulsing gold. Make placeholder profiles for
  Fire (ignites), Earth (particles grow on the ball), Water (ice crust), Air (vapour swirl); only Base must look finished now.
- climax: burst + flash (exist), save the power (exists), plus a UnityEvent `OnClimax` (the light director and the music listen to it).
- Tutorial exit: no finish panel, no portal dive. Instead the title card sequence (5.6). Other levels keep `LevelExitSequence`.

### 5.6 Title card and hub (T2b)
- After the climax the camera tilts up over the now-lit grid to a **world-space** title: "EKA-87" in the style of the marketing slate
  (cyan neon frame like a periodic-table cell, small "87" top-left, thin ruler ticks). Built in Unity: TextMeshPro + neon line frame.
  Font: a serif like the slate. If the user has not imported one yet, use the default TMP font and list it under "Inspector slots".
- Hold about 2.5 s, white flash, load `HUB`. The hub fades in from white (one small fade component; placed in `HUB.unity` only in T3, after the
  hub work is committed).

### 5.7 Music, reactive (T2b): use the user's ElementoMusicEngine
The user built a real-time synth in Unity (`ElementoMusicEngine` + `ElementoSynthDsp` + `MusicTrackAsset`, namespace `Elemento.Audio`).
Track: `00_Tutorial_The_Void_64bpm.asset` (converted from the Strudel sketch; layer index 0-1 hum, 2 data-bus ticks (rim),
3 lonely notes (follows the flow filter), 4 gold swell). No WAV files, no stems. Inspector first: most of it works with no code.

Data and Inspector only (no code):
- The engine sits on its **own** GameObject `Music` (never on LevelCore: a duplicate engine destroys its whole GameObject).
  Assign `PlayerTransform` (do not rely on the tag search). `MuffleOnTimeScaleZero` stays on.
- Tension = the flow filter (Strudel's `wake` slider, 120 -> 1200 Hz). Tick `OverrideFlowManually`; a small director (or the light director)
  writes `ManualFlowSlider` from the ball's progress (about 0.15 at the start -> 1.0 at the celebration). Walking speed must not drive it here.
- Layers that enter during the walk: in the tutorial asset set ticks `StartActive` off + `UnlockOrder` 1, notes off + order 2, gold order 3.
  Trigger volumes call `UnlockNextLayer()` at X 60 (ticks), X 200 (notes); the base gate calls it a third time (gold swell).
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
- `BG_DistantGuideFrame` far behind the celebration portal: the faint landmark the player walks toward from beat 4 on.
- FG: very few (`FG_ChassisPost`, `FG_CableSwoop`) and never over a jump.
- Floor: `BG_DataGrid_FloorPlane_B` deep below, almost invisible until the climax.
- Every prop is a flash-point target for `PatternTrigger`. Bursts get more frequent from beat 4.

## 7. Who does what (same workflow as the hub)
| Step | Who | Mode | Work | Then |
|---|---|---|---|---|
| T1 | Antigravity | level | Blockout from section 4, wired to existing systems, grey and playable | user plays, commits |
| T2a | Claude Code | build | 5.1, 5.2, 5.3 + places them in the scene | user plays, commits |
| T2b | Claude Code | build | 5.4, 5.5, 5.6, 5.7, then writes `CURRENT_TASK_T3.md` for Antigravity | user plays, commits |
| T3 | Antigravity | level | Dressing (6), music wiring, hub fade-in component | user plays, commits |
| T4 | Claude Code | audit | Review vs this brief, perf (Profiler: 0 GC/frame, Batches/SetPass), fix list | |

Never two agents in the Editor at the same time. The user commits between every step.

## 8. Open taste questions (flag in every report, do not block)
1. Climax tint: the world lights up in cold white-cyan (like the inspiration art) or stays tutorial grey?
2. Base gate light boost +0.10: subtle enough?
3. Title font (needs a font file from the user).
4. Hesitation timings (8 s, 2 fails): tune after the first playtests.
