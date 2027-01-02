Template: LEVEL_TEMPLATE_SECRET
Folder: Assets/Scenes/Levels/Secret
SizeMode: Boxes

| Step | Prefab | Name | Parent | Pos | Rot | Size | Material | Set | Notes |
|---|---|---|---|---|---|---|---|---|---|
| 1.0 | @existing | LevelCore | LevelCore | (0, 0) |  |  |  | EnableStars=false; StartOnFirstInput=true; KillY=-8; KillTopY=200; LevelNumberInWorld=1 | SECRETA_L01 |
| 1.1 | @existing | DebugOverlay | LevelCore | (0, 0) |  |  |  | StartVisible=false | hide debug HUD |
| 1.2 | @existing | End_Portal | Flow | (173, 6.25) |  |  |  |  |  |
| 1.3 | @existing | StartPortal | Flow | (3.5, 0) |  |  |  |  |  |
| 1.4 | Wall_1x12 | Left wall | Environment | (-4, 18) |  | (4, 30, 2) | M_Level_Secret_Walls |  | closes the left side |
| 1.5 | Ground_20x1 | Start floor | Environment | (0, 0) |  | (13, 12, 2) | M_Level_Secret |  | safe start |
| 1.6 | Ground_20x1 | Safe pit floor | Environment | (13, -2) |  | (12, 10, 2) | M_Level_Secret |  | under the first blocks: falling costs nothing |
| 1.7 | Ground_20x1 | Floor 1 | Environment | (25, 0) |  | (18, 12, 2) | M_Level_Secret |  | spike to hop |
| 1.8 | Ground_20x1 | Safe floor 2 | Environment | (67, 5) |  | (10, 17, 2) | M_Level_Secret |  | breathe, look at the bridge |
| 1.9 | Ground_20x1 | Ledge under the bridge | Environment | (87, 0) |  | (10, 2, 2) | M_Level_Secret |  | diamond 2: only a falling block takes you there |
| 1.10 | Ground_20x1 | Way out | Environment | (102, 2) |  | (2, 2, 2) | M_Level_Secret |  | from the ledge back to the route |
| 1.11 | Ground_20x1 | Safe floor 3 | Environment | (108, 4) |  | (10, 16, 2) | M_Level_Secret |  | breathe, look at the last jumps |
| 1.12 | Ground_20x1 | Last floor | Environment | (153, 5) |  | (24, 17, 2) | M_Level_Secret |  | one travelling saw, then the portal |
| 1.13 | Wall_1x12 | End wall | Environment | (177, 18) |  | (4, 30, 2) | M_Level_Secret_Walls |  | closes the right side |
| 1.14 | CrumblingBlock | Crumble_01 | Environment | (16.5, 0.5) |  | (3, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.8; ReappearDelay=2.5 |  |
| 1.15 | CrumblingBlock | Crumble_02 | Environment | (19.5, 0.5) |  | (3, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.8; ReappearDelay=2.5 |  |
| 1.16 | CrumblingBlock | Crumble_03 | Environment | (51, 0.5) |  | (4, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.8; ReappearDelay=2.5 |  |
| 1.17 | CrumblingBlock | Crumble_04 | Environment | (60, 2.5) |  | (4, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.8; ReappearDelay=2.5 |  |
| 1.18 | CrumblingBlock | Crumble_05 | Environment | (78, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.19 | CrumblingBlock | Crumble_06 | Environment | (80, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.20 | CrumblingBlock | Crumble_07 | Environment | (82, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.21 | CrumblingBlock | Crumble_08 | Environment | (84, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.22 | CrumblingBlock | Crumble_09 | Environment | (86, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.23 | CrumblingBlock | Crumble_10 | Environment | (88, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.24 | CrumblingBlock | Crumble_11 | Environment | (90, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.25 | CrumblingBlock | Crumble_12 | Environment | (92, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.26 | CrumblingBlock | Crumble_13 | Environment | (94, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.27 | CrumblingBlock | Crumble_14 | Environment | (96, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.28 | CrumblingBlock | Crumble_15 | Environment | (98, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.29 | CrumblingBlock | Crumble_16 | Environment | (100, 4.5) |  | (2, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.4; ReappearDelay=2.5 |  |
| 1.30 | CrumblingBlock | Crumble_17 | Environment | (125, 3.5) |  | (4, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.31 | CrumblingBlock | Crumble_18 | Environment | (135, 4.5) |  | (4, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.32 | CrumblingBlock | Crumble_19 | Environment | (145, 3.5) |  | (4, 1, 2) | M_Secret_Crumble | CrumbleDelay=0.2; ReappearDelay=2.5 |  |
| 1.33 | Spike | Spike_1 | Hazards | (32.5, 0) |  |  | M_Secret_Hazard |  |  |
| 1.34 | Saw | Saw_1 | Hazards | (82, 5) |  |  | M_Secret_Hazard | Travel=(0,0,0); Speed=4 |  |
| 1.35 | Saw | Saw_2 | Hazards | (94, 5) |  |  | M_Secret_Hazard | Travel=(0,0,0); Speed=4 |  |
| 1.36 | Saw | Saw_3 | Hazards | (159, 5.5) |  |  | M_Secret_Hazard | Travel=(6,0,0); Speed=3 |  |
| 1.37 | Diamond | Diamond_1 | Collectibles | (59.5, 6.9) |  |  |  |  |  |
| 1.38 | Diamond | Diamond_2 | Collectibles | (88.5, 0.9) |  |  |  |  |  |
| 1.39 | Diamond | Diamond_3 | Collectibles | (131, 8.6) |  |  |  |  |  |
