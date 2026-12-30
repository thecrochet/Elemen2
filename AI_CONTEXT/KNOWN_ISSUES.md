# Known Issues & Open Decisions (Read Only on Request)

## Verified Bugs & Quirks
1. **Duplicate `DashWall` Prefab:** `Assets/Prefabs/Level/Platforms/` contains a non-breakable `DashWall` copy. Always instantiate breakable walls from `Assets/Prefabs/Level/Interactables/`.
2. **Template Defaults:** `Assets/Scenes/Templates/LEVEL_TEMPLATE.unity` places `Player` at `X = -10` and sets `LevelManager.NextSceneName = "PrefabLab"`. Every duplicated level must move `Player` to `StartPortal/SpawnPoint` and update `NextSceneName`.
3. **Whole-Number `NeonBlock.Size`:** `NeonBlock.Size` uses whole numbers; never pass fractional floats like `14.5` to `NeonBlock.Size`.
4. **Prefab Filename Typos:** `TutorialSIgn_*` prefabs have a capital `I`, and `ElementGate _Fire` may have a space before the underscore. Always search `Assets/Prefabs/` flexibly when instantiating.
5. **Duplicate `Vfx` in `LevelCore`:** `LevelCore` has historically contained two nested `Vfx` instances (one disabled). Keep only one active `Vfx` per scene so `Vfx.Instance` is unambiguous.
6. **Diamond / Atom Collect Burst:** `SetVisible` previously disabled `ParticleSystemRenderer` or lacked a child `FX_*` reference on older prefab copies; verify `CollectEffect` slots when placing collectibles.
7. **ScreenFade Edit-Time Alpha:** `ScreenFade` forces alpha at runtime; ensure edit-time alpha is `0` so it does not obscure the Scene view.
8. **Input (checked Dec 24 2026):** Dash = gamepad West (X) / keyboard X or J. `GroudPound` (spelled without `n` in the Input Action asset) = gamepad East (B) / Enter. Flip = North (Y) / Backspace. Glide = left trigger / Tab. The unused `Attack` action still shares West and Enter. Never change bindings yourself.
9. **`PowerUpPickup.cs`:** Dead commented-out file; leave untouched unless explicitly asked to delete.
10. **`LevelManager` Scene Wrap:** Wraps back to build index `0` after the last scene in `EditorBuildSettings`.
11. **Build Settings (checked Dec 24 2026):** Boot, HUB, W0_Tutorial, MainMenu, W1_L01 to W1_L16 and W1_CINE_ENDING are listed. The shop and the menu totals only count scenes in Build Settings, so every new playable level must be added (by the user).
12. **Diamond Ids:** only `Id` 0, 1 and 2 count (3 per level). Use the Renumber button on a Diamond, never type Ids.
13. **Atom Note Numbers:** every placed `Atom` needs a unique `NoteNumber` from 1 to 30 across the whole game (0 = not set). Placed on Dec 24 2026: 1 (W1_L04), 5 (W1_L07), and 4 in W1_L16, which the user is removing (no atoms in boss levels). Notes 11, 12, 28, 29 and 30 belong to the secret portals of the hub (not placed in `HUB.unity` on Dec 29 2026). The hub race gives the travel ring, not an atom.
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