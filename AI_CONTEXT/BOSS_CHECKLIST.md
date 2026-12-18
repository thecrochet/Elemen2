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
- [ ] B1. Check sketcher build kept boss setup & list HeatMelter targets
- [ ] B2. Set level-length-dependent values (`BossPowerOnWave.Reach`, `BossRevealView`)
- [ ] B3. Play test all 6 ceremony checks + death/respawn check, exit Play mode, save
