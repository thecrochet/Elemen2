# Elemento Cinematic Brief (style guide for every EKA-87 film)

Read this before any task with `Mode: cinematic`. The reference film is the 35 s teaser:
- Builder: `Assets/Scripts/Level/Builders/EKA87TeaserBuilder.cs` (read it, never edit it)
- Result: `Assets/Cinematics/Teaser/EKA87_Teaser.unity` and `EKA87_Teaser.playable`

Every new film must look like it belongs to the same film as the teaser.

## 1. The look
- **Neon line drawings only.** Everything is a `TeaserNeonDrawing`: a list of strokes (point lists) drawn as glowing lines. No meshes, no sprites, no textures, no imported art. All art is created in Unity by the builder.
- **Black background.** The camera clears to solid black. HDR on, post-processing on.
- **Glow from HDR colour plus Bloom.** Colours go above 1.0 (for example `(0.1, 2.2, 0.3)` for green). One global Volume with Bloom: intensity 1.2, threshold 0.9, scatter 0.65 (same as the teaser).
- **One line material** made from the shader `EKA87/NeonLine` (stop and report if it is missing).
- **Line widths:** small detail 0.02 to 0.03, objects 0.03 to 0.05, big titles 0.09 to 0.11.
- **Ground:** a line grid on Y = 0, like the teaser's `Grid`. Dim colours (values below 1) so the subject glows more than the floor.
- **Hand-made feel:** use seeded `System.Random` for scatter (grass, snow, stars) so every rebuild gives the same picture.

## 2. Colour language (same as the teaser)
| Meaning | HDR colour |
| --- | --- |
| Lab / machine cyan | (0.1, 1.8, 2.4) |
| Grid blue (neutral) | (0.03, 0.25, 0.9) |
| Fire / blast orange | (5, 1.6, 0.15) |
| Earth / nature green | (0.1, 2.2, 0.3) |
| Ice / snow | (1.4, 2.4, 3.2) |
| Spark yellow | (4, 3, 0.25) |
| Aether purple | (1.4, 0.3, 2.8) |
| White flash / text | (2.8, 2.9, 3) |
| Warm window light (new) | (3, 1.8, 0.6) |
| Squirrel orange-brown (new) | (2.4, 1.1, 0.3) |

## 3. The building blocks (runtime components that already exist)
| Component | What Timeline animates | Use it for |
| --- | --- | --- |
| `TeaserNeonDrawing` | `reveal` (0 to 1, draws the lines on), `opacity`, `paletteIndex` (blends between the `palette` colours) | every drawing |
| `TeaserPath` | `progress` (0 = first point, 1 = second point...) | objects that travel: hand, seed, squirrel |
| `TeaserGrow` | `progress` (start scale to end scale) | things that grow: blast cloud, tree, sun |
| `TeaserCameraMove` | `progress` (start to end position and look point, plus roll), `shake` | one per Cinemachine camera |
| `Transform` | `localEulerAnglesRaw.z`, `localPosition.x/y` | toppling, tail flicks, head bobs |

Text and fades:
- **Text** is drawn with a stroke font (see the teaser's `Glyph` and `Text`). Every letter is 0.6 wide and 1 tall, letters are spaced 0.88 x height.
- **A full-screen white or black flash** is a Screen Space Overlay Canvas with a full-screen `Image` and a `CanvasGroup`. Timeline animates `CanvasGroup.alpha`. Name it `Flash_White` or `Fade_Black`.

## 4. How a builder is made (copy the teaser's pattern)
- Menu: `Tools > EKA-87 > Build <Film> (<length> s)`.
- **It says what it will create and asks first** (`EditorUtility.DisplayDialog` with Create / Cancel). The list in the dialog names the folder, scene, Timeline, material, Volume profile and the main objects.
- It only makes NEW files in a NEW folder: `Assets/Cinematics/<Film>`, or `<Film>_2`, `<Film>_3` if that one exists. It never replaces anything.
- One `PlayableDirector` (`<Film>_Director`), wrap mode Hold.
- One Cinemachine track with one `CinemachineShot` clip per camera. Cameras are named `CM_01_<Shot>`, `CM_02_<Shot>`... Default blend is Cut, FOV 40 unless the task says otherwise.
- One Animation track per animated object, one clip covering the whole film. Track name = object name, so object names must be unique.
- Keyframes are flat (eased in and out) unless a speed is needed. All times in the code are Timeline seconds.
- A comment block at the top of the builder lists the film second by second, like the teaser.
- Finishes by saving the scene, selecting the Director and logging: "Select <Film>_Director and open Window > Sequencing > Timeline."

## 5. Shared helper file
The teaser's helpers are `private`, so the first cinematic task creates `Assets/Scripts/Cinematics/Editor/CineKit.cs`, a static Editor-only class every new builder uses:
- `Begin(folder, length)`: creates the folder, empty scene, line material, Timeline, Director, black HDR camera with CinemachineBrain, Bloom Volume.
- `Drawing(name, parent, color, width, strokes, palette)`, `Open(...)`, `Closed(...)`, `Circle(...)`, `V`, `C`, `K`, `KS`, `R`.
- `Animate(go, type, field, keys)` and `AddCurve(...)`, same behaviour as the teaser.
- `ShotCamera(...)` and `Shot(...)`, same as the teaser.
- `Smooth(points, closed, steps = 6)`: Catmull-Rom smoothing, so organic shapes (animals, vines) are given as a few control points.
- `Text(text, height, x, y, z)` with a FULL stroke font: A to Z, 0 to 9, `?`, `!`, `-`, `.` and space. Same 0.6 x 1 letter box and the same straight-line style as the teaser's letters (copy E, K, A, P, R, S, T, 8, 7 and - exactly).
- `FreeFolder(baseName)`: returns `Assets/Cinematics/<Film>` or the next free `_2`, `_3`.
- `Flash(name, color)`: the overlay Canvas + Image + CanvasGroup described above, returns the CanvasGroup.

Keep `CineKit` small and commented in plain English. Later builders must NOT copy these helpers again.

## 6. Pacing rules (what made the teaser work)
- A shot lasts 3 to 6 s. One idea per shot.
- Something is always moving: the camera drifts even in a calm shot.
- Lines draw on (`reveal`) instead of popping in. Things leave by fading `opacity` over 0.5 to 1 s, or by a hard cut on a beat.
- Big moments get 0.2 to 0.5 s of `shake`, never more.
- Silence is a beat too: leave 1 to 2 s where almost nothing happens before the payoff.

## 7. Checking your work
- 0 compile errors and 0 warnings, Console clean after running the builder.
- If `unity-pipeline` can set the Director's time and capture the Game view, capture one still at every time listed in the task. Otherwise list those times in your report for the user to scrub.
- Never leave the Editor in Play mode.
