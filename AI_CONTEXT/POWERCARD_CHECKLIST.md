# Power Card checklist (tick as items finish)

## Phase 1: Ion Surge
- [x] 1.0 Inventory (everything linked; optional empties: CloseAction, MoveAction, OpenSound; scripts moved into PowerCard/ by the user)
- [x] 1.1 Fonts: cause confirmed on screen, 3 card-only font assets made (user OK), M_PC_Title fixed
- [x] 1.2 Layout (frame 1480 x 914, positions measured on the reference)
- [x] 1.3 PowerCardGrid shader + material, CRT touches, boot-up sequence (PowerCardBoot)
- [x] 1.4 Rig_IonSurge blueprint (ball skin copy, DiagramLineArt, rings, arcs, no visible box)
- [x] 1.5 Data fields (StatusTitle, TitleMaterial, FooterLeft, FooterRight)
- [x] 1.6 Compile clean, play test, screenshot, Always Show back OFF

**Phase 1 done - waiting for user approval**

## Phase 2: Thermal Burst (only after the user says "Phase 2")
- [ ] 2.1 Data + input check
- [ ] 2.2 Rig_ThermalBurst
- [ ] 2.3 Wire and test in test.unity

## Notes
- W0_Tutorial had unsaved changes before this task started (not from the agent). Do not save the scene for Phase 1.
- Shared fonts (Assets/ART/Fonts/TMP) are used by the Hub, title screen, LevelUI and Power Slate: never edit them for the card.
- Testing: setting Always Show from a script is NOT carried into Play mode. Tick it by hand, or in Play mode set it and call MakeRigs.
- The tutorial intro (IntroSequence) switches Jump off: test the card only once the controls are live.
- Colours of line materials are sRGB: HDR values shift the hue (gold = 1.3, 1.1, 0.5 gives #FFD966).
