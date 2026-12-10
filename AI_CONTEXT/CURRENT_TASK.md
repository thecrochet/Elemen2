# Current task: Hub Phase 1B (Antigravity, scene only)

Allowed in this task: adding and removing components on SCENE objects (prefab instances get scene overrides;
never Apply them to the prefab asset). Before you start, run `git status`: `HUB.unity` must show no changes.

Goal: build the Phase 1 greybox in `Assets/Scenes/Hub/HUB.unity` and set up the orbit camera. No code.
Mode: level
Files you may touch: Assets/Scenes/Hub/HUB.unity, Assets/Data/Hub/HubLayout.asset (values only), AI_CONTEXT/HUB_PLAN.md
Files you must not touch: all scripts, prefab assets, materials, Project Settings
Docs to read: AI_CONTEXT/HUB_PLAN.md sections 2, 5 and 7
Done when: every check in "Verify" passes, the Console has 0 new errors/warnings, the scene is saved
Report: standard format from AGENTS.md; stop after 1B

## Steps
1. Open HUB.unity.
2. **Deactivate** (do not delete) the root object `Geometry` (the old small greybox).
3. Run menu `Elemento/Hub/Build Layout`. It opens a dialog: ask the user to click **Build**
   (the command line cannot click it). Expected: CREATE 52, UPDATE 0, DELETE 0.
   Do not add objects or components inside `HUB_LAYOUT`; change `HubLayout.asset` and rebuild instead.
4. `RespawnManager`: `KillY = -55`, `KillTopY = 75`.
5. Object `CameraRig` (root): remove the components `HubCameraFlip` and `CinemachineFollow` (they do
   nothing there). Leave its two children.
6. Object `CameraRig/Cinemachine Camera` (it already has `CinemachineCamera`, Follow = `CameraFollowTarget`;
   keep that and the lens):
   - Remove `CinemachineFollow`.
   - Add `CinemachineOrbitalFollow`:
     - Orbit Style = `Three Ring`, Spline Curvature = 0.5
     - Top: Height 14, Radius 8. Center: Height 8, Radius 13. Bottom: Height 1.5, Radius 10
     - Tracker Settings > Binding Mode = `World Space`
     - Horizontal Axis: Range -180..180, Wrap on, Recentering on, Wait 2, Time 1
     - Vertical Axis: Range -1..1, Center 0, Value 0, Recentering on, Wait 2, Time 1
     - Recentering Target = `Tracking Target`
   - Add `CinemachineRotationComposer` (defaults).
   - Add `CinemachineInputAxisController`: for Look Orbit X and Look Orbit Y set the Input Action to
     `Look` from `Assets/Settings/InputSystem_Player.inputactions`. Leave the radial/scale axis empty.
     If the Y direction feels backwards, flip the sign of its Gain and say so in the report.
     If the mouse turns far too fast or too slow, change only the Gain values and report the numbers.
   - Add `CinemachineDeoccluder`: Collide Against = Everything except `Ignore Raycast`, Ignore Tag = `Player`,
     Minimum Distance From Target = 1, Camera Radius = 0.3, Strategy = Pull Camera Forward.
     (The Player is on the layer `Destructible`, so do not exclude that layer: use the tag.)
   - Add `HubCameraFlip`: Player = the scene's `Player`.
7. Move the shop kiosk `SkinShop/ShopKiosk` to (0, 0, -57) (the shop chip). Keep its rotation.
8. Leave portals, returns, locks, `Fire_Slates`, `Debris_Earth`, `Blocks_air` and `SecretPortal` where they
   are: Phase 2 moves them. Some will float or overlap the new greybox until then.
9. Save the scene.

## Verify (Play mode, then leave Play mode)
- Spawn faces north. Mouse / right stick orbit the camera; it swings back behind the ball after about 2 s.
- Stepping cubes reach the shop chip at base reach.
- Earth bridge walks to the Earth chip. Water ramp walks up to y 20.
- Water stair: 9 steps climb with plain jumps; the landing needs the double jump.
  Try to beat it **without** double jump using wall jumps on the landing's side face; report the result.
- Fire gap (`Bridge_Fire_Gap`) stays walkable for now: Phase 2 hides it. To check the distance, disable it
  in Play mode and confirm jump + dash does not cross.
- Air: drop through the hole in the lid at (-76, -76), land on the -25 floor, die, respawn there.
- Fall off the lobby: respawn in about 0.5 s.
- Camera never ends up inside a block (check near the CPU cube, under the Air lid, beside the Water landing).
- Gravity flip (use `PlayerLab` keys, only in a gravity shaft for the test): the camera moves below the ball.
  Report whether **left/right feels mirrored** while on the ceiling (expected from the code, see HUB_PLAN
  section 5; do not try to fix it).

Tick 1B in `HUB_PLAN.md` section 7 when done, and delete the old duplicate line
"[ ] 1 `HubLayoutBuilder` + greybox ..." under it (1A + 1B replace it).
