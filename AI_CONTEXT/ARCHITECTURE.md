# Architecture (Verified Project Reference)

Scripts live under `Assets/Scripts/`. Third-party KCC (`Assets/ThirdParty/KCC` / `KinematicCharacterController`) and `Legacy` folders are out of scope.

## Template Scene & 7-Container Standard
- **Template Scene:** `Assets/Scenes/Templates/LEVEL_TEMPLATE.unity` (always duplicate this exact file for new levels; boss levels use `LEVEL_TEMPLATE_BOSS.unity` in the same folder; never search for other template scenes).
- **7 Root Containers (Every playable level organizes root GameObjects cleanly at `Z = 0`):**
  1. `LevelCore` (existing from template: `Player` with `CC_ELEMENTO` / `BallVisuals` / `KinematicCharacterMotor`, `CameraRig`, `LevelManager`, `RespawnManager`, `Vfx`, `Sfx`, `LevelUI`, `DebugOverlay`, kill pits)
  2. `Environment` (foundation blocks and platforms)
  3. `Interactables` (gates, walls, pads, dash zones, orbs)
  4. `Hazards`
  5. `Collectibles` (`Diamond`, `Atom` — each with unique scene ID)
  6. `Checkpoints` (`Checkpoint` / `CheckPoint` — max 1 per level per `DESIGN.md`)
  7. `Flow` (`StartPortal`, `End_Portal`, `CameraZone`, `CameraZone_Wide`, `CameraZone_Climb`, `CameraZone_Tight`, `TutorialSIgn_*` — note capital `I` in prefab filenames)
- **Prefab Warning:** Two `DashWall` prefabs exist. Always use the one in `Level/Interactables/`, never `Level/Platforms/`.
- **Clean Runtime Presentation:** Ensure `DebugOverlay.StartVisible = false` and `PlayerLab.ShowPanel = false` / `MixPowers = false` on `LevelCore`.
- **Automated Validator:** `Assets/Scripts/Debug/ElementoLevelValidator.cs` runs 11 automated scene checks (`Elemento > Validate Current Level`).

## Block Sizing
`NeonBlock` length = `Size` x `CellSize`. `CellSize` is 1 on `Ground_20x1`, `Ceiling_20x1`, `Wall_1x12` and `Block_1x1`, and 0.5 on `Ledge_8x1` (so `Size.x = 16` is an 8 u ledge). Read `CellSize` on any other block before sizing it; never change it.

## Prefab Catalog (from the repo, Dec 5 2026)
- `Assets/PREFABS/LEVEL/Hazards/`: `Saw`, `SpinArm`
- `Assets/PREFABS/Managers/`: `LevelManager`, `RespawnManager`, `Sfx`
- `Assets/Prefabs/LEVEL/Hazards/`: `DataShards_Drift`, `DataShards_Stream`, `MemoryLeak`
- `Assets/Prefabs/LEVEL/Hazards/Variants/`: `MemoryLeak_Small`
- `Assets/Prefabs/LEVEL/Interactables/`: `CoolantPool`, `GustLane`, `IcePad`, `Orb_Air`, `Orb_Earth`, `Orb_Fire`, `Orb_Water`, `UpdraftFan`, `VaporPad`
- `Assets/Prefabs/LEVEL/Interactables/Variants/`: `CoolantPool_Float`
- `Assets/Prefabs/LEVEL/Platforms/`: `ConveyorPanel`, `ShipCannon`
- `Assets/Prefabs/LEVEL/Platforms/Variants/`: `ConveyorPanel_Wall`
- `Assets/Prefabs/Level/Flow/`: `Atom`, `CameraZone`, `CheckPoint`, `Diamond`, `End_Portal`, `SecretDoor`, `StartPortal`, `TutorialSign`
- `Assets/Prefabs/Level/Flow/Variants/`: `CameraZone_Climb`, `CameraZone_Tight`, `CameraZone_Wide`, `TutorialSIgn_Dash`, `TutorialSIgn_Glide`, `TutorialSIgn_Gravity`, `TutorialSIgn_GroundPound`, `TutorialSIgn_Jump`, `TutorialSign_Run`
- `Assets/Prefabs/Level/Foundation/`: `Block`, `Block_1x1`, `Ceiling_20x1`, `Ground_20x1`, `KillPit`, `Ledge_8x1`, `LevelFrame_40x14`, `Slope_45`, `Wall_1x12`
- `Assets/Prefabs/Level/Foundation/Variants/`: `Block_Cyan`, `Block_Green Variant`, `Block_Magenta Variant`, `Slope_45_Large`, `Slope_45_Left`
- `Assets/Prefabs/Level/Hazards/`: `Cannon`, `FireJet`, `LavaLeaper`, `Spike`, `StompBlock`
- `Assets/Prefabs/Level/Hazards/Variants/`: `Cannon_Fast`, `Cannon_Up`, `FireJet_Down`, `FireJet_Left`, `FireJet_Long`, `FireJet_Right`, `LavaLeaper_Ceiling`, `LavaLeaper_Fast`, `LavaLeaper_Tall`, `Saw_Fast`, `Saw_Slow`, `SpikeRow_6`, `SpikeRow_6_Pyramid`, `SpikeRow_Down`, `SpikeRow_Left`, `SpikeRow_Right`, `Spike_Down`, `Spike_Left`, `Spike_Pyramid Variant`, `Spike_Right`
- `Assets/Prefabs/Level/Interactables/`: `BouncePad`, `CrackedBlocks_4x4`, `DashBoost`, `DashCharge`, `DashHold`, `DashLane_UP`, `DashWall`, `DashWall_ChainRow 1`, `DashWall_Cracked`, `DashZone`, `ElementGate_Base`, `GroundPoundChainRow 2`
- `Assets/Prefabs/Level/Interactables/Variants/`: `BouncePad_Mega`, `BouncePad_Mini`, `CrackBlock`, `DasWall_weak`, `DashBoost_Fast`, `DashBoost_Left`, `DashBoost_Long`, `DashBoost_Up`, `DashWall_DashOnly`, `DashWall_PoundOnly`, `DashWall_Tough`, `ElementGate _Fire`, `ElementGate_Aether`, `ElementGate_Air`, `ElementGate_Earth`, `ElementGate_Water`
- `Assets/Prefabs/Level/Platforms/`: `CrumblingBlock`, `DashWall`, `IceSurface`, `MovingPlatform 1`, `OneWayPlatform`
- `Assets/Prefabs/Level/Platforms/Variants/`: `OneWayPlatform_Large`, `OneWayPlatform_Short`
- `Assets/Prefabs/Managers/`: `DebugOverlay`, `GameManager`, `LevelCore`, `Vfx`
- No `EarthHoverPad` prefab in these folders: create it with `GameObject > Elemento > Level > Earth Hover Pad`.

## Tutorial (`Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity`)
- Built from `LEVEL_TEMPLATE` in step T1 of `TUTORIAL_BRIEF.md`. `00_Tutorial.unity` and `Old_Tutorial.unity` are old versions: never edit them.
- Flow scripts in `Assets/Scripts/Flow/`: `IntroSequence`, `GridReveal`, `PowerUnlockCeremony`, `TutorialBuilders` (menus `GameObject > Elemento > Flow > Tutorial Intro / Grid Reveal Trigger`).

## Hub exceptions (`HUB.unity`)
- 3D scene: `IsSideScroller = false` on the Player; no `LevelManager`, no `LevelLoadout`; many checkpoints allowed.
- Wall jump comes from base Electricity, not Water.
- Scripts in `Assets/Scripts/Hub/`: `HubLock` (opens and saves), `HubContact` (Touch / GroundPound / Dash), `HubSocketGlow` (dim to lit chip),
  `GravityShaft` (Water power only inside; sets the hub loadout with `CC_ELEMENTO.SetLoadout`), `HubPortal` (trigger that opens the level list of its
  `WorldData`), `LevelSelectTerminal` (the level list), `HubArrival` (where the ball lands after a level: its `Returns` list), `HubLightDirector` (dark / lit hub),
  `StarGate` (secret doors, in Chips). Prefabs in `Assets/Prefabs/Hub/`, world assets in `Assets/Data/Worlds/` (`World_Earrth` is spelled that way).
- Scene folders (empty objects at the root, position 0, scale 1, always active). Put a new hub object in the right one, never loose at the root:
  `HubSystems` (player, camera, respawn, sound, effects), `HubUI` (screens and menus), `HubLighting` (volume, dark / lit, void fade), `Lobby` (centre, skin shop, main shaft),
  `World_Fire` / `World_Earth` / `World_Air` / `World_Water` / `World_Aether` (portal, return point, lock, contact, interior, unlock shot and shafts of that world).
- `HUB_LAYOUT`, `HUB_BG_PROPS` (and `HUB_RACES`, if it exists) STAY at the scene root: their builders only look there. If `HUB_LAYOUT` is moved,
  the next Build Layout makes a second hub on top of the first. Do not edit inside them by hand.
- Never put a new object inside `Fire_Interior`, `Earth_Interior`, `Air_Interior` or `Water_Interior`: `HubSocketGlow` dims everything in them.

## Core Systems & Managers
- `Core/LevelManager` (`IResettable`): level clock, best time (`BestTime_<sceneName>`), level finish, scene loading (`NextSceneName` or next build index).
- `Core/RespawnManager`: 0.25 s respawn delay, `KillY` / `KillTopY`, commits/resets every `IResettable` at start and checkpoints.
- `Core/Vfx`: singleton playing `FX_<VfxType>` children by enum (22 ball effects + tinted one-shots). Keep one active instance per scene.
- `Core/Sfx`: about 85 `SfxType` events with fallback logic.
- `PowerUpType` (file at `Assets/Scripts/PowerUpType.cs`, not in Core): ordered enum `Fire = 0, Air = 1, Earth = 2, Water = 3, None = 4, Aether = 5` (append only).
- `Core/LevelLoadout` & `PowerMask`: scene loadout mask (`AllowedPowers`, `freeMode`, `unlockAll`) intersected with permanent `PowerSave` (`Unlocked_Powers`).

## Player & Camera
- `Player/CC_ELEMENTO`: KCC controller (`IsSideScroller = true`, `Z = 0`). States: `Default`, `Dashing`, `GroundPound`, `Dead`, `Finished`, `Held`, `Cable`. Supports Jump, Double Jump, Fire Dash (with block momentum), Earth Ground Pound (with Mario slam through stacked breakables), Wall Jump (base Electricity, not Water) & Water Gravity Flip, Air Glide, Slope Climb, One-Way Drop-Through, `GiveRecharge`, and `LaunchFromPadSlamOnly`.
- `Player/BallVisuals`: rests in Base Spark (or Aether), morphs into element material during moves (`MoveStarted` + state morphing), dims when air charges are spent, pulses on recharge.
- `Camera/CameraZoneBlender`: blends Cinemachine 3 Position Composer settings between `CameraZone` triggers.

## UI cards (freeze the game while up)
- `UI/SystemAlertCard` (boss intro, `AlertGrid` shader) and `UI/CabinetMenu` (pause/archive terminal menu; pages include CONTROLS and SECTORS = `UI/SectorsPanel`, the progress of each world).
- `UI/PowerCard/PowerCard`: "NEW POWER" card, opens on `ElementGate.NewPowerCrossed` the first time per save file for each power
  (`PowerCardSave`). Freezes time + level clock, Jump closes it (unfreeze in `LateUpdate`). One `PowerCardData` asset per power
  (`Assets/Data/PowerCards/`), each pointing to a diagram rig prefab (`PowerDiagramRig` + `DiagramArc` / `DiagramSpinner` /
  `DiagramCrosshair`) filmed into `RT_PowerDiagram`. Charge % = Fixed Charge or `LevelManager.LevelNumberInWorld` / `LevelsInWorld`.
  Prefabs in `Assets/Prefabs/UI/PowerCard/`, builder `GameObject > Elemento > UI > Power Card`.

## Level Builders, Layers & Input
- `NeonBlock`: procedural mesh + collider builder (`Anchor`: `TopLeft` on ground/ledge/one-way, `Center` on `DashWall`/moving/crumbling). Resize via whole-number `NeonBlock.Size`, never root `Transform.localScale`.
- **Layers & Tags:** Default (0), Player (3), Destructible (6), Hazard (7), Interactable (8). **Zero custom tags**—never create or assign custom tags; scripts identify objects by component/interface.
- **Save files:** `Core/Save/SaveFile` = 3 files, each with a backup; `SaveFile.LookAt(n)` reads another file. Options stay in `PlayerPrefs`. The files page is in `MainMenu`.
- **Save Keys (`SaveFile`):** `BestTime_<sceneName>`, `Stars_<sceneName>` (best Chips 0-3), `Diamond_<sceneName>_<id>`, `Atom_<sceneName>_<id>`, `Note_<number>`, `Shop_*`, `Unlocked_Powers`, `HubOpen_<id>`, `PowerCard_<Element>` (1 = that power's card was seen).