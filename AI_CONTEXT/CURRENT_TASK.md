# CURRENT_TASK: W1_L20 OVERHEAT.SYS look check (A and B)

Mode: level

Scene work only (no code, no prefabs, no shaders). One chat for this task. Never leave the Editor in Play mode.

## Goal
The user already ran the menus `Heat Wave: Build Look A` and `Heat Wave: Build Look B` by hand. Check both looks in Play mode and report what you see. Do NOT run the builder menus (they open dialogs).

## Files you may touch
- `Assets/Scenes/Levels/World1_Fire/W1_L20.unity` (scene instances only)
Nothing else.

## Steps
1. Console must be clean (0 errors, 0 warnings). Report any message from HeatWave, HeatWaveMouth, HeatWaveShardWall or HeatWaveLook.
2. Select `HeatWave`. Check it has `HeatWaveLook` (Active = A_ProfileMaw) with LookA = Body + Mouth, LookB = ShardWall. Check `HeatWave.Profile` = ShardWall.
3. LOOK A in Play: take a screenshot when the wave is on screen. Report:
   - the black wedge is visible on the front of the wall, narrow at the back and wide at the front,
   - fangs point INTO the mouth (upper down, lower up) and the two eyes are above the jaws,
   - the jaws snap shut every ~4 s,
   - the mouth opens wider when the player is more than 22 units ahead.
4. Exit Play. Set `HeatWaveLook.Active` to `B_ShardWall`. Play and screenshot. Report:
   - the wall front is jagged in whole steps and changes over time,
   - small shards fly off the front,
   - the ball dies when it touches a row (stand in front of a short row and a long row if you can).
5. Exit Play. Set `HeatWaveLook.Active` back to `A_ProfileMaw`. Save the scene. Never leave Play mode on.

## Done when
0 new errors and 0 new warnings, both looks checked, Active = A at the end.

Docs to read: AI_CONTEXT/CODING_RULES.md

## Report
1. Files changed. 2. How to verify. 3. Inspector slots the user must wire by hand. 4. Assumptions and decisions; anything unverified, risky or surprising (say clearly if the maw looked wrong or the teeth were flipped).