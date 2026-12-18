# Known Issues & Open Decisions (Read Only on Request)

## Verified Bugs & Quirks
1. **Duplicate `DashWall` Prefab:** `Assets/Prefabs/Level/Platforms/` contains a non-breakable `DashWall` copy. Always instantiate breakable walls from `Assets/Prefabs/Level/Interactables/`.
2. **Template Defaults:** `Assets/Scenes/Templates/LEVEL_TEMPLATE.unity` places `Player` at `X = -10` and sets `LevelManager.NextSceneName = "PrefabLab"`. Every duplicated level must move `Player` to `StartPortal/SpawnPoint` and update `NextSceneName`.
3. **Whole-Number `NeonBlock.Size`:** `NeonBlock.Size` uses whole numbers; never pass fractional floats like `14.5` to `NeonBlock.Size`.
4. **Prefab Filename Typos:** `TutorialSIgn_*` prefabs have a capital `I`, and `ElementGate _Fire` may have a space before the underscore. Always search `Assets/Prefabs/` flexibly when instantiating.
5. **Duplicate `Vfx` in `LevelCore`:** `LevelCore` has historically contained two nested `Vfx` instances (one disabled). Keep only one active `Vfx` per scene so `Vfx.Instance` is unambiguous.
6. **Diamond / Atom Collect Burst:** `SetVisible` previously disabled `ParticleSystemRenderer` or lacked a child `FX_*` reference on older prefab copies; verify `CollectEffect` slots when placing collectibles.
7. **ScreenFade Edit-Time Alpha:** `ScreenFade` forces alpha at runtime; ensure edit-time alpha is `0` so it does not obscure the Scene view.
8. **Input Conflicts:** `Enter` and gamepad West overlap on `GroudPound` (spelled without `n` in the Input Action asset) and `Attack`. Since Dec 18 2026 the user also put gamepad `Dash` on West (X): check `InputSystem_Player.inputactions` for a Dash / GroudPound clash and report it, never change bindings yourself; `GlideAction` slot on `CC_ELEMENTO` is optional/empty (falls back to Jump button).
9. **`PowerUpPickup.cs`:** Dead commented-out file; leave untouched unless explicitly asked to delete.
10. **`LevelManager` Scene Wrap:** Wraps back to build index `0` after the last scene in `EditorBuildSettings`.
11. **Build Settings are out of date:** they list `Assets/Scenes/DEMO_SCENE.unity` (not found in the repo) and `Hub/OLD_HUB.unity`, but not `Hub/HUB.unity`, `Menus/Menu.unity` or `W1_L20.unity`. The shop only counts Diamonds from scenes in Build Settings, so every playable level must be added.
12. **Diamond Ids:** the shop counts only Diamond `Id` 0 to 3 per scene.
13. **Atom Note Numbers:** every placed `Atom` needs a unique `NoteNumber` from 1 to 30 across the whole game (0 = not set). The level validator was not checked for this.
14. **Folders that differ only by capitals:** `Assets/PREFABS` and `Assets/Prefabs`, `Assets/SCRIPTS` and `Assets/Scripts`, `Prefabs/LEVEL` and `Prefabs/Level`. Windows shows each pair as one folder. Do not move or delete without a task.
15. **Awkward prefab names:** `DashWall_ChainRow 1`, `GroundPoundChainRow 2`, `MovingPlatform 1`, `DasWall_weak`, `Block_Green Variant`. Do not rename without a task.

## Risks
- **Scene References Inside Prefabs:** Links to scene objects outside a prefab are lost when placed in a new scene (`LevelCore` overrides wire `Player` to managers and `CameraRig`; `End_Portal` uses `ScreenFade` automatically when `FadeGroup` is empty).
- **Legacy Shaders:** Materials inside `Legacy/` folders must stay untouched; active materials must use URP `Elemento/*` shaders.
- **Root Scale vs. `NeonBlock.Size`:** Never stretch `Transform.localScale` on `NeonBlock` prefabs; always resize via `NeonBlock.Size`.

## Open Design Decisions
- `FAN.DRV` alternate name for Air boss.
- Ending glow vs. dark Aether state.
- What reward(s) completing Atoms unlocks (their story role is decided, see `DESIGN.md`).