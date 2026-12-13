# Current task (fill in, 9 lines max)

Goal: Tutorial step T1b "SLOPE REVISION + LOADOUT" (Antigravity). In `W0_Tutorial.unity`: (1) delete the old A..B8 pieces you built in T1 and build the new A, B1, B1c, B2 of TUTORIAL_BRIEF section 4 (cube pad deep at Y -58.5, one long 45° slope to +1.5, sloped conduit ceiling on its first half); (2) move EVERYTHING from C1 on (blocks, gate, ceremony trigger, GoldHalo, End_Portal, title anchor, signs, camera zones, Boundary_Right) 220 u to the left, same Y; (3) Player and StartPortal on the new pad (X 0, Y -58.5); `RespawnManager.KillY` = -80; new camera zone on the slope (frames upward) + Wide on B2; (4) `LevelLoadout` of this scene: allow NO element power (no free mode, no unlock all); check `PlayerLab` does not add powers (`MixPowers` off). Update `AI_CONTEXT/TUTORIAL_PLAN.md` (T1b ticked, new coordinates).
Why: the user wants the ball to climb out of the machine's guts on one long slope; the old flat walk was long for no reason. The player must have no powers at all.
Mode: level
Files you may touch: `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity`, `AI_CONTEXT/TUTORIAL_PLAN.md`
Files you must not touch: every script, prefab asset, material, other scenes, Volume profiles, Project Settings
Exact values: TUTORIAL_BRIEF section 4 (revised table). Slope: `NeonShapeMesh` WedgeSize, never root scale; if one wedge cannot be 60 x 60, chain equal wedges with no visible seam or step
Done when: walking up the whole slope works without jumping and without sliding back (report the time it takes); every check of T1 still passes at the new X positions; with CC_ELEMENTO "Own all four" ticked the player still has NO double jump, dash, pound or flip (untick it after); D5 -> tower top still not jumpable; validator 0/0; Console 0/0; Editor auto tick OFF and out of Play mode at the end
Docs to read: AI_CONTEXT/TUTORIAL_BRIEF.md (sections 2, 3, 4), AI_CONTEXT/TUTORIAL_PLAN.md
Report: standard format from AGENTS.md, plus the measured slope time and the loadout test result
