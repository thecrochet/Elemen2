# Current Task

Goal: Write `EKA87SnowLabBuilder.cs` and build the 15 s film "Site 87": a secret lab, alone in the snow, seen from far away, in `Assets/Cinematics/SnowLab/`.
Why: New story beat: EKA-87 was built in a secret lab in the middle of nowhere. This film is the establishing shot. It ends on the lab's one lit window, so it can play right before the teaser (whose first shot is inside that lab).
Mode: cinematic (see the Cinematics exception in `AGENTS.md`).
Files you may create:
- `Assets/Scripts/Cinematics/Editor/EKA87SnowLabBuilder.cs`
- Everything the builder makes inside the new folder `Assets/Cinematics/SnowLab/` (or `SnowLab_2`...)
Files you may edit: `Assets/Scripts/Cinematics/Editor/CineKit.cs` ONLY to add a missing helper. Do not change how existing helpers behave (the Ending builder uses them).
Files you must not touch: every other existing file, including `EKA87TeaserBuilder.cs`, `EKA87EndingBuilder.cs`, the `Teaser*` runtime scripts and everything in `Assets/Cinematics/Teaser`, `intro` and `Ending`.
Exact values: see the FILM SPEC below.
Done when: the builder compiles with 0 errors and 0 warnings, `Tools > EKA-87 > Build Snow Lab (15 s)` shows its Create / Cancel dialog, the user clicks Create, the scene plays 0 to 15 s with no Console errors, and the stills in Section 6 are captured or listed.
Docs to read: `AI_CONTEXT/CINEMATIC_BRIEF.md`, `Assets/Scripts/Cinematics/Editor/CineKit.cs`, and in `EKA87TeaserBuilder.cs` only `BuildWater` (snow) and `BuildCabinet` (the cabinet strokes).
Report: standard format from `AGENTS.md`, plus Section 7 below.

---

## FILM SPEC: Site 87 (15 s)

### 0. Rules for this task
- Follow `AGENTS.md` and `CINEMATIC_BRIEF.md`. Use `CineKit` for everything it already does.
- The builder asks first. Tell the user to click **Create** when the dialog appears.
- Never leave the Editor in Play mode.

### 1. Mood
Night. A flat white plain, wind, falling snow. Nothing for kilometres except one small fenced building with an antenna and a single warm window. It should feel cold, lonely and secret, and the warm window is the only invitation. Mostly ice colours, one warm accent, one red blinking light.

### 2. Second by second
| Time (s) | Shot / camera | What happens |
| --- | --- | --- |
| 0 to 1.5 | CM_01_Nowhere | `Fade_Black` alpha 1 fades to 0. Snow already falling. |
| 0 to 6 | CM_01_Nowhere | Extreme wide. The lab is a tiny shape on the horizon, mountains behind. The camera pushes in very slowly. Aurora sways high in the sky. Wind streaks cross right to left. |
| 6 to 11 | CM_02_Compound | Closer, three-quarter view, slow arc. Tyre tracks lead to the door. The antenna's red light blinks. The lamp post buzzes (one flicker at 8.4). The window glows warm. |
| 11 to 15 | CM_03_Window | Push straight at the lit window. Through the glass, the cyan outline of the arcade cabinet stands inside. From 13.8 the window glow climbs until bloom fills the frame, then `Fade_Black` closes by 15.0 (a hard cut to the teaser's first black frame). |

### 3. Cameras (Cut blends)
| Camera | FOV | Start pos | End pos | Start look | End look | Time |
| --- | --- | --- | --- | --- | --- | --- |
| CM_01_Nowhere | 35 | (0, 3, -70) | (0, 3.2, -56) | (0, 2.5, 0) | (0, 2.5, 0) | 0 to 6 |
| CM_02_Compound | 40 | (16, 4.5, -26) | (10, 3.2, -19) | (0, 1.8, 0) | (-1, 1.6, 0) | 6 to 11 |
| CM_03_Window | 40 | (-2, 1.7, -10) | (-2, 1.6, -2.75) | (-2, 1.6, -2.5) | (-2, 1.6, 0) | 11 to 15, slow start then faster (use `KS` keys) |

Check each shot through the camera and adjust if the subject is not framed. Report what you changed.

### 4. Objects (lab centred on the origin, front faces the camera at Z = -2.5)
**Land and sky**
- `Snow_Ground`: grid on Y = 0, X -80 to 80, Z -90 to 90, lines every 4 units, very dim ice `(0.04, 0.12, 0.25)`, width 0.02.
- `Snow_Drifts`: 25 long wavy horizontal lines on the ground (seed 31), brighter ice `(0.4, 0.8, 1.2)`, to break the grid's regularity.
- `Mountains_Far`: one ridge polyline at Z = 85, X -110 to 110, peaks 8 to 16 high (seed 5), colour `(0.05, 0.15, 0.4)`. `Mountains_Near`: a lower ridge at Z = 60, peaks 4 to 9, `(0.1, 0.3, 0.7)`.
- `Aurora`: 3 long wavy ribbons (each 2 parallel open strokes about 1.5 apart) at Y 22 to 34, Z 70, X -60 to 60. Palette green `(0.1, 1.6, 0.6)` to Aether purple `(1.4, 0.3, 2.8)`; animate `paletteIndex` and `localPosition.x` slowly over the whole film. Opacity 0.6. It hints at Aether, the hidden power.
- `Stars`: 120 tiny diamonds in the sky above the mountains (as in the teaser's cosmos), dim white `(1.2, 1.3, 1.6)`.

**The compound** (all ice-white `(1.4, 2.4, 3.2)` unless listed, width 0.04 for buildings):
- `Lab_Main`: a box 8 wide, 3 tall, 5 deep, centred at (0, 1.5, 0). All 12 edges, plus a roof railing (posts every 1 unit, one rail at +0.5).
- `Lab_Annex`: a box 4 x 2 x 3 at (6.5, 1, 0.5), a pipe joining it to the main block.
- `Lab_Dome`: a radar dome on the main roof at (-2, 3, 0.5): radius 1.1, three half-circle arcs (meridians) and one ring.
- `Lab_Antenna`: a lattice mast at (3, 3, 1), 9 tall (two vertical lines and zig-zag bracing), with a red light at the top: `Antenna_Light`, a small diamond, red `(4, 0.2, 0.2)`, opacity blinks 0.15 s on every 1.2 s for the whole film.
- `Lab_Door`: on the front face at (1.5, 1, -2.5), 1 x 2, frame in warm `(3, 1.8, 0.6)` at low opacity 0.5, a small light above it.
- `Lab_Window`: on the front face at (-2, 1.6, -2.5), 1.4 wide x 0.9 tall, with one vertical and one horizontal bar. Warm `(3, 1.8, 0.6)`. Opacity 0.8 most of the film; from 13.8 to 14.6 it climbs to an over-bright palette colour `(12, 7, 2.5)` so bloom floods the frame.
- `Window_Fill`: 10 to 12 horizontal warm lines across the window opening (like the teaser's screen lines), opacity 0.35, so the window reads as lit glass from far away.
- `Lab_Sign`: "SITE-87" on the front face above the door, height 0.28, cyan `(0.1, 1.8, 2.4)`, width 0.025.
- `Inside_Cabinet`: the teaser cabinet strokes (copy from `BuildCabinet`), standing upright on the lab floor, scaled 0.55 (about 2 tall, screen at window height), at (-2, 0, -1.4) so it is seen THROUGH the window. Cyan `(0.1, 1.8, 2.4)`. Only visible in shot 3 (opacity 0 before 11, fade in 11 to 12.5).
- `Lamp_Post`: at (-6, 0, -5), 4 tall, with a downward cone of light (3 lines) and a flickering bulb (opacity dips at 8.4 and 8.55).
- `Fence`: posts every 2.5 units on a circle of radius 15 around the lab, 1.4 tall, two wires. A gap of 6 units in front for the road.
- `Tyre_Tracks`: two parallel wavy lines 1.6 apart from (8, 0, -90) curving to the door at (1.5, 0, -3), dim ice.

**Weather**
- `Snow_Near`: 160 flakes (seed 21, like the teaser's `Snow`) in a box around whichever camera is active: give each shot its own snow drawing (`Snow_01`, `Snow_02`, `Snow_03`) placed 3 to 12 units in front of that camera, falling (Y drops 6 over the shot) and drifting left (X drops 2). Opacity on only during its own shot.
- `Snow_Far`: 300 smaller flakes spread over the whole plain, falling slowly for the whole film.
- `Wind`: 2 wind streak drawings like the teaser's `MakeWind`, right to left, during shots 1 and 2 only.

**Fade**: `Fade_Black` overlay (CineKit `Flash`, colour black): alpha 1 at 0, 0 by 1.5, holds 0, 0 at 14.6, 1 at 15.0.

### 5. Builder dialog text
"This will create, in the NEW folder Assets/Cinematics/SnowLab:
- a new scene EKA87_SnowLab
- a Timeline (15 s) with one animation track per object and 3 camera shots
- 1 line material and 1 Bloom volume profile
In the scene: camera, 3 Cinemachine cameras, black fade, snow plain, mountains, aurora, stars, the lab compound (main block, annex, dome, antenna, door, window, sign, fence, lamp), the cabinet inside, tyre tracks, snow and wind.
Your existing scenes and assets are not changed."

### 6. Stills to capture or list
0.8, 3.0, 5.8, 7.0, 9.0, 11.5, 13.0, 14.2, 14.8

### 7. Extra report items
1. Any camera numbers or positions you changed and why.
2. Whether the lab reads clearly as a building at 3.0 s (it is tiny on purpose, but it must be recognisable).
3. An SFX cue list (time, sound): wind, distant hum, antenna beep, lamp buzz, footsteps or creak near the window, the swell into the cut.
4. Anything in this spec that looked wrong through the camera.
