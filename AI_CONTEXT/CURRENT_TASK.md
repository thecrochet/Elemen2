# CURRENT_TASK: Power Card rollout (LevelCore + level numbers in every level)

Mode: build

One session. Never leave the Editor in Play mode. No code: the Power Card scripts are finished and approved.
Checklist file: `AI_CONTEXT/POWERCARD_ROLLOUT_CHECKLIST.md` (create it at the start, tick items as they finish).
The user may have done some steps by hand: before each step, CHECK if it is already done. If it is, tick it and move on.

Docs to read: only the "UI cards" section of AI_CONTEXT/ARCHITECTURE.md.

## Goal
1. Every level gets the "NEW POWER" card by putting ONE PowerCard inside the `LevelCore` prefab (it is in every level and in the template), instead of copying it into each scene.
2. Every level scene tells the card its position in its world (`LevelManager > Level Number In World` / `Levels In World`), so the charge % is right.

## Files you may touch
- `Assets/Prefabs/Managers/LevelCore.prefab` (add ONE child: an instance of `Assets/Prefabs/UI/PowerCard/PowerCard.prefab`)
- Level scenes under `Assets/Scenes/Levels/World1_Fire/`, `World2_Earth/`, `World3_Air/`, `World4_Water/`, `World5_Aether/` (LevelManager values; removing a duplicate PowerCard)
- `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity` and `Assets/Scenes/Levels/World1_Fire/test.unity` (only to remove a duplicate PowerCard, step 3)
- The level templates `Assets/Scenes/Templates/LEVEL_TEMPLATE.unity`, `Assets/Scenes/Templates/LEVEL_TEMPLATE_BOSS.unity`, `Assets/Scenes/Levels/LEVEL_TEMPLATE_XX.unity` (step 3 only, if needed)
- New: `AI_CONTEXT/POWERCARD_ROLLOUT_CHECKLIST.md`
Nothing else. Never touch: `Assets/Scenes/Demo/`, `HUB.unity`, Menu scenes, any Power Card script, prefab or data asset, any ElementGate.

---------------------------------------------------------------------------------------------------
## Steps

### 1. Compile check
`unity status`, read the Console: 0 errors. Stop and report if there is any error.

### 2. Put the PowerCard inside LevelCore
Open the `LevelCore` prefab (prefab mode). If it already has a PowerCard child anywhere: skip.
Otherwise add `PowerCard.prefab` as a child of the LevelCore root, named `PowerCard`, all values as in the prefab (do not change anything on it). Save the prefab.
The card does nothing in a level until a gate lends a new power, so it is safe in levels without gates.

### 3. Remove duplicates (two cards = two freezes on the same gate)
For EVERY scene under `Assets/Scenes/Levels/` (the tutorial, the templates and `test.unity` included):
- Count the PowerCard components in the scene (`FindObjectsByType<PowerCard>(FindObjectsInactive.Include)`).
- If there are 2 or more: keep the one inside LevelCore, delete the others (they are loose scene objects, e.g. in W0_Tutorial and test.unity). Save.
- If there are 0 (the scene's LevelCore is not an instance of the LevelCore prefab): add `PowerCard.prefab` at the scene root instead, and write the scene name in the report.
Every scene must end with exactly 1 PowerCard.

### 4. Level numbers (every scene in World1_Fire … World5_Aether)
Read the number after `_L` in the scene name. Set on the scene's `LevelManager`:
- `Level Number In World` = that number (`W1_L06` → 6, `W2_L11` → 11)
- `Levels In World` = 20
Unclear names (examples seen: `W1_L012`, `W1_L015`, `W1_L01Afire`, `W1_LXX`, `W1_L16_BOOS`, `W1_L02_boss`, `FIRE_BOSS`, `test`, anything without a clear number):
- Boss scenes (`BOSS`, `BOOS`, `boss` in the name) → 20.
- `test.unity` → 1 (it is the Power Card test bench).
- Anything else unclear: leave it at 0 (the card then shows its minimum charge) and LIST it in the report so the user decides. Do not guess.
- A scene with no LevelManager: skip it and list it.
The tutorial (`W0_Tutorial`) keeps 0 (its Base card uses a fixed 50 %).
Save each scene after its change. Open scenes one at a time; batch the work in few `eval` calls.

### 5. Check
1. Console: 0 new errors, 0 new warnings.
2. Print a table: scene | PowerCard count | Level Number In World | Levels In World.
3. Play `test.unity` once with PowerCard > Always Show ON (on the LevelCore's PowerCard instance in that scene), roll into the Fire gate: ONE card opens, says 10 %, Jump closes it. Exit Play mode. Set Always Show back OFF. Don't save the Always Show change.
4. Play `W0_Tutorial` the same way through the Base gate: ONE card, 50 %. Exit Play mode, Always Show OFF.

## Done when
LevelCore holds the PowerCard, every scene under Levels/ has exactly 1, every numbered level has its number, the 2 play tests pass, Editor not in Play mode.

## Report (AGENTS.md format)
1. Files changed (`git status` first). 2. The table from step 5. 3. The scenes you left at 0 or skipped, and why. 4. Anything surprising (for example a scene whose LevelCore is not a prefab instance).