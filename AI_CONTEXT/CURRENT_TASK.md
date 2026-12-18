# CURRENT_TASK: Boss template + FIRE_BOSS celebration (OVERHEAT.SYS end, Fire power)

Mode: build

One chat for this task, in TWO PARTS with a stop between them. Never leave the Editor in Play mode.
The user already did some of this by hand: before each step, CHECK if it is already done. If it is, tick it and move on.
Checklist file: `AI_CONTEXT/BOSS_CHECKLIST.md` (create it at the start, tick items as they finish).

## Goal
1. A clean boss template `LEVEL_TEMPLATE_BOSS` that every future boss is built from (Level Sketcher > Boss > Send to Builder).
2. FIRE_BOSS upgraded in place: at the end of the heat wave race, the Fire power celebration plays:
   the wave cools and sinks -> the ball glides to the Fire Core portal and charges -> flash -> slate "PYROLYSIS // CAPTURED"
   with the ball in its Fire skin -> the ball goes back to its base skin -> a cold cyan light wave runs back over the level
   and every block the wave ate grows back -> the camera pulls far back -> the ball dives into End_Portal -> finish screen.

## Code: already done, do NOT write code
The user drops these files in before you start (they come from Claude). Only check they compiled:
`HeatWave.cs`, `HeatWaveMouth.cs`, `HeatMelter.cs` (Assets/Scripts/Level/Hazards), `PowerOnWave.cs`, `PowerSlate.cs`,
`PowerSlateProfile.cs` (Assets/Scripts/Flow/Tutorial), `PowerUnlockCeremony.cs` (Assets/Scripts/Flow),
`ElementoVisualLevelSketchere.cs` (Assets/Scripts/Level/Builders), `NeonGrid_HeatMelt.shader` (Assets/ART/Shaders/Level),
`Portal_FireCore.shader` (new, Assets/ART/Shaders/Portal).
If any script error shows in the Console: STOP and report it. Do not fix code.

## Files you may touch
- `Assets/Scenes/Levels/World1_Fire/LEVEL_TEMPLATE_BOSS.unity` (move it, see step A2) and `Assets/Scenes/Templates/LEVEL_TEMPLATE_BOSS.unity`
- `Assets/Scenes/Levels/World1_Fire/LEVEL_TEMPLATE_BOSS 1.unity` (rename it, see step A3) and `Assets/Scenes/Levels/World1_Fire/FIRE_BOSS.unity`
- `ProjectSettings/EditorBuildSettings.asset` (ONLY the 2 entries of step A4)
- New: `Assets/ART/Materials/Portal/M_Portal_FireCore.mat` (create the folder if missing)
- Edit: `Assets/Data/Ceremony/PowerSlate_Fire.asset` (texts only, step A6)
- New: `AI_CONTEXT/BOSS_CHECKLIST.md`
Nothing else. No prefab assets, no other materials, no code.

Docs to read: AI_CONTEXT/CODING_RULES.md (nothing else: everything you need is below).

---------------------------------------------------------------------------------------------------
## PART A (now)

### A1. Compile check
`unity status`, then read the Console: 0 errors. Report any warning from the files above.

### A2. Move the template to where the Builder looks
The Builder reads `Assets/Scenes/Templates/LEVEL_TEMPLATE_BOSS.unity`. Right now it sits in `Levels/World1_Fire`.
Move it with `AssetDatabase.MoveAsset` (keeps its GUID). Skip if already there.

### A3. Give FIRE_BOSS its name back
`Assets/Scenes/Levels/World1_Fire/LEVEL_TEMPLATE_BOSS 1.unity` IS the old FIRE_BOSS (a rename by accident).
Rename it to `FIRE_BOSS.unity` with `AssetDatabase.RenameAsset`. Skip if FIRE_BOSS.unity already exists (then report both).

### A4. Fix Build Settings (2 entries only, keep the order)
Today two entries point to LEVEL_TEMPLATE_BOSS. Set them back:
- entry 23 (right after `W1_L015`, before `W1_L19`) -> `Assets/Scenes/Levels/World1_Fire/FIRE_BOSS.unity`
- entry 56 (right after the second `World1_Fire/W1_L01`, before `World2_Earth/W2_L05`) -> `Assets/Scenes/Levels/World1_Fire/W1_L18.unity`
The template must NOT be in Build Settings. Use `EditorBuildSettings.scenes` (path + GUID), keep every `enabled` flag as it was.

### A5. Material M_Portal_FireCore
New material in `Assets/ART/Materials/Portal/`, shader `Elemento/Portal/FireCore`, all default values. Skip if it exists.

### A6. PowerSlate_Fire (Assets/Data/Ceremony) - texts only, colours stay
| Field | Value |
|---|---|
| Title | `PYROLYSIS // CAPTURED` |
| Title Scale | 0.75 |
| Subtitle | `COMBUSTION COMPLETE` |
| Stat Label | `MELTDOWN` |
| Stat Value / Stat Suffix | 100 / `%` |
| Callouts (4) | `EMBER // ORBITAL`, `FLAME INTEGRITY // STABLE`, `CORE CHARGE // NOMINAL`, `FLAME // ACTIVE` |
| Corner Left / Corner Right | `SYS // PWR.02` / `F-01 // CAPTURED` |
Check `Ceremony_Fire` > Slate = PowerSlate_Fire and Effects Prefab = CeremonyFX_Fire (report only, do not change).

### A7. Build the celebration kit in the TEMPLATE (`Assets/Scenes/Templates/LEVEL_TEMPLATE_BOSS.unity`)
Everything lives under the root `BossSystems` (the Builder never clears it, the HeatMelter never eats it).
Some of it already exists: keep what is there, add what is missing, set the values below.

Hierarchy to reach:
```
BossSystems
  AlertCard (exists, do not touch)
  HeatWave (exists, keep this exact name)
  HeatMelter (exists)
  BossCeremony        <- PowerUnlockCeremony + Box Collider
    CeremonyPortal    <- Quad, the portal the ball floats in
  BossPowerOnWave     <- PowerOnWave
  BossRevealView      <- empty, the far camera spot
  BossFlash           <- instance of Assets/Prefabs/Tutorial/WhiteFlash.prefab (only if the scene has no white flash yet)
```

**CeremonyPortal** (child of BossCeremony): GameObject > 3D Object > Quad. Local Position (0, 3.5, 0.5), Rotation (0, 0, 0),
Scale (6, 6, 1). REMOVE its Mesh Collider. Material `M_Portal_FireCore` (placeholder: each boss puts its own). Leave it ON.

**BossCeremony**
- Box Collider: Is Trigger ON, Center (0, 2.25, 0), Size (2.5, 4.5, 3)
- PowerUnlockCeremony:

| Field | Template value |
|---|---|
| Power | None (EVERY boss scene must set it: write this in the report) |
| Hub Lock To Open | empty |
| Message | empty |
| Show Element Look | ON |
| Back To Base Look | ON |
| Portal Root | CeremonyPortal |
| Portal Center | empty |
| Hover Offset | (0, 0) |
| Glide 0.8, Awaken 1.2, Climax 0.8, Hold 1 | |
| Exit Sequence | the LevelExitSequence on `End_Portal` (or its child) |
| Flash Group | the CanvasGroup of BossFlash (or the scene's existing white flash) |
| Profile | empty (each boss sets it) |
| Portal To Hide | empty |
| Close Distance | 15 |
| Slate Hold | 4.9 |
| Wave | BossPowerOnWave |
| Wave Delay | 0.35 |
| Reveal View | BossRevealView |
| Reveal Field Of View 42, Reveal Delay 0.7, Reveal Move Time 2.8, Reveal Hold Time 1.9 | |
| Title / Title View | empty (no title: the normal exit, ball dives into End_Portal, finish screen) |
| On Ceremony Start | + HeatWave object -> `HeatWave.CoolDown()` |

**BossPowerOnWave** (PowerOnWave): Reach 600 (placeholder), Duration 4.8, Speed Up 2.6, Front Color (0.75, 1, 1.15, 1),
Front Length 22, Front Strength 5, Prop Delay 25, Seen From Far ON.

**BossRevealView**: Rotation (0, 0, 0), placeholder position (0, 8, -120). Each boss places it.

**HeatWave** > Cool down section: Cool Time 2.5, Cool Sink 30, Rebuild Wave = BossPowerOnWave, Rebuild Lag 2.

Save the template.

### A8. Upgrade FIRE_BOSS in place (keeps its alert card and heat wave tuning)
Open `FIRE_BOSS.unity`.
1. Make the root `BossSystems` if missing. Move into it: the alert card objects, `HeatWave`, `HeatMelter`. Name check: `HeatWave` exactly.
2. REMOVE the `BossReward` component (the ceremony saves Fire now, and respects Free mode).
3. Build the same kit as A7 under BossSystems (copy the template objects or rebuild them), with these FIRE values:
   - BossCeremony > PowerUnlockCeremony: **Power = Fire**, **Profile = Ceremony_Fire**
   - CeremonyPortal material: M_Portal_FireCore
4. DELETE the old level geometry: the blocks/walls/frame under `HeatMelter` and the loose level geometry
   (`Block_1x1*`, `DashWall*`, `LevelFrame_40x14`, `ControlPrompt`). The user rebuilds the level from the Sketcher.
   NEVER delete: BossSystems and its children, LevelCore, StartPortal, End_Portal, Player, cameras, UI, Checkpoints.
   Print the list of what you deleted in the report.
5. Save.

### A9. STOP
Report Part A (format below) and write in BOSS_CHECKLIST.md: "Part A done - waiting for the user to sketch FIRE_BOSS".
The user now opens the Level Sketcher, sets World Fire, Boss ON, Scene Name FIRE_BOSS, places the HeatWave and BossCeremony
markers, and Sends to Builder (Check + Build, Update mode, FIRE_BOSS open). Wait until the user says "Part B".

---------------------------------------------------------------------------------------------------
## PART B (after the user rebuilt FIRE_BOSS from the Sketcher)

### B1. Check the build kept the boss setup
BossSystems is still there and complete (A7/A8 values unchanged), HeatWave EndX is 2 units before BossCeremony,
Ceremony Power = Fire. Right-click HeatMelter > "List what will be eaten": report the counts.

### B2. Values that depend on the level length (layout = your job)
- `L` = BossCeremony X minus the X of the left-most block of the level.
- BossPowerOnWave > Reach = L + 40.
- BossRevealView: place it so the whole level fits on screen with Field Of View 42, looking straight along +Z
  (centre X = middle of the level, Y = middle height of the level + 2, Z far enough back). Check with the ceremony's gizmo.

### B3. Play test (Play mode, then EXIT Play mode)
Race to the end (or move the player near BossCeremony with the wave already far behind) and screenshot:
1. the wave stops, fades and sinks away,
2. the ball glides into the Fire Core portal and charges,
3. flash, slate `PYROLYSIS // CAPTURED`, ball in Fire skin,
4. the ball pops back to its base skin,
5. the cyan light runs left from the portal and the eaten blocks grow back behind it (red edges cool down),
6. the camera pulls far back over the whole level, comes back, the ball dives into End_Portal, the finish screen shows.
Also: die once during the race and check the eaten blocks come back in front of the wave (no regression).
If blocks come back BEFORE the light reaches them: raise HeatWave > Rebuild Lag (try 6). If the light is too late: Duration 4.

Save. 0 new errors, 0 new warnings.

## Done when
Template in Templates with the full kit, FIRE_BOSS named back and in Build Settings, W1_L18 back in Build Settings,
the 6 play-test checks pass, Editor not in Play mode.

## Report
1. Files changed (`git status` first). 2. How to verify. 3. Inspector slots the user must wire by hand (at least:
"each new boss: Power, Profile, portal material, Reach, RevealView"). 4. Assumptions, deleted objects list, anything
unverified or surprising.