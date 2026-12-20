# Boss Template + FIRE_BOSS Celebration Checklist

## PART A
- [x] A1. Compile check (`unity status`, Console 0 errors, report warnings from listed files)
- [x] A2. Move `LEVEL_TEMPLATE_BOSS.unity` to `Assets/Scenes/Templates/LEVEL_TEMPLATE_BOSS.unity` (already done)
- [x] A3. Rename `LEVEL_TEMPLATE_BOSS 1.unity` to `FIRE_BOSS.unity`
- [x] A4. Fix Build Settings (entry 23 -> `FIRE_BOSS.unity`, entry 56 -> `W1_L18.unity`, template not in Build Settings)
- [x] A5. Create material `Assets/ART/Materials/Portal/M_Portal_FireCore.mat` (`Elemento/Portal/FireCore`)
- [x] A6. Update `Assets/Data/Ceremony/PowerSlate_Fire.asset` texts & check `Ceremony_Fire`
- [x] A7. Build celebration kit in `Assets/Scenes/Templates/LEVEL_TEMPLATE_BOSS.unity`
- [x] A8. Upgrade `Assets/Scenes/Levels/World1_Fire/FIRE_BOSS.unity` in place and delete old level geometry
- [x] A9. Stop and report Part A

Status: Part A done - waiting for the user to sketch FIRE_BOSS

## PART B (after user sketches FIRE_BOSS)
- [x] Step 0a. Add `BossSystems/AlertCanvas` (Overlay, Sort 20, Scaler 1920x1080 Match 0, no Raycaster) & move `AlertCard` under it in BOTH `LEVEL_TEMPLATE_BOSS` and `FIRE_BOSS`
- [x] Step 0b. Verify & fix `BossCeremony` and `HeatWave.RebuildWave` wiring in `FIRE_BOSS` (all already wired properly)
- [x] B1. Check sketcher build kept boss setup, `HeatWave.EndX` = 2 before `BossCeremony`, & list `HeatMelter` targets
- [x] B2. Set level-length-dependent values (`BossPowerOnWave.Reach`, `BossRevealView`)
- [x] B3. Play test OVERHEAT alert card, death/respawn rebuild, and all 6 ceremony checks with screenshots; exit Play mode, save

Status: Part A + Part B complete (FIRE_BOSS draft verified; redo B2 Reach/BossRevealView when level grows)

## BOSS_REVEAL
- [x] R1. Compile check (`unity status`, Console 0 errors, 0 warnings from `CeremonyDarkness.cs` or `NeonGrid_HeatMelt.shader`)
- [x] R2. Wire `CeremonyDarkness` under `BossSystems` (`Player` = `CC_ELEMENTO`, `Wave` = `BossPowerOnWave`, `OnCeremonyStart` += `Dim`, `OnClimax` += `Climax`, no `TutorialLightDirector`) in `FIRE_BOSS.unity` & `W1_L16.unity`
- [x] R3. Auto Fit pull-back framing (`AutoFit = true`, `RevealFieldOfView = 42`, `FitRoots` kept, `HeatWave` outside `FitRoots`; moved `W1_L16` `PROPS/Atmosphere` to scene root per user choice; `FIRE_BOSS` `FitMargin = 8`, `W1_L16` `FitMargin = 85`)
- [x] R4. Apply R2 + R3 kit to `Assets/Scenes/Templates/LEVEL_TEMPLATE_BOSS.unity`
- [x] R5. Play-test verification & screenshots in `Recordings/BOSS_REVEAL/` (`01_play.png`..`06_next_scene.png` from `W1_L16.unity`, `05_tutorial_reveal.png` from `W0_Tutorial.unity` read-only; death/respawn, `GameSettings.Flashes = false`, Profiler 0 GC/frame from `CeremonyDarkness.LateUpdate`, Play Mode exited & `auto_tick` disabled)
- [x] R6. Final report, `BOSS_CHECKLIST.md` updated, and `AI_CONTEXT/GEMINI_SYNC.md` refreshed via `GeminiSyncExporter.ExportSilent()`

## BOSS_DEFEAT_FINALE
- [x] F1. `Assets/Scripts/Core/Sfx.cs`: appended `BossLunge` (48) and `BossExplode` (49) at end of `SfxType` with fallback mappings (`StompWarn`, `GroundPoundImpact`)
- [x] F2. `Assets/Scripts/Flow/BossDefeatFinale.cs`: modular zero-GC runtime script supporting `Implode`, `Shatter`, `InflatePop`, `GlitchDissolve`, camera-relative lens targeting, `MaterialPropertyBlock` color boost/drain, `GameSettings.Flashes` handling, and ContextMenu Play-Mode test
- [x] F3. `Assets/Scripts/Flow/PowerUnlockCeremony.cs` & `Assets/Scripts/UI/LevelHUD.cs`: added `BossFinale` & `HideHudDuringReveal`, boil hook on `Wave.Play`, gameplay HUD hide without blocking `LevelEndCard`, and direct `LevelEndCard` reveal over wide lit arena (skipping portal dive)
- [x] F4. Wired `BossSystems/BossDefeatFinale` + `BossCeremony.BossFinale` in `W1_L16.unity`, `FIRE_BOSS.unity`, and `LEVEL_TEMPLATE_BOSS.unity`
- [x] F5. Play-tested `W1_L16.unity`: captured `Recordings/BOSS_FINALE/01_boil.png`..`04_endcard_wide.png`, verified `GameSettings.Flashes = false` (`maxFlashAlpha = 0.0000`, reduced shake), and Profiler 0 GC bytes/frame across 356 frames (`BossDefeatFinale`)
- [x] F6. Exited Play Mode, disabled `auto_tick`, updated checklist, and refreshed `AI_CONTEXT/GEMINI_SYNC.md` via `GeminiSyncExporter.ExportSilent()`
