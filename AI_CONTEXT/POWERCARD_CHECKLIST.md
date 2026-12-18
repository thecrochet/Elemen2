# Power Card checklist (tick as items finish)

## Phase 1: Ion Surge
- [x] 1.0 Inventory (everything linked; optional empties: CloseAction, MoveAction, OpenSound; scripts moved into PowerCard/ by the user)
- [x] 1.1 Fonts: cause confirmed on screen, 3 card-only font assets made (user OK), M_PC_Title fixed
- [x] 1.2 Layout (frame 1480 x 914, positions measured on the reference)
- [x] 1.3 PowerCardGrid shader + material, CRT touches, boot-up sequence (PowerCardBoot)
- [x] 1.4 Rig_IonSurge blueprint (ball skin copy, DiagramLineArt, rings, arcs, no visible box)
- [x] 1.5 Data fields (StatusTitle, TitleMaterial, FooterLeft, FooterRight)
- [x] 1.6 Compile clean, play test, screenshot, Always Show back OFF

**Phase 1 approved by the user**
- [x] Render texture cleared to black at each opening (PowerDiagramRig.Begin)
- [x] Grey shape = IntroCube of the tutorial intro, seen behind the card: the area around the card is now fully dark (_DimAlpha 1)
- [x] M_PC_Ball, M_PC_Grid, M_PC_Wall deleted (Recycle Bin)
- [x] W0_Tutorial saved with the PowerCard in it (user OK)

## Phase 2: Thermal Burst (only after the user says "Phase 2")
- [x] Code written: Ball_Fire_Diagram, DiagramBurst, PowerCardBarGradient, menu "Power Card (Thermal Burst)"
- [x] test.unity made again from LEVEL_TEMPLATE_XX (user OK): Fire gate at x = -3, PowerCard, Level Number 1
- [x] Builder run, then tuned against the reference (builder in sync)
- [x] 2.1 Data + input check
- [x] 2.2 Rig_ThermalBurst
- [x] 2.3 Wire and test in test.unity (10 %, closes without a jump, 0 allocations). The ball there has Use Saved Powers OFF

**Phase 2 done - waiting for user approval**

## Notes
- W0_Tutorial had unsaved changes before this task started (not from the agent). Saved on 2026-12-18 with the user's OK.
- Shared fonts (Assets/ART/Fonts/TMP) are used by the Hub, title screen, LevelUI and Power Slate: never edit them for the card.
- Testing: setting Always Show from a script is NOT carried into Play mode. Tick it by hand, or in Play mode set it and call MakeRigs.
- The tutorial intro (IntroSequence) switches Jump off: test the card only once the controls are live.
- Colours of line materials are sRGB: HDR values shift the hue (gold = 1.3, 1.1, 0.5 gives #FFD966).
