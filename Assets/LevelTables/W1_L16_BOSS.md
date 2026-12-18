| Step | Prefab | Name | Parent | Pos | Rot | Size | Material | Set | Notes |
|---|---|---|---|---|---|---|---|---|---|
| 1.0 | @existing | LevelCore | LevelCore | (0, 0, 0) |  |  |  | EnableStars=true; StartOnFirstInput=true; ThreeStarTime=18; TwoStarTime=28; OneStarTime=56; KillY=-8; KillTopY=200 | W1_L16 |
| 1.0b | @existing | DebugOverlay | LevelCore | (0, 0, 0) |  |  |  | StartVisible=false | hide debug HUD |
| 1.1 | Wall_1x12 | Wall_1x12_1 | Environment | (455, 39, 0) |  | (2, 24, 2) | M_Level_Fire |  | Right border |
| 1.2 | Ground_20x1 | Ground_20x1_2 | Environment | (0, 2, 0) |  | (42, 2, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.3 | BouncePad | BouncePad_3 | Interactables | (386.5, 24, 0) |  |  |  | LaunchStrength=28.98; GroundPoundLaunchStrength=38.34; SideSpeedKeepTime=0.6 | Bounce off high deck |
| 1.4 | Ground_20x1 | Ground_20x1_4 | Environment | (379, 24, 0) |  | (14, 7, 2) | M_Level_Fire |  | Post-bounce spike landing |
| 1.5 | Ground_20x1 | Ground_20x1_5 | Environment | (393, 20, 0) |  | (7, 3, 2) | M_Level_Fire |  | Low bounce island |
| 1.6 | BouncePad | BouncePad_6 | Interactables | (424.5, 27, 0) |  |  |  | LaunchStrength=28.98; GroundPoundLaunchStrength=38.34; SideSpeedKeepTime=0.6 | Vault to mid canyon shelf |
| 1.7 | KillPit | KillPit_7 | Hazards | (400, 18, 0) |  | (160, 4, 8) |  | BoxCollider.m_Size=(8.5,1,4) | KillPit |
| 1.8 | Ground_20x1 | Ground_20x1_8 | Environment | (427, 25, 0) |  | (13, 2, 2) | M_Level_Fire |  | Elevated stage under 4u Finale Sky-Shaft |
| 1.9 | Wall_1x12 | Wall_1x12_9 | Environment | (427, 43, 0) |  | (2, 18, 2) | M_Level_Fire |  | Sky chimney left wall (4.5u doorway) |
| 1.10 | Wall_1x12 | Wall_1x12_10 | Environment | (434, 43, 0) |  | (2, 15, 2) | M_Level_Fire |  | Sky chimney right wall (4u gap) |
| 1.11 | Ground_20x1 | Ground_20x1_11 | Environment | (440, 29, 0) |  | (15, 12, 2) | M_Level_Fire |  | Extended exit terrace (+4u above g_mid2) |
| 1.12 | @existing | End_Portal | Flow | (496.5, 73.25, 0) |  |  |  |  | Finish |
| 1.13 | KillPit | KillPit_13 | Hazards | (373, 18, 0) |  | (24, 4, 8) |  | BoxCollider.m_Size=(4.5,1,4) | KillPit |
| 1.14 | Spike | Spike_14 | Hazards | (379, 20.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.15 | Spike | Spike_15 | Hazards | (379, 19.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.16 | Spike | Spike_16 | Hazards | (379, 18.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.17 | Slope_45 | Slope_45_17 | Environment | (393, 22, 0) | (0, 0, -90) |  | M_Level_Fire | NeonShapeMesh.WedgeSize=(4,4,2) |  |
| 1.18 | Ground_20x1 | Ground_20x1_18 | Environment | (413, 56, 0) |  | (1, 25, 2) | M_Level_Fire |  | Starter shaft right wall (4u chimney!) |
| 1.19 | CrumblingBlock | CrumblingBlock_19 | Environment | (415.5, 31.5, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.5; ReappearDelay=2.5 |  |
| 1.20 | CrumblingBlock | CrumblingBlock_20 | Environment | (414.5, 31.5, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.5; ReappearDelay=2.5 |  |
| 1.21 | CrumblingBlock | CrumblingBlock_21 | Environment | (400.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.22 | CrumblingBlock | CrumblingBlock_22 | Environment | (402.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.23 | CrumblingBlock | CrumblingBlock_23 | Environment | (403.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.24 | CrumblingBlock | CrumblingBlock_24 | Environment | (404.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.25 | Ground_20x1 | Ground_20x1_25 | Environment | (418, 51, 0) |  | (1, 14, 2) | M_Level_Fire |  | Starter shaft right wall (4u chimney!) |
| 1.26 | Ground_20x1 | Ground_20x1_26 | Environment | (419, 38, 0) |  | (5, 1, 2) | M_Level_Fire |  | Low bounce island |
| 1.27 | DashHold | DashHold_27 | Interactables | (416, 42, 0) | (0, 0, 90) |  |  | DashZone.Size=(4,4); HoldLaunchSpeed=49; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.28 | Slope_45 | Slope_45_28 | Environment | (416, 56, 0) | (0, 0, 180) |  | M_Level_Fire | NeonShapeMesh.WedgeSize=(4,4,2) |  |
| 1.29 | BouncePad | BouncePad_29 | Interactables | (425.5, 37.5, 0) |  |  |  | LaunchStrength=28.98; GroundPoundLaunchStrength=38.34; SideSpeedKeepTime=0.6 | Vault to mid canyon shelf |
| 1.30 | Ground_20x1 | Ground_20x1_30 | Environment | (413, 58, 0) |  | (79, 2, 2) | M_Level_Fire |  | Ceiling |
| 1.31 | MovingPlatform 1 | MovingPlatform 1_31 | Environment | (424, 18.5, 0) |  | (4, 1, 2) |  | Travel=(14,0,0); Speed=4; PauseAtEnds=0.4; TimeOffset=0 |  |
| 1.32 | Atom | Atom_32 | Collectibles | (438.5, 21.5, 0) |  |  |  | NoteNumber=4 |  |
| 1.33 | BouncePad | BouncePad_33 | Interactables | (438.5, 25, 0) |  |  |  | LaunchStrength=28.98; GroundPoundLaunchStrength=38.34; SideSpeedKeepTime=0.6 | Vault to mid canyon shelf |
| 1.34 | KillPit | KillPit_34 | Hazards | (424, 56, 0) |  | (24, 16, 8) |  | BoxCollider.m_Size=(4.5,1,4) | KillPit |
| 1.35 | Spike | Spike_35 | Hazards | (424, 55, 0) | (0, 0, 90) |  |  | NeonShapeMesh.Radius=1.2; NeonShapeMesh.Height=2 |  |
| 1.36 | Spike | Spike_36 | Hazards | (424, 53.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.37 | Spike | Spike_37 | Hazards | (424, 52.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.38 | Spike | Spike_38 | Hazards | (430, 55, 0) | (0, 0, -90) |  |  | NeonShapeMesh.Radius=1.2; NeonShapeMesh.Height=2 |  |
| 1.39 | Spike | Spike_39 | Hazards | (430, 53.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.40 | Spike | Spike_40 | Hazards | (430, 52.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.41 | Spike | Spike_41 | Hazards | (424.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.42 | Spike | Spike_42 | Hazards | (425.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.43 | Spike | Spike_43 | Hazards | (428.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.44 | Spike | Spike_44 | Hazards | (429.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.45 | Spike | Spike_45 | Hazards | (427, 52, 0) | (0, 0, 180) |  |  | NeonShapeMesh.Radius=1.2; NeonShapeMesh.Height=2 |  |
| 1.46 | TimeOrb | TimeOrb_46 | Flow | (419.25, 38.25, 0) |  |  |  | Seconds=0.5 |  |
| 1.47 | Ground_20x1 | Ground_20x1_47 | Environment | (423, 51, 0) |  | (1, 10, 2) | M_Level_Fire |  | Starter shaft right wall (4u chimney!) |
| 1.48 | DashBoost | DashBoost_48 | Interactables | (431.5, 40.5, 0) | (0, 0, -90) |  |  | DashZone.Size=(5,5); BoostSpeed=45; BoostTime=0.25; ExitSpeed=18 |  |
| 1.49 | Cannon | Cannon_49 | Hazards | (436, 22.75, 0) | (0, 0, 180) |  |  | Range=9; Speed=10; Interval=2; Delay=0 |  |
| 1.50 | Slope_45 | Slope_45_50 | Environment | (429, 27, 0) | (0, 0, -90) |  | M_Level_Fire | NeonShapeMesh.WedgeSize=(4,4,2) |  |
| 1.51 | Ground_20x1 | Ground_20x1_51 | Environment | (436, 34, 0) |  | (13, 2, 2) | M_Level_Fire |  | Elevated stage under 4u Finale Sky-Shaft |
| 1.52 | Slope_45 | Slope_45_52 | Environment | (453, 29, 0) |  |  | M_Level_Fire | NeonShapeMesh.WedgeSize=(4,4,2) |  |
| 1.53 | Slope_45 | Slope_45_53 | Environment | (437.13, 32.25, 0.05) | (0, 0, 180) |  | M_Level_Fire | NeonShapeMesh.WedgeSize=(2.25,2.25,2) |  |
| 1.54 | Spike | Spike_54 | Hazards | (400.5, 18, 0) |  |  |  |  |  |
| 1.55 | Spike | Spike_55 | Hazards | (401.5, 18, 0) |  |  |  |  |  |
| 1.56 | Spike | Spike_56 | Hazards | (402.5, 18, 0) |  |  |  |  |  |
| 1.57 | Spike | Spike_57 | Hazards | (403.5, 18, 0) |  |  |  |  |  |
| 1.58 | FireJet | FireJet_58 | Hazards | (435.5, 43, 0) |  |  |  | Height=12.5; OnTime=1.2; OffTime=1.6; TimeOffset=0 |  |
| 1.59 | TimeOrb_Big | TimeOrb_Big_59 | Flow | (431.25, 30.25, 0) |  |  |  | Seconds=1 |  |
| 1.60 | DashWall_Cracked | DashWall_Cracked_60 | Interactables | (423.5, 40.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.61 | Diamond | Diamond_61 | Collectibles | (448.5, 29.5, 0) |  |  |  |  |  |
| 1.62 | DashHold | DashHold_62 | Interactables | (452, 36, 0) | (0, 0, 180) |  |  | DashZone.Size=(6,4); HoldLaunchSpeed=63; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.63 | Ground_20x1 | Ground_20x1_63 | Environment | (441, 39, 0) |  | (14, 1, 2) | M_Level_Fire |  | Elevated stage under 4u Finale Sky-Shaft |
| 1.64 | DashBoost | DashBoost_64 | Interactables | (438.5, 36.5, 0) | (0, 0, 90) |  |  | DashZone.Size=(5,5); BoostSpeed=77; BoostTime=0.25; ExitSpeed=18 |  |
| 1.65 | DashBoost | DashBoost_65 | Interactables | (438.5, 53.5, 0) |  |  |  | DashZone.Size=(5,5); BoostSpeed=70; BoostTime=0.25; ExitSpeed=18 |  |
| 1.66 | KillPit | KillPit_66 | Hazards | (444, 49, 0) |  | (24, 16, 8) |  | BoxCollider.m_Size=(4.5,1,4) | KillPit |
| 1.67 | Spike | Spike_67 | Hazards | (444, 48, 0) | (0, 0, 90) |  |  | NeonShapeMesh.Radius=1.2; NeonShapeMesh.Height=2 |  |
| 1.68 | Spike | Spike_68 | Hazards | (444, 46.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.69 | Spike | Spike_69 | Hazards | (444, 45.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.70 | Spike | Spike_70 | Hazards | (450, 48, 0) | (0, 0, -90) |  |  | NeonShapeMesh.Radius=1.2; NeonShapeMesh.Height=2 |  |
| 1.71 | Spike | Spike_71 | Hazards | (450, 46.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.72 | Spike | Spike_72 | Hazards | (450, 45.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.73 | Spike | Spike_73 | Hazards | (444.5, 45, 0) | (0, 0, 180) |  |  |  |  |
| 1.74 | Spike | Spike_74 | Hazards | (445.5, 45, 0) | (0, 0, 180) |  |  |  |  |
| 1.75 | Spike | Spike_75 | Hazards | (448.5, 45, 0) | (0, 0, 180) |  |  |  |  |
| 1.76 | Spike | Spike_76 | Hazards | (449.5, 45, 0) | (0, 0, 180) |  |  |  |  |
| 1.77 | Spike | Spike_77 | Hazards | (447, 45, 0) | (0, 0, 180) |  |  | NeonShapeMesh.Radius=1.2; NeonShapeMesh.Height=2 |  |
| 1.78 | Spike | Spike_78 | Hazards | (444.5, 49, 0) |  |  |  |  |  |
| 1.79 | Spike | Spike_79 | Hazards | (445.5, 49, 0) |  |  |  |  |  |
| 1.80 | Spike | Spike_80 | Hazards | (448.5, 49, 0) |  |  |  |  |  |
| 1.81 | Spike | Spike_81 | Hazards | (449.5, 49, 0) |  |  |  |  |  |
| 1.82 | Spike | Spike_82 | Hazards | (447, 49, 0) |  |  |  | NeonShapeMesh.Radius=1.2; NeonShapeMesh.Height=2 |  |
| 1.83 | DashBoost | DashBoost_83 | Interactables | (454.5, 53.5, 0) | (0, 0, -90) |  |  | DashZone.Size=(5,5); BoostSpeed=56; BoostTime=0.25; ExitSpeed=18 |  |
| 1.84 | TimeOrb_Big | TimeOrb_Big_84 | Flow | (446.25, 42.25, 0) |  |  |  | Seconds=1 |  |
| 1.85 | Wall_1x12 | Wall_1x12_85 | Environment | (457, 56, 0) |  | (2, 12, 2) | M_Level_Fire |  | Right border |
| 1.86 | Ground_20x1 | Ground_20x1_86 | Environment | (464, 52, 0) |  | (10, 1, 2) | M_Level_Fire |  | Elevated stage under 4u Finale Sky-Shaft |
| 1.87 | Diamond | Diamond_87 | Collectibles | (469.5, 54.5, 0) |  |  |  |  |  |
| 1.88 | DashHold | DashHold_88 | Interactables | (496.63, 18.5, 0) | (0, 0, 90) |  |  | DashZone.Size=(2.75,3); HoldLaunchSpeed=215; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.89 | Wall_1x12 | Wall_1x12_89 | Environment | (499, 76, 0) |  | (1, 61, 2) | M_Level_Fire |  | Right border |
| 1.90 | Wall_1x12 | Wall_1x12_90 | Environment | (492, 77, 0) |  | (2, 55, 2) | M_Level_Fire |  | Right border |
| 1.91 | KillPit | KillPit_91 | Hazards | (472, 56, 0) |  | (80, 16, 8) |  | BoxCollider.m_Size=(4.5,1,4) | KillPit |
| 1.92 | Spike | Spike_92 | Hazards | (472, 55.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.93 | Spike | Spike_93 | Hazards | (472, 54.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.94 | Spike | Spike_94 | Hazards | (472, 53.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.95 | Spike | Spike_95 | Hazards | (472, 52.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.96 | Wall_1x12 | Wall_1x12_96 | Environment | (464, 51, 0) |  | (2, 32, 2) | M_Level_Fire |  | Right border |
| 1.97 | OneWayPlatform | OneWayPlatform_97 | Environment | (457, 39, 0) |  | (14, 1, 4) | M_OneWay_Fire |  |  |
| 1.98 | DashWall_Cracked | DashWall_Cracked_98 | Interactables | (423.5, 39.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.99 | DashWall_Cracked | DashWall_Cracked_99 | Interactables | (423.5, 38.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.100 | OneWayPlatform | OneWayPlatform_100 | Environment | (424, 42, 0) |  | (6, 1, 4) | M_OneWay_Fire |  | Mid canyon step |
| 1.101 | OneWayPlatform | OneWayPlatform_101 | Environment | (424, 46, 0) |  | (6, 1, 4) | M_OneWay_Fire |  | Mid canyon step |
| 1.102 | OneWayPlatform | OneWayPlatform_102 | Environment | (424, 49, 0) |  | (6, 1, 4) | M_OneWay_Fire |  | Mid canyon step |
| 1.103 | DashWall_Cracked | DashWall_Cracked_103 | Interactables | (442.5, 55.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.104 | DashWall_Cracked | DashWall_Cracked_104 | Interactables | (442.5, 54.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.105 | DashWall_Cracked | DashWall_Cracked_105 | Interactables | (442.5, 53.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.106 | DashWall_Cracked | DashWall_Cracked_106 | Interactables | (442.5, 52.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.107 | DashWall_Cracked | DashWall_Cracked_107 | Interactables | (442.5, 51.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.108 | DashWall_Cracked | DashWall_Cracked_108 | Interactables | (445.5, 55.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.109 | DashWall_Cracked | DashWall_Cracked_109 | Interactables | (445.5, 54.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.110 | DashWall_Cracked | DashWall_Cracked_110 | Interactables | (445.5, 53.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.111 | DashWall_Cracked | DashWall_Cracked_111 | Interactables | (445.5, 52.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.112 | DashWall_Cracked | DashWall_Cracked_112 | Interactables | (445.5, 51.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.113 | DashWall_Cracked | DashWall_Cracked_113 | Interactables | (448.5, 55.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.114 | DashWall_Cracked | DashWall_Cracked_114 | Interactables | (448.5, 54.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.115 | DashWall_Cracked | DashWall_Cracked_115 | Interactables | (448.5, 53.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.116 | DashWall_Cracked | DashWall_Cracked_116 | Interactables | (448.5, 52.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.117 | DashWall_Cracked | DashWall_Cracked_117 | Interactables | (448.5, 51.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.118 | DashWall_Cracked | DashWall_Cracked_118 | Interactables | (450.5, 55.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.119 | DashWall_Cracked | DashWall_Cracked_119 | Interactables | (450.5, 54.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.120 | DashWall_Cracked | DashWall_Cracked_120 | Interactables | (450.5, 53.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.121 | DashWall_Cracked | DashWall_Cracked_121 | Interactables | (450.5, 52.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.122 | DashWall_Cracked | DashWall_Cracked_122 | Interactables | (450.5, 51.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.123 | OneWayPlatform | OneWayPlatform_123 | Environment | (432, 47, 0) |  | (5, 1, 4) | M_OneWay_Fire |  | Mid canyon step |
| 1.124 | OneWayPlatform | OneWayPlatform_124 | Environment | (457, 35, 0) |  | (14, 1, 4) | M_OneWay_Fire |  |  |
| 1.125 | OneWayPlatform | OneWayPlatform_125 | Environment | (457, 27, 0) |  | (14, 1, 4) | M_OneWay_Fire |  |  |
| 1.126 | TimeOrb | TimeOrb_126 | Flow | (458.25, 18.25, 0) |  |  |  | Seconds=0.5 |  |
| 1.127 | OneWayPlatform | OneWayPlatform_127 | Environment | (457, 31, 0) |  | (14, 1, 4) | M_OneWay_Fire |  |  |
| 1.128 | OneWayPlatform | OneWayPlatform_128 | Environment | (457, 23, 0) |  | (14, 1, 4) | M_OneWay_Fire |  |  |
| 1.129 | OneWayPlatform | OneWayPlatform_129 | Environment | (457, 20, 0) |  | (14, 1, 4) | M_OneWay_Fire |  |  |
| 1.130 | KillPit | KillPit_130 | Hazards | (457, 16, 0) |  | (136, 3, 8) |  | BoxCollider.m_Size=(8.5,1,4) | KillPit |
| 1.131 | Ground_20x1 | Ground_20x1_131 | Environment | (491, 16, 0) |  | (8, 1, 2) | M_Level_Fire |  | Base floor |
| 1.132 | KillPit | KillPit_132 | Hazards | (494, 77, 0) |  | (20, 4, 8) |  |  |  |
| 1.133 | Spike | Spike_133 | Hazards | (494.5, 76, 0) | (0, 0, 180) |  |  |  |  |
| 1.134 | Spike | Spike_134 | Hazards | (495.5, 76, 0) | (0, 0, 180) |  |  |  |  |
| 1.135 | Spike | Spike_135 | Hazards | (496.5, 76, 0) | (0, 0, 180) |  |  |  |  |
| 1.136 | Spike | Spike_136 | Hazards | (497.5, 76, 0) | (0, 0, 180) |  |  |  |  |
| 1.137 | Spike | Spike_137 | Hazards | (498.5, 76, 0) | (0, 0, 180) |  |  |  |  |
| 1.138 | Saw | Saw_138 | Hazards | (476, 17, 0) |  |  |  | Travel=(0,9,0); Speed=3; TimeOffset=0 |  |
| 1.139 | Saw | Saw_139 | Hazards | (484, 17, 0) |  |  |  | Travel=(0,9,0); Speed=3; TimeOffset=0 |  |
| 1.140 | KillPit | KillPit_140 | Hazards | (466, 34, 0) |  | (104, 4, 8) |  |  |  |
| 1.141 | Spike | Spike_141 | Hazards | (466.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.142 | Spike | Spike_142 | Hazards | (467.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.143 | Spike | Spike_143 | Hazards | (468.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.144 | Spike | Spike_144 | Hazards | (469.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.145 | Spike | Spike_145 | Hazards | (480, 33, 0) | (0, 0, 180) |  |  | NeonShapeMesh.Radius=1.2; NeonShapeMesh.Height=2 |  |
| 1.146 | Spike | Spike_146 | Hazards | (470.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.147 | Spike | Spike_147 | Hazards | (471.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.148 | Spike | Spike_148 | Hazards | (472.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.149 | Spike | Spike_149 | Hazards | (473.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.150 | Spike | Spike_150 | Hazards | (474.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.151 | Spike | Spike_151 | Hazards | (475.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.152 | Spike | Spike_152 | Hazards | (476.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.153 | Spike | Spike_153 | Hazards | (477.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.154 | Spike | Spike_154 | Hazards | (478.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.155 | Spike | Spike_155 | Hazards | (481.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.156 | Spike | Spike_156 | Hazards | (482.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.157 | Spike | Spike_157 | Hazards | (483.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.158 | Spike | Spike_158 | Hazards | (484.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.159 | Spike | Spike_159 | Hazards | (485.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.160 | Spike | Spike_160 | Hazards | (486.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.161 | Spike | Spike_161 | Hazards | (487.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.162 | Spike | Spike_162 | Hazards | (488.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.163 | Spike | Spike_163 | Hazards | (489.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.164 | Spike | Spike_164 | Hazards | (490.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.165 | Spike | Spike_165 | Hazards | (491.5, 33, 0) | (0, 0, 180) |  |  |  |  |
| 1.166 | Saw | Saw_166 | Hazards | (478.88, 42.88, 0) |  |  |  | Travel=(0,0,0); NeonShapeMesh.Radius=9.88; SphereCollider.m_Radius=8.4; Speed=3; TimeOffset=0 |  |
| 1.167 | Spike | Spike_167 | Hazards | (466, 30.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.168 | Spike | Spike_168 | Hazards | (466, 29.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.169 | Spike | Spike_169 | Hazards | (466, 28.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.170 | Spike | Spike_170 | Hazards | (466, 27.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.171 | Spike | Spike_171 | Hazards | (466, 26.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.172 | Spike | Spike_172 | Hazards | (466, 25.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.173 | Spike | Spike_173 | Hazards | (466, 24.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.174 | Spike | Spike_174 | Hazards | (466, 23.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.175 | Spike | Spike_175 | Hazards | (466, 22.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.176 | Spike | Spike_176 | Hazards | (466, 21.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.177 | Spike | Spike_177 | Hazards | (466, 20.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.178 | Spike | Spike_178 | Hazards | (466, 19.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.179 | Spike | Spike_179 | Hazards | (492, 30.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.180 | Spike | Spike_180 | Hazards | (492, 29.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.181 | Spike | Spike_181 | Hazards | (492, 28.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.182 | Spike | Spike_182 | Hazards | (492, 27.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.183 | Spike | Spike_183 | Hazards | (492, 26.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.184 | Spike | Spike_184 | Hazards | (492, 25.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.185 | Spike | Spike_185 | Hazards | (492, 24.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.186 | Spike | Spike_186 | Hazards | (492, 23.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.187 | Spike | Spike_187 | Hazards | (492, 22.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.188 | DashWall_Cracked | DashWall_Cracked_188 | Interactables | (492.5, 21.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.189 | DashWall_Cracked | DashWall_Cracked_189 | Interactables | (492.5, 20.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.190 | DashWall_Cracked | DashWall_Cracked_190 | Interactables | (492.5, 18.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.191 | DashWall_Cracked | DashWall_Cracked_191 | Interactables | (492.5, 17.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.192 | DashWall_Cracked | DashWall_Cracked_192 | Interactables | (492.5, 16.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.193 | DashWall_Cracked | DashWall_Cracked_193 | Interactables | (493.5, 21.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.194 | DashWall_Cracked | DashWall_Cracked_194 | Interactables | (493.5, 20.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.195 | DashWall_Cracked | DashWall_Cracked_195 | Interactables | (493.5, 18.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.196 | DashWall_Cracked | DashWall_Cracked_196 | Interactables | (493.5, 17.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.197 | DashWall_Cracked | DashWall_Cracked_197 | Interactables | (493.5, 16.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.198 | DashWall_Cracked | DashWall_Cracked_198 | Interactables | (464.5, 18.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=false |  |
| 1.199 | DashWall_Cracked | DashWall_Cracked_199 | Interactables | (464.5, 17.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=false |  |
| 1.200 | DashWall_Cracked | DashWall_Cracked_200 | Interactables | (465.5, 17.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=false |  |
| 1.201 | DashWall_Cracked | DashWall_Cracked_201 | Interactables | (465.5, 18.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=false |  |
| 1.202 | Spike | Spike_202 | Hazards | (475.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.203 | Spike | Spike_203 | Hazards | (476.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.204 | Spike | Spike_204 | Hazards | (477.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.205 | Spike | Spike_205 | Hazards | (478.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.206 | Spike | Spike_206 | Hazards | (479.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.207 | Spike | Spike_207 | Hazards | (480.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.208 | Spike | Spike_208 | Hazards | (481.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.209 | Spike | Spike_209 | Hazards | (482.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.210 | Spike | Spike_210 | Hazards | (483.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.211 | Spike | Spike_211 | Hazards | (484.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.212 | Spike | Spike_212 | Hazards | (485.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.213 | Spike | Spike_213 | Hazards | (486.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.214 | Spike | Spike_214 | Hazards | (487.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.215 | Spike | Spike_215 | Hazards | (488.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.216 | Spike | Spike_216 | Hazards | (489.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.217 | Spike | Spike_217 | Hazards | (490.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.218 | Spike | Spike_218 | Hazards | (491.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.219 | Spike | Spike_219 | Hazards | (474.5, 52, 0) | (0, 0, 180) |  |  |  |  |
| 1.220 | Slope_45 | Slope_45_220 | Environment | (460.13, 56.25, 0.05) | (0, 0, 180) |  | M_Level_Fire | NeonShapeMesh.WedgeSize=(2.25,2.25,2) |  |
| 1.221 | Slope_45 | Slope_45_221 | Environment | (463.5, 39, 0) |  |  | M_Level_Fire | NeonShapeMesh.WedgeSize=(1,1,2) |  |
| 1.222 | Spike | Spike_222 | Hazards | (427, 23.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.223 | Spike | Spike_223 | Hazards | (427, 24.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.224 | Spike | Spike_224 | Hazards | (427, 25.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.225 | Ground_20x1 | Ground_20x1_225 | Environment | (160.5, 2, 0) |  | (10, 2, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.226 | LevelCameraBounds | LevelCameraBounds_226 | Flow | (262, 67.25, 0) |  |  |  | Scale=(588,195.5,10) |  |
| 1.227 | ElementGate _Fire | ElementGate _Fire_227 | Interactables | (30.75, 3.5, 0) |  |  |  |  |  |
| 1.228 | Diamond | Diamond_228 | Collectibles | (443.5, 29.5, 0) |  |  |  |  |  |
| 1.229 | Ground_20x1 | Ground_20x1_229 | Environment | (184.5, 2, 0) |  | (6, 2, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.230 | Ground_20x1 | Ground_20x1_230 | Environment | (204.5, 2, 0) |  | (6, 2, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.231 | Ground_20x1 | Ground_20x1_231 | Environment | (224.5, 2, 0) |  | (6, 2, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.232 | CameraZone | CameraZone_232 | Flow | (75, 4.5, 0) |  |  |  | BoxCollider.m_Size=(40,21,10); ChangeDistance=true; CameraDistance=22; ChangeOffset=true; TargetOffset=(0,0,0); BlendTime=.1 |  |
| 1.233 | CameraZone | CameraZone_233 | Flow | (120, 4.75, 0) |  |  |  | BoxCollider.m_Size=(50,21,10); ChangeDistance=true; CameraDistance=55; ChangeOffset=true; TargetOffset=(0,0,0); BlendTime=.1 |  |
| 1.234 | CameraZone | CameraZone_234 | Flow | (170, 4.5, 0) |  |  |  | BoxCollider.m_Size=(50,21,10); ChangeDistance=true; CameraDistance=90; ChangeOffset=true; TargetOffset=(0,0,0); BlendTime=.1 |  |
| 1.235 | CameraZone | CameraZone_235 | Flow | (212.75, 4.5, 0) |  |  |  | BoxCollider.m_Size=(35.5,21,10); ChangeDistance=true; CameraDistance=90; ChangeOffset=true; TargetOffset=(0,0,0); BlendTime=.1 |  |
| 1.236 | Ground_20x1 | Ground_20x1_236 | Environment | (367, 19, 0) |  | (6, 2, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.237 | Ground_20x1 | Ground_20x1_237 | Environment | (371, 28, 0) |  | (1, 3, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.238 | Ground_20x1 | Ground_20x1_238 | Environment | (101.5, 2, 0) |  | (45, 2, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.239 | DashHold | DashHold_239 | Interactables | (56.25, 3.5, 0) |  |  |  | DashZone.Size=(2,2); HoldLaunchSpeed=182; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.240 | KillPit | KillPit_240 | Hazards | (194, 150, 0) |  | (56, 23, 8) |  |  |  |
| 1.241 | KillPit | KillPit_241 | Hazards | (214, 150, 0) |  | (56, 23, 8) |  |  |  |
| 1.242 | KillPit | KillPit_242 | Hazards | (234, 150, 0) |  | (56, 23, 8) |  |  |  |
| 1.243 | KillPit | KillPit_243 | Hazards | (254, 150, 0) |  | (56, 23, 8) |  |  |  |
| 1.244 | KillPit | KillPit_244 | Hazards | (274, 150, 0) |  | (56, 23, 8) |  |  |  |
| 1.245 | KillPit | KillPit_245 | Hazards | (294, 150, 0) |  | (56, 23, 8) |  |  |  |
| 1.246 | KillPit | KillPit_246 | Hazards | (313.5, 150, 0) |  | (56, 23, 8) |  |  |  |
| 1.247 | KillPit | KillPit_247 | Hazards | (170, 150, 0) |  | (56, 23, 8) |  |  |  |
| 1.248 | Ground_20x1 | Ground_20x1_248 | Environment | (233, 10, 0) |  | (1, 5, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.249 | Ground_20x1 | Ground_20x1_249 | Environment | (245, 3, 0) |  | (10, 1, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.250 | DashHold | DashHold_250 | Interactables | (232, 4, 0) |  |  |  | DashZone.Size=(2,2); HoldLaunchSpeed=53; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.251 | DashHold | DashHold_251 | Interactables | (248, 4, 0) | (0, 0, 90) |  |  | DashZone.Size=(2,2); HoldLaunchSpeed=53; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.252 | Ground_20x1 | Ground_20x1_252 | Environment | (245, 11, 0) |  | (1, 5, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.253 | ElevatorPlatform | ElevatorPlatform_253 | Environment | (251, 19, 0) |  | (4, 1, 2) |  | Mode=Elevator; Travel=(42,0,0); Speed=6; StartDelay=0; AtEnd=ReturnWhenEmpty; ReturnDelay=1; ReturnSpeed=0 |  |
| 1.254 | Ground_20x1 | Ground_20x1_254 | Environment | (311, 19, 0) |  | (10, 2, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.255 | @existing | StartPortal | Flow | (0.75, 2, 0) |  |  |  |  | Spawn |
| 1.256 | DashHold | DashHold_256 | Interactables | (322, 20.5, 0) |  |  |  | DashZone.Size=(2,2); HoldLaunchSpeed=108; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.257 | Ground_20x1 | Ground_20x1_257 | Environment | (348, 19, 0) |  | (8, 2, 2) | M_Level_Fire |  | Safe spawn into Electricity portal & open runway |
| 1.258 | HeatWave | HeatWave_258 | Hazards | (-20.5, 0, 0) |  |  |  | HeatWaveLook.Active=B_ShardWall; StartDelay=0; DefaultSpeed=15; DefaultIntensity=0; CatchUpGap=35; CatchUpSpeed=150; RestartGap=16; EndX=1110; SpeedZones[0].FromX=245; SpeedZones[0].Speed=5; SpeedZones[0].Intensity=0; SpeedZones[1].FromX=250; SpeedZones[1].Speed=10; SpeedZones[1].Intensity=1; SpeedZones[2].FromX=295; SpeedZones[2].Speed=18; SpeedZones[2].Intensity=0; SpeedZones[3].FromX=371; SpeedZones[3].Speed=15; SpeedZones[3].Intensity=0.45; SpeedZones[4].FromX=408; SpeedZones[4].Speed=2; SpeedZones[4].Intensity=1; SpeedZones[5].FromX=423; SpeedZones[5].Speed=7; SpeedZones[5].Intensity=0.65; SpeedZones[6].FromX=446; SpeedZones[6].Speed=8; SpeedZones[6].Intensity=0; SpeedZones[7].FromX=466; SpeedZones[7].Speed=4; SpeedZones[7].Intensity=0 |  |
| 1.259 | CameraZone | CameraZone_259 | Flow | (27.5, 4.5, 0) |  |  |  | BoxCollider.m_Size=(55,21,10); ChangeDistance=true; CameraDistance=90; ChangeOffset=true; TargetOffset=(0,0,0); BlendTime=.1 |  |
| 1.260 | DashHold | DashHold_260 | Interactables | (298, 20, 0) |  |  |  | DashZone.Size=(2,2); HoldLaunchSpeed=53; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.261 | DashWall_Cracked | DashWall_Cracked_261 | Interactables | (125.5, 2.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.262 | DashWall_Cracked | DashWall_Cracked_262 | Interactables | (125.5, 3.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.263 | DashWall_Cracked | DashWall_Cracked_263 | Interactables | (127.5, 4.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.264 | DashWall_Cracked | DashWall_Cracked_264 | Interactables | (127.5, 5.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.265 | DashWall_Cracked | DashWall_Cracked_265 | Interactables | (120.5, 6.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.266 | DashWall_Cracked | DashWall_Cracked_266 | Interactables | (120.5, 7.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.267 | DashWall_Cracked | DashWall_Cracked_267 | Interactables | (199.5, 3.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.268 | DashWall_Cracked | DashWall_Cracked_268 | Interactables | (199.5, 4.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.269 | DashWall_Cracked | DashWall_Cracked_269 | Interactables | (199.5, 5.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.270 | DashWall_Cracked | DashWall_Cracked_270 | Interactables | (199.5, 6.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.271 | DashWall_Cracked | DashWall_Cracked_271 | Interactables | (199.5, 7.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.272 | DashWall_Cracked | DashWall_Cracked_272 | Interactables | (295.5, 21.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.273 | DashWall_Cracked | DashWall_Cracked_273 | Interactables | (295.5, 20.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.274 | DashWall_Cracked | DashWall_Cracked_274 | Interactables | (295.5, 19.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.275 | DashWall_Cracked | DashWall_Cracked_275 | Interactables | (295.5, 18.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.276 | KillPit | KillPit_276 | Hazards | (254, 18, 0) |  | (4, 60, 8) |  |  |  |
| 1.277 | DashWall_Cracked | DashWall_Cracked_277 | Interactables | (199.5, 8.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.278 | Spike | Spike_278 | Hazards | (254, 17.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.279 | Spike | Spike_279 | Hazards | (254, 16.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.280 | Spike | Spike_280 | Hazards | (254, 15.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.281 | Spike | Spike_281 | Hazards | (254, 14.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.282 | Spike | Spike_282 | Hazards | (254, 13.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.283 | Spike | Spike_283 | Hazards | (254, 12.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.284 | Spike | Spike_284 | Hazards | (254, 11.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.285 | Spike | Spike_285 | Hazards | (254, 10.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.286 | Spike | Spike_286 | Hazards | (254, 9.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.287 | Spike | Spike_287 | Hazards | (254, 8.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.288 | Spike | Spike_288 | Hazards | (254, 7.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.289 | Spike | Spike_289 | Hazards | (254, 6.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.290 | Spike | Spike_290 | Hazards | (254, 5.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.291 | Spike | Spike_291 | Hazards | (254, 4.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.292 | Spike | Spike_292 | Hazards | (254, 3.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.293 | CameraZone | CameraZone_293 | Flow | (253, 18.5, 0) |  |  |  | BoxCollider.m_Size=(44,49,10); ChangeDistance=true; CameraDistance=32; ChangeOffset=true; TargetOffset=(0,0,0); BlendTime=.1 |  |
| 1.294 | CameraZone | CameraZone_294 | Flow | (369.38, 39, 0) |  |  |  | BoxCollider.m_Size=(188.75,89.5,10); ChangeDistance=true; CameraDistance=90; ChangeOffset=true; TargetOffset=(0,0,0); BlendTime=.1 |  |
| 1.295 | CrumblingBlock | CrumblingBlock_295 | Environment | (401.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.296 | CrumblingBlock | CrumblingBlock_296 | Environment | (405.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.297 | CrumblingBlock | CrumblingBlock_297 | Environment | (407.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.298 | CrumblingBlock | CrumblingBlock_298 | Environment | (408.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.299 | CrumblingBlock | CrumblingBlock_299 | Environment | (409.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.300 | CrumblingBlock | CrumblingBlock_300 | Environment | (406.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.301 | CrumblingBlock | CrumblingBlock_301 | Environment | (410.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.302 | CrumblingBlock | CrumblingBlock_302 | Environment | (412.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.303 | CrumblingBlock | CrumblingBlock_303 | Environment | (413.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.304 | CrumblingBlock | CrumblingBlock_304 | Environment | (414.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.305 | CrumblingBlock | CrumblingBlock_305 | Environment | (411.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.306 | CrumblingBlock | CrumblingBlock_306 | Environment | (415.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.307 | CrumblingBlock | CrumblingBlock_307 | Environment | (417.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.308 | CrumblingBlock | CrumblingBlock_308 | Environment | (418.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.309 | CrumblingBlock | CrumblingBlock_309 | Environment | (419.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.310 | CrumblingBlock | CrumblingBlock_310 | Environment | (416.5, 24, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.311 | DashHold | DashHold_311 | Interactables | (198, 6, 0) |  |  |  | DashZone.Size=(2,2); HoldLaunchSpeed=26; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.312 | DashHold | DashHold_312 | Interactables | (250.5, 16.5, 0) |  |  |  | DashZone.Size=(3,3); HoldLaunchSpeed=26; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.313 | DashHold | DashHold_313 | Interactables | (250.5, 13.5, 0) |  |  |  | DashZone.Size=(3,3); HoldLaunchSpeed=26; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.314 | DashHold | DashHold_314 | Interactables | (250.5, 10.5, 0) |  |  |  | DashZone.Size=(3,3); HoldLaunchSpeed=26; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.315 | DashHold | DashHold_315 | Interactables | (250.5, 7.5, 0) |  |  |  | DashZone.Size=(3,3); HoldLaunchSpeed=26; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.316 | DashHold | DashHold_316 | Interactables | (250.5, 4.5, 0) |  |  |  | DashZone.Size=(3,3); HoldLaunchSpeed=26; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.317 | DashHold | DashHold_317 | Interactables | (460.5, 18, 0) |  |  |  | DashZone.Size=(7,2); HoldLaunchSpeed=50; HoldLaunchTime=0.25; HoldExitSpeed=18; HoldMaxTime=4 |  |
| 1.318 | DashWall_Cracked | DashWall_Cracked_318 | Interactables | (492.5, 19.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.319 | DashWall_Cracked | DashWall_Cracked_319 | Interactables | (493.5, 19.5, 0) |  |  |  | BreakableByDash=true; BreakableByGroundPound=false; HitsToBreak=1; ChainReaction=true |  |
| 1.320 | Wall_1x12 | Wall_1x12_320 | Environment | (474, 19.75, 0) |  | (1, 4, 2) | M_Level_Fire |  | Right border |
| 1.321 | ElevatorPlatform | ElevatorPlatform_321 | Environment | (473, 16.5, 0) |  | (2, 1, 2) |  | Mode=Elevator; Travel=(0,6,0); Speed=4; StartDelay=0.15; AtEnd=ReturnWhenEmpty; ReturnDelay=1; ReturnSpeed=0 |  |
| 1.322 | ElevatorPlatform | ElevatorPlatform_322 | Environment | (480, 20.5, 0) |  | (4, 1, 2) |  | Mode=Elevator; Travel=(0,6,0); Speed=4; StartDelay=0.15; AtEnd=ReturnWhenEmpty; ReturnDelay=1; ReturnSpeed=0 |  |
| 1.323 | ElevatorPlatform | ElevatorPlatform_323 | Environment | (488, 28.25, 0) |  | (4, 1, 2) |  | Mode=Elevator; Travel=(0,-13.5,0); Speed=4; StartDelay=0.15; AtEnd=ReturnWhenEmpty; ReturnDelay=1; ReturnSpeed=0 |  |
| 1.324 | Spike | Spike_324 | Hazards | (492, 31.5, 0) | (0, 0, 90) |  |  |  |  |
| 1.325 | Spike | Spike_325 | Hazards | (466, 31.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.326 | Spike | Spike_326 | Hazards | (466, 32.5, 0) | (0, 0, -90) |  |  |  |  |
| 1.327 | CrumblingBlock | CrumblingBlock_327 | Environment | (416.5, 31.5, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.5; ReappearDelay=2.5 |  |
| 1.328 | CrumblingBlock | CrumblingBlock_328 | Environment | (421.5, 31.5, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.5; ReappearDelay=2.5 |  |
| 1.329 | CrumblingBlock | CrumblingBlock_329 | Environment | (420.5, 31.5, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.5; ReappearDelay=2.5 |  |
| 1.330 | CrumblingBlock | CrumblingBlock_330 | Environment | (419.5, 31.5, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.5; ReappearDelay=2.5 |  |
| 1.331 | CrumblingBlock | CrumblingBlock_331 | Environment | (417.5, 31.5, 0) |  | (1, 1, 2) |  | CrumbleDelay=0.5; ReappearDelay=2.5 |  |
| 1.332 | OneWayPlatform | OneWayPlatform_332 | Environment | (414, 35, 0) |  | (8, 1, 4) | M_OneWay_Fire |  |  |
| 1.333 | OneWayPlatform | OneWayPlatform_333 | Environment | (414, 38, 0) |  | (8, 1, 4) | M_OneWay_Fire |  |  |
| 1.334 | CameraZone | CameraZone_334 | Flow | (484.5, 38.88, 0) |  |  |  | BoxCollider.m_Size=(41,89.25,10); ChangeDistance=true; CameraDistance=105; ChangeOffset=true; TargetOffset=(0,0,0); BlendTime=.1 |  |
