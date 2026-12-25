# CURRENT_TASK: Tidy the hub hierarchy (Claude Code)

Mode: claude-code-build
One short session. NOTHING may look, play or save differently: this only sorts objects into folders.
Checked on Dec 24 2026 by reading files, never in Unity: `main` at 2bc1315 (57 root objects) and `earth---opening--scene` at d04408e (61).
The hub is still changing: if the scene disagrees with this file, trust the scene and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`.

## Before starting (stop if one is missing, ask the user)
- No other agent or session is working in `HUB.unity`. The scene is saved, and `git status` shows it committed.
- The unlock cameras of all worlds are in this branch: `HubUnlock_Earth`, `_Air`, `_Water`, `_Core` exist. If not, the branches are not merged yet: do not start.

## Files you may touch
- `Assets/Scenes/Hub/HUB.unity`, through the Unity Editor (`unity-pipeline` skill, `eval` allowed), never as text.
- `Assets/Scripts/Hub/Editor/HubBackgroundDresser.cs`: only `CollectPlayableBounds` (step 5).
- `AI_CONTEXT/ARCHITECTURE.md`: only the section "Hub exceptions" (step 6).
All other AGENTS.md limits stay. No new script, no new menu. `HUB 1`, `HUB_XX`, `OLD_HUB` and all prefabs: do not touch.

## Rules
1. A folder = an empty object, Transform only, at the scene root: position 0, rotation 0, scale 1, always active.
2. Move objects with their world position kept, with Undo. Never unpack a prefab, never change a value, never rename an object
   (builders and scripts look for some names, like `Player`, `FirePortal`, `Bridge_Fire_Gap`, `Conductor_A`).
3. `HUB_LAYOUT` and `HUB_BG_PROPS` STAY at the scene root (so does `HUB_RACES`, if it exists). Their builders only look there:
   if `HUB_LAYOUT` is moved, the next Build Layout makes a second hub on top of the first. Do not touch anything inside them.
4. Never put a new object inside `Fire_Interior`, `Earth_Interior`, `Air_Interior` or `Water_Interior`. `HubSocketGlow` dims everything in them. Move them whole.
5. An object that is not in the table: do not guess, put it in the plan as a question.

## The folders (in this order at the scene root)

| Folder | What goes in |
|---|---|
| `HubSystems` | Player, HubSpawn, CameraRig, RespawnManager, HubArrival, HubUnlockShots, Sfx, Vfx, Music, EventSystem |
| `HubUI` | TerminalCanvas, CoreCounter, HubFadeIn_White, TitleScreen, ElementoMenu |
| `HubLighting` | Global Volume, HubDark, HubGlow, HubVoidFade |
| `Lobby` | CPU_Faces, SkinShop, Shaft_Grav_Main, Shaft_Grav_SecretE, Atom (1) |
| `World_Fire` | FirePortal, Fire_Portal_Asleep, Fire_Return, Lock_Fire, Fire_Interior, HubUnlock_Fire, SecretPortal, Atom |
| `World_Earth` | EarthPortal, Earth_Portal_Asleep, Earth_Return, Lock_Earth, Earth_Interior, HubUnlock_Earth, Hint_Landslide, Slide_Platter, Shaft_Grav_SecretB_Entry, Shaft_Grav_SecretB_Tunnel |
| `World_Air` | AirPortal, Air_Portal_Asleep, Air_Return, Lock_Air, Air_Interior, HubUnlock_Air |
| `World_Water` | WaterPortal, Water_Portal_Asleep, Water_Return, Lock_Water, Contact_Water, Water_Interior, HubUnlock_Water, Shaft_Grav_Water_1, Shaft_Grav_Water_2, Shaft_Grav_SecretD_Entry, Shaft_Grav_SecretD_Dome |
| `World_Aether` | CorePortal, Core_Portal_Asleep, Core_Return, Lock_Core, Contact_Core, HubUnlock_Core, Shaft_Grav_Core |
| `HUB_LAYOUT` | unchanged |
| `HUB_BG_PROPS` | unchanged |

- `GravityShafts` is empty after this: delete it (only if it has no child and no component left).
- The atoms may already be gone (race task) and hub diamonds may be new: a diamond goes in the folder of its world, or `Lobby`.
- Inside each folder use the order of the table. Sort numbered children too (`Segment_00`, `Segment_01`... are shuffled today).
  Order only: do not sort inside a prefab instance, a Canvas, `HUB_LAYOUT` or `HUB_BG_PROPS`.

## Dead objects (delete ONLY if the user says yes to each group in step 2)
- `Geometry`: switched off, 13 objects, the first small hub. `HUB_LAYOUT` replaced it.
- `Post_L`, `Post_R`, `Top` under Earth, Air, Water and Core portals: switched off, 12 objects, the old portal arches.
On `main` nothing in the scene points to them. Check again before proposing it.

## Steps
1. **Snapshot** (Edit mode, changes nothing). For every object of the scene, keyed by `GlobalObjectId`: world matrix, activeSelf, activeInHierarchy, layer, component count.
   Also every object reference held by a component of the scene (component + property + target). Also the number of playable
   bounds the dresser finds today. Keep it all outside `Assets`.
2. **Plan, then STOP.** Show: folders to create, what moves where, objects not in the table, dead objects. Wait for the user's yes. Nothing is changed before that.
3. **Move** everything as one Undo group.
4. **Compare** with the snapshot, BEFORE saving. Allowed differences: parents, order, the new folders, approved deletions. World matrices equal within 0.001.
   Any other difference: Undo, do not save, report. If all is equal, save the scene.
5. **Dresser fix.** `CollectPlayableBounds` looks for names at the scene root only (`Fire_Interior`, `FirePortal`, `SkinShop`, `CPU_Faces`, `GravityShafts`...).
   After the move it would miss them and could place background props inside the play area. Make it find the same names at any depth, and replace `GravityShafts`
   by every `GravityShaft` component of the scene. Same bounds as before, nothing else changed. Do not run the dresser build.
6. **ARCHITECTURE.md**, "Hub exceptions": add the folder list in a few lines, plus rules 3 and 4, so the next agents put new hub objects in the right folder.

## Done when
1. The comparison of step 4 is clean: give the numbers (objects, references, differences).
2. Dresser bounds: same count before and after (minus the old arches, if the user had them deleted).
3. Play mode, without erasing any save. The title, then the hub: the ball rolls, the camera follows, the music plays. Start opens and closes the menu.
   Skin shop opens and closes. Falling in the void brings the ball back.
4. One `Play Test Shot` for each world: same as before.
5. Enter a level from the Fire portal, come back to the hub: the ball is at the Fire portal.
6. The menus are drawn in the same order as before (Title, menu and shop canvases share sort order 50).
7. Console: 0 new errors or warnings. Play mode off.
8. `git status`: only the 3 files above. If a play test wrote a save key, put it back and say so.

## Report
AGENTS.md format, plus the number of root objects before and after. Say what was tested in Play mode and what was not.