# Elemento — Full-Codebase Performance, Determinism & Shader Audit

**Scope:** Read-only static audit of all **228** active `.cs` scripts under `Assets/Scripts/` and all **60** active shader files (**57** `.shader` + **3** `.hlsl`) under `Assets/ART/Shaders/` (excluding `Legacy/` and `ThirdParty/`).  
**Standards:** `AI_CONTEXT/CODING_RULES.md`, Unity 6 (6000.3) URP 17.3, WebGL2 / GLSL ES 3.00, New Input System, 0.5 s instant in-place respawn.

---

## 1. Per-Frame GC Allocations & Hot-Path Violations (`Update`, `FixedUpdate`, `LateUpdate`, KCC Callbacks)

### 1.1 Per-Frame Allocations, PlayerPrefs Marshaling, Physics & Shader Hot-Paths

| Severity | File:Line | Symbol / Loop | Violation | 1-Line Fix |
|---|---|---|---|---|
| **High** | `Assets/Scripts/Hub/HubStarCounter.cs:93,98` | `Update()` → `Refresh()` → `LevelManager.GetTotalSavedStars()` | Polls `LevelManager.GetTotalSavedStars()` (`Assets/Scripts/Core/LevelManager.cs:171-184`) **every frame** while visible in `HUB`, iterating `SceneManager.sceneCountInBuildSettings` (~20 scenes), allocating `Path.GetFileNameWithoutExtension` + `"Stars_" + sceneName` strings and calling `PlayerPrefs.GetInt` ~20×/frame. | Cache the total in `Start()` / `OnEnable()` and refresh only when returning from a level or closing `LevelSelectTerminal`. |
| **High** | `Assets/Scripts/Level/Hazards/HeatMelter.cs:135-137,314-342` | `LateUpdate()` → `Measure()` → `PictureRenderers()` | For every unbitten piece within `LookAhead` (`40f`) of `HeatWave.MeltX`, allocates `new List<Renderer>()` (`:316`) + `GetComponentsInChildren<Renderer>(false)` array (`:317`) (and `GetComponentsInChildren<Collider>(false)` at `:338` if `!has`) **every frame**. | Cache each `Piece`'s `Renderer[]`/`Collider[]` once in `BuildPiece()`, or skip `Measure()` on static pieces. |
| **High** | `Assets/Scripts/Core/GameSettings.cs:8-40` | `Master`, `SfxVolume`, `Music`, `ShowTimer`, `Flashes` getters | Every property `get` calls `PlayerPrefs.GetInt(...)` directly with zero in-memory cache; called **every frame** by `ElementoMusicEngine.Update()` (`:710,818`), `LevelHUD.Update()` (`:66`), `MusicVolume.Update()` (`:23`), `CabinetMenu.Blink()` (`:542`), and `MainMenu.Blink()` (`:360,364`). | Back each setting with a `static` cached field loaded lazily (with `SubsystemRegistration` reset) and updated in `set`. |
| **Medium** | `Assets/Scripts/Player/GlideSail.cs:317,383-384,504` | `LateUpdate()` → `UpdateTrailSettings()` → `ReadSkinColor()` | `UpdateTrailSettings(want)` runs **before** `if (_open <= 0f) return;` (`:319`), so `ReadSkinColor()` calls `_skin.HasProperty(SkinColorProperty)` and `_skin.GetColor(SkinColorProperty)` with raw string `"_RimColor"` and `SetPropertyBlock` on 3 trails **every frame**, even when not gliding. | Cache `Shader.PropertyToID(SkinColorProperty)` on `Awake`/`OnValidate` and skip `UpdateTrailSettings`/`SetPropertyBlock` when `_open <= 0f && !want`. |
| **Medium** | `Assets/Scripts/Player/CC_ELEMENTO.cs:3012,3017,3051,3081` | `IsColliderValidForCollisions()`, `OnMovementHit()` | KCC queries `IsColliderValidForCollisions` on every candidate collider per sweep/step, calling `coll.TryGetComponent(out CacheBlock)` and `coll.TryGetComponent(out OneWayPlatform)` twice per collider; `OnMovementHit` calls `GetComponentInParent<ConveyorPanel>()` (`:3051`) every air wall-contact step and `GetComponentInParent<DestructibleObject>()` (`:3081`) during dashes. | Fast-reject by layer/static tagless check or cache last-seen collider (`_lastCheckedCollider`) before `TryGetComponent`/`GetComponentInParent`. |
| **Medium** | `Assets/Scripts/Level/Hazards/IcicleShard.cs:257` | `FixedUpdate()` → `Fly()` | After `Physics.SphereCastNonAlloc` (`:249`), calls `Hits[i].collider.GetComponentInParent<CC_ELEMENTO>()` inside the hit loop on every falling physics step. | Check `Hits[i].collider.gameObject.layer == 3` (`Player`) or compare against a cached player reference before `GetComponentInParent`. |
| **Medium** | `Assets/Scripts/Shop/ShopTerminal.cs:340-341` | `Update()` → `SpinPreview()` | Calls `_previewMaterial.HasProperty("_ExtraTime")` and `SetFloat("_ExtraTime", ...)` using an uncached string literal every frame while the shop UI is open. | Cache `private static readonly int ExtraTimeId = Shader.PropertyToID("_ExtraTime");`. |
| **Medium** | `Assets/Scripts/Level/Flow/Atom.cs:157,165` & `Assets/Scripts/Level/Flow/Diamond.cs:143,151` | `SetVisible()` (pickup & `ResetObject`) | Allocates `Renderer[]` via `GetComponentsInChildren<Renderer>(true)` and `Collider[]` via `GetComponents<Collider>()` on every pickup and respawn; `Update()` also polls `LevelManager.Instance.IsFinished` every frame while uncollected/held. | Cache `_renderers` and `_colliders` arrays once in `Awake()`. |
| **Low** | `Assets/Scripts/Camera/CameraBoundsClamp.cs:73` | `PostPipelineStageCallback()` → `ClampToBounds()` | Calls `LevelCameraBounds.Find(lookPoint)` every frame when `BoundsOverride == null` (iterates static list, zero heap alloc, slight linear scan if multiple bounds exist). | Cache the active `LevelCameraBounds` when `Contains(lookPoint)` stays true and re-query only on exit. |
| **Low** | `Assets/Scripts/Hub/HubLightDirector.cs:195-201` | `LateUpdate()` → `FindEngine()` | If `_engine == null`, calls `FindFirstObjectByType<ElementoMusicEngine>()` once per second (`_nextEngineSearch` throttle). | Subscribe or resolve via `ElementoMusicEngine.Instance` instead of scene-wide `FindFirstObjectByType`. |
| **Low** | `Assets/Scripts/Audio/ElementoMusicEngine.cs:890-894,919-922` | `Update()` → `SamplePlayerSpeed()` → `FindPlayerIfNeeded()` | When `PlayerTransform == null` (e.g. menus or scenes without a `"Player"`-tagged object), calls `GameObject.FindWithTag("Player")` and `GameObject.Find("Player")` once per second. | Cache `CC_ELEMENTO` / skip player search in scenes without a player after initial lookup or check `LevelManager.Instance?.Player`. |
| **Low** | `Assets/Scripts/UI/CabinetMenu.cs:435,967` & `Assets/Scripts/UI/MainMenu.cs:282,415` | `Update()` → `SelectedButton()` | Calls `selected.GetComponent<Button>()` every frame while `Page.Options` is open. | Cache `_lastSelectedGo` / `_lastSelectedBtn` and only call `GetComponent<Button>()` when `currentSelectedGameObject` changes. |
| **Low** | `Assets/Scripts/Level/Hazards/PolarityPanel.cs:188` | `FixedUpdate()` → `Refresh()` → `SetLook()` | Calls `BandShapes[i].TryGetComponent(out MeshRenderer renderer)` whenever lit state toggles. | Cache `MeshRenderer[]` once in `Awake()`. |
| **Low** | `Assets/Scripts/Level/Hazards/Hazard.cs:20` | `OnTriggerEnter()` | Uncached `GetComponent<Collider>()` on lethal trigger when `HitEffect != null`. | Cache `_collider` in `Awake()`. |
| **Low** | `Assets/Scripts/Hub/LevelSelectTerminal.cs:252-305` | `Update()` → `Redraw()` | Rebuilds rich-text terminal string (`ColorUtility.ToHtmlStringRGB`, `+=`, `Substring`, `PadRight`) every `CursorBlink` (`0.4 s`) while terminal is open. | Acceptable while paused (`Time.timeScale == 0`), or cache static row strings and append only cursor toggle. |

**Clean hot-path highlights (verified):**
- Zero `System.Linq` in any runtime script (`Assets/Scripts/Level/Builders/` and `Assets/Scripts/Hub/Editor/HubDarkBuilder.cs` are all `#if UNITY_EDITOR`).
- Zero `SendMessage` / `BroadcastMessage` calls anywhere in the project.
- Zero `Camera.main` calls inside `Update` / `FixedUpdate` / `LateUpdate` (`TimeBonusHud.cs:291` caches it lazily on first pickup; `DressingDoFFocus.cs:58` caches in `Awake`; `CameraView.cs:11` and `PowerUnlockCeremony.cs:748` are one-shot).
- Zero per-frame non-`NonAlloc` physics queries (`CacheBlock.cs:724` `Physics.OverlapBox` is inside `#if UNITY_EDITOR` `OnDrawGizmosSelected`; `ShipCannon.cs:170` `Physics.BoxCastAll` runs once in `Start()`; `CC_ELEMENTO.cs:2406` and `IcicleShard.cs:249` use `NonAlloc` variants).

### 1.2 Unguarded `Debug.Log*` Calls Outside `#if UNITY_EDITOR` / `DebugOverlay`
- **No unconditional per-frame `Debug.Log*` calls** exist in `Update`/`FixedUpdate`/`LateUpdate`.
- **Guarded by opt-in flag:** `Assets/Scripts/Level/Interactables/BouncePad.cs:158-160` (`if (LogContacts) Debug.Log(...)` with string concatenation in `OnTriggerEnter`).
- **Startup / missing-wiring warnings in shipping runtime** (outside `#if UNITY_EDITOR` and `DebugOverlay`/`DebugRespawnPoint`/`PlayerLab`):
  - `Assets/Scripts/Audio/ElementoMusicEngine.cs:218` (`Awake`, string interpolation)
  - `Assets/Scripts/Core/LevelLoadout.cs:47` (`Awake`), `Assets/Scripts/Camera/CameraZoneBlender.cs:57` (`Get`)
  - `Assets/Scripts/Level/Flow/Atom.cs:70`, `DashZone.cs:96`, `TimeOrb.cs:90`
  - `Assets/Scripts/Level/Hazards/Cannon.cs:64`, `DataShards.cs:64`, `HeatWaveMouth.cs:52`, `IcicleShard.cs:117`
  - `Assets/Scripts/Level/Interactables/RechargeOrb.cs:84`
  - `Assets/Scripts/Level/Platforms/CacheBlock.cs:208,214`, `CrumblingBlock.cs:111`, `ShipCannon.cs:123`
  - `Assets/Scripts/Player/GlideSail.cs:251,255`, `HeldOrbDots.cs:127`
  - `Assets/Scripts/Props/ForegroundFade.cs:61`, `PropGenerator.cs:44`, `PropSparkBurst.cs:29`
  - `Assets/Scripts/Shop/ShopPortal.cs:42`, `ShopTerminal.cs:86`
  - `Assets/Scripts/UI/ArchiveMediaWindow.cs:135,136,287`, `CabinetMenu.cs:249`, `CoreChipTriangle.cs:350`, `LevelEndCard.cs:228`, `TimeBonusHud.cs:120`, `PowerCard.cs:183`, `PowerDiagramRig.cs:36`
  - `Assets/Scripts/Flow/`: `CutsceneVideo.cs:93,105`, `IntroSequence.cs:211,409`, `PowerUnlockCeremony.cs:287,696,700,726,759`, `TitleFrame.cs:44`, `TitleReveal.cs:130,138,160`, `TitleScreen.cs:148`, `AmbientMotes.cs:165`, `Boot.cs:28`, `CalloutPrompt.cs:107`, `DustPlumes.cs:162`, `ElectricArcs.cs:121`, `HesitationHint.cs:75`, `HorizonGlow.cs:43`, `IntroCube.cs:124`, `MusicFlash.cs:150`, `PowerSlate.cs:135`, `ShellShatter.cs:39`, `TutorialLightDirector.cs:132`, `TutorialMusic.cs:77`
  - `Assets/Scripts/Hub/`: `HubCameraFlip.cs:26`, `HubLandslide.cs:25`, `HubMotes.cs:60`, `HubPortal.cs:18`

---

## 2. Determinism (`IResettable`) & Input / Lifecycle Safety

### 2.1 `IResettable` Audit Across All `Assets/Scripts/Level/` Scripts

| Folder | Script | Stateful During Run? | `IResettable` + `Register`/`Unregister`? | Findings / Partial Reset Paths |
|---|---|---|---|---|
| **Air** | `AirCurrent.cs` (`GustLane`, `UpdraftFan` inherit) | Yes (`_time`, `IsBlowing`) | Yes (`Start`/`OnDestroy`) | Complete (`_time = _committedTime; UpdateRhythm()`). |
| **Flow** | `Atom.cs`, `Diamond.cs`, `TimeOrb.cs` | Yes (`_held`/`_taken`, visibility) | Yes (`Start`/`OnDestroy`) | Complete (minor: `CollectEffect` particle burst is not stopped/cleared on respawn). |
| **Flow** | `CameraZone.cs` | Snap-on-respawn | Yes (`Start`/`OnDestroy`) | Complete (`SnapCameraToPlayer()`). |
| **Flow** | `DashZone.cs` | **Yes** (`PlayerInside` bool `:78`) | **No** | **Missing:** Teleporting out on death skips `OnTriggerExit`, leaving `PlayerInside == true` until re-entry/exit. |
| **Flow** | `TutorialSign.cs` | **Yes** (`_inside`, `_alpha`, `Label.color`) | **No** | **Missing:** Dying inside trigger leaves `_inside == true` / label visible until re-entry/exit. |
| **Flow** | `Checkpoint`, `LevelCameraBounds`, `LevelGoal`, `LevelStart`, `LevelExitSequence` | Stateless or end-of-level one-shot | N/A | Expected. |
| **Hazards** | `HeatWaveShardWall.cs` | **Yes** (`_jagClock`, `_offsets[]`, `_shardCycle[]`) | **No** | **Non-deterministic (High):** `HeatWave.EdgeX()` reads `ForwardOffsetAt()` (`_offsets[]`) for the lethal front (`HeatWave.cs:291`), yet `_jagClock` advances with `Time.deltaTime` (`:131`, ignoring `LevelManager.IsClockRunning`) and is never saved/reset on respawn (`UpdateShards` also uses `Time.time`). |
| **Hazards** | `HeatWave.cs` | Yes (`_restartX`/`MeltX`, `Surge`, `Intensity`, `CurrentSpeed`) | Yes (`Start`/`OnDestroy`) | **Partial:** `ResetObject()` (`:444-453`) does not reset `CurrentSpeed`, does not stop/clear `Embers` or `SurgeRoar`, and waits a frame to refresh feedback. |
| **Hazards** | `HeatMelter.cs` | Yes (`_pieces` `Bite`, `EatenByMe`, `BurstDone`) | No (derived from `HeatWave.MeltX`) | **Edge case:** `_quiet` (`:126`) only sets if `Abs(front - _lastFront) > 5f`; dying within 5 u of `_restartX` can trigger un-suppressed restore/pop logic. |
| **Hazards** | `HeatWaveMouth.cs` | Yes (`_followVelocity`, Y position) | **No** | Visual-only follower; `_followVelocity` and Y position are not snapped on respawn. |
| **Hazards** | `RotatingSaw.cs` | Yes (`_time`, `_body.position`, `Visual`) | Yes (`Start`/`OnDestroy`) | **Partial:** `ResetObject()` (`:144-147`) only resets `_time = _committedTime`; does not snap `transform.position` / `_body.position = GetPosition()`, so `RigidbodyInterpolation.Interpolate` (`:71`) sweeps/interpolates from the death position on respawn frame 1. |
| **Hazards** | `SpinArm.cs` | Yes (`_time`, `_body.rotation`, `BladeVisual`) | Yes (`Start`/`OnDestroy`) | **Partial:** `ResetObject()` (`:183-186`) only resets `_time = _committedTime`; does not snap `_body.rotation` / `transform.rotation`, causing `RigidbodyInterpolation.Interpolate` (`:78`) sweep on respawn. |
| **Hazards** | `StompBlock.cs` | Yes (`_time`, `_warning`, `_shaking`, `_impactPlayed`, `_warnPlayed`, `Visual`, `_mover`) | Yes (`Start`/`OnDestroy`) | **Partial:** `ResetObject()` (`:246-249`) only resets `_time = _committedTime`; does not clear `_warning`/`_shaking`/`_impactPlayed`/`_warnPlayed`, `Visual.localPosition`, `ImpactEffect`, or call `_mover.SetPosition(...)`. |
| **Hazards** | `Cannon.cs` | Yes (`_time`, `_lastShot`, `_slots`/`_live`, `_wasBroken`) | Yes (`Start`/`OnDestroy`) | **Partial:** `UpdateProjectiles(true)` sets `_slots[j].position` (`:221`) instead of `_bodies[j].position` (interpolated RB), `_wasBroken` is not reset, and `ShootEffect` is not cleared. |
| **Hazards** | `MemoryLeak.cs` | Yes (`_time`, `_dead`, visuals) | Yes (`Start`/`OnDestroy`) | **Partial:** `ResetObject()` (`:196-201`) does not stop/clear `BreakEffect`. |
| **Hazards** | `DataShards`, `FireJet`, `IcicleShard`, `LaserBeam`, `LavaLeaper`, `PolarityPanel`, `RotatingBeam` | Yes | Yes (`Start`/`OnDestroy`) | Complete. |
| **Hazards** | `Hazard.cs`, `HeatProof.cs` | Stateless | N/A | Expected (minor: `Hazard.HitEffect` not cleared on respawn). |
| **Interactables** | `BouncePad.cs` | Yes (`_gone`, `_timer`, visuals) | Yes (`Start`/`OnDestroy`) | **Partial:** `ResetObject()` (`:286-290`) does not stop/clear `LaunchEffect`/`GroundPoundLaunchEffect`/`DebrisEffect`/`ReturnEffect`. |
| **Interactables** | `ElementGate.cs` | Yes (`_flashTimer`, `HasRunElectricity`) | Conditional (`GrantsWallJump`) | **Partial:** Only registers when `GrantsWallJump == true` (`:78-87`); `_flashTimer` and `CrossEffect` are not reset on respawn. |
| **Interactables** | `DestructibleObject.cs`, `RechargeOrb.cs` | Yes | Yes (`Start`/`OnDestroy`) | Complete (minor: one-shot bursts not cleared on respawn). |
| **Interactables** | `ClimbSlope`, `GravityPad`, `WaterZone` | Stateless | N/A | Expected. |
| **Platforms** | `MovingPlatform.cs` | Yes (`_time`, `_state`, `_progress`, `_mover`, visuals) | Yes (`Start`/`OnDestroy`) | **Partial:** `ResetObject()` (`:563-587`) does not immediately call `_mover.SetPosition(...)` to snap the `PhysicsMover` on respawn, nor stop `StartEffect`/`ArriveEffect`. |
| **Platforms** | `CrumblingBlock.cs` | Yes (`_state`, `_timer`, visuals) | Yes (`Start`/`OnDestroy`) | **Partial:** `ResetObject()` (`:227-230`) does not stop/clear `CrumbleEffect`. |
| **Platforms** | `CacheBlock.cs`, `ShipCannon.cs` (owns `ShipPlatform`) | Yes | Yes (`Start`/`OnDestroy`) | Complete (`ShipCannon.Teleport()` calls `Mover.SetPosition`). |
| **Platforms** | `ConveyorPanel`, `IceSurface`, `OneWayPlatform` | Stateless | N/A | Expected. |

### 2.2 Legacy `UnityEngine.Input` Verification
- **PASS (0 occurrences):** Across all 228 active `.cs` files, there are **zero** uses of legacy `UnityEngine.Input`. All runtime input uses `UnityEngine.InputSystem`.

### 2.3 Event Subscription, `InputAction` & `Time.timeScale` Lifecycle Leaks
- **High — `Assets/Scripts/Flow/Title/TitleScreen.cs:226-232, 466-493`:** `LockInput()` disables `Player`'s shared `InputActionReference` actions, and `UnlockInput()` is called in `HandOver()` (`:428`) but **NOT in `OnDestroy()` (`:226-232`)**. Destroying the scene mid-title leaves player controls disabled across scenes. (`GameplayCamera.StandbyUpdate` and `_axis.enabled` are also only restored in `HandOver()`.)
- **Medium — `Assets/Scripts/Camera/VideoSceneTransition.cs:12`:** Subscribes `videoPlayer.loopPointReached += OnVideoFinished;` in `Start()` with **no `-=`** in `OnDisable()`/`OnDestroy()`.
- **Medium — `Assets/Scripts/Flow/CutsceneVideo.cs:101-102`:** Subscribes inline lambdas to `_video.loopPointReached` and `_video.errorReceived` with **no `-=`**.
- **Medium — `Assets/Scripts/Flow/IntroSequence.cs:411-412, 454-455, 496, 753-757`:** `Skip()` (`:496`) calls `StopAllCoroutines()`, bypassing the unsubscribe lines (`:454-455`) at the end of `PlayVideo()`, and `OnDestroy()` does not unsubscribe either.
- **Medium — `Assets/Scripts/UI/PowerCard/PowerCard.cs:634` & `Assets/Scripts/UI/SystemAlertCard.cs:416`:** Both set `_unfreezeNow = true` in `Update()` and defer `Release()` (`Time.timeScale = 1f` + re-enabling `_move`) to `LateUpdate()`. Their `OnDestroy()` guards (`_state == State.Open` / `_closeTime < 0f`) miss this 1-frame closing window; if destroyed mid-frame, `Time.timeScale` remains `0f` and `_move` remains disabled.
- **Low — `Assets/Scripts/UI/CabinetMenu.cs:468` & `Assets/Scripts/UI/SystemAlertCard.cs:254-259`:** Both write `Time.timeScale = 1f` unconditionally in `LateUpdate()` on close without checking if another modal overlay (`PowerCard` / `ShopTerminal` / `CabinetMenu`) is still open underneath.
- **Low — `Assets/Scripts/Hub/GravityShaft.cs:24-30`:** Static state (`Shafts`, `_applied`, `_waterAllowed`, `_returning`) lacks a `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` reset for fast Play Mode reloads without domain reload.

---

## 3. Custom URP HLSL Shader & SRP Batcher Audit

**Summary across 57 `.shader` + 3 `.hlsl` files:**
- **SRP Batcher Failures:** **3 shaders** (`OrbCore.shader`, `PropCityCarpet.shader`, `PropFGBlurred.shader`) omit `CBUFFER_START(UnityPerMaterial)` in their second `DepthOnly` pass.
- **Legacy Pipeline Tags / Includes:** **0** `CGPROGRAM` / `UnityCG.cginc` / `tex2D` files. However, **6** UI/Title shaders omit `"RenderPipeline" = "UniversalPipeline"` in `Tags`, and **`Portal_FireCore.shader:62`** includes `Legacy/PortalLegacyCommon.hlsl`.
- **WebGL2 / GLSL ES 3.00 Risks:** **2** shaders call `fwidth()` inside divergent non-uniform branches (`HubGravityShaft.shader:92,100`, `PropCityCarpet.shader:135-209`); **10+** shaders call unguarded `pow(x, y)` where `x` can hit `0.0` (risking `NaN` in GLSL ES 3.00 + Bloom propagation); **8** shaders call `atan2(0, 0)` without epsilon guard.
- **UI Time-Scale Rule (`CODING_RULES.md` §36):** `AlertGrid.shader` and `PowerCardGrid.shader` properly use `_CardTime`/`_FlowTime`. `HeatEdge.shader` uses `_Time.y` (safe while HeatWave is active at `timeScale = 1`, freezes if paused).

### 3.1 All 57 `.shader` Files

| Shader | Path | SRP Batcher OK? | WebGL2 Risks | Notes |
|---|---|---|---|---|
| `Elemento/Ball/Aether` | `Assets/ART/Shaders/Ball/Ball_Aether.shader` | Yes | `pow(saturate(...),2)` L84; `pow(1-facing, _RimPower)` in `ComposeGlass` (0 base) | Very expensive `frag`: `Layer` x2 (2x `Voronoi3` 27 cells + 27-cell loop L90-114 + `fbm3`). No `Fallback`. |
| `Elemento/Ball/Air` | `Assets/ART/Shaders/Ball/Ball_Air.shader` | Yes | `atan2(y,x)` L70 (`0,0`); `pow` in `ComposeGlass` | High cost: `Layer` x2 (2x `Spiral` + `fbm3`). No `Fallback`. |
| `Elemento/Ball/BaseSpark` | `Assets/ART/Shaders/Ball/Ball_BaseSpark.shader` | Yes | `pow` in `ComposeGlass` | Mod-high: `Layer` x2 (`fbm3` + 5-iter loop L85). No `Fallback`. |
| `Elemento/Ball/BaseSpark Diagram` | `Assets/ART/Shaders/Ball/Ball_BaseSpark_Diagram.shader` | Yes | `pow` in `ComposeGlass` | Uses `_DiagramTime` L90/124 (UI-safe). No `Fallback`. |
| `Elemento/Ball/Broken` | `Assets/ART/Shaders/Ball/Ball_Broken.shader` | Yes | `pow` L138, L196 (0 base) | High cost: `Shell` x2 (`Voronoi3` + `noise3` + `fbm3`). No `Fallback`. |
| `Elemento/Ball/Christmas_GlassShell` | `Assets/ART/Shaders/Ball/Ball_Christmas_GlassShell.shader` | Yes | `pow(1-NdotV, _FresnelPower)` L208, L224; `UNITY_MATRIX_M` | Mod cost (`SampleShellSnow` x2). Has `FallBack Off` L255. |
| `Elemento/Ball/Christmas_SnowmanGlobe` | `Assets/ART/Shaders/Ball/Ball_Christmas_SnowmanGlobe.shader` | Yes | `pow(1-NdotV, _FresnelPower)` L381; `UNITY_MATRIX_M` | **Extreme cost:** 48-step `[loop]` raymarch L304 + 4x `CalcNormal` + 6-step snow loop. `FallBack Off` L395. |
| `Elemento/Ball/Christmas_TreeGlobe` | `Assets/ART/Shaders/Ball/Ball_Christmas_TreeGlobe.shader` | Yes | `pow` L412; `atan2(z,x)` L369 (no eps); `UNITY_MATRIX_M` | **Extreme cost:** 48-step `[loop]` raymarch L317 + 4x `CalcNormal` + 7-step snow loop. `FallBack Off` L439. |
| `Elemento/Ball/Earth` | `Assets/ART/Shaders/Ball/Ball_Earth.shader` | Yes | `pow` in `ComposeGlass` | High cost: `ShellLayer` x2 (`Voronoi3`) + 4x `fbm3` in `RockCore` L94-98. No `Fallback`. |
| `Elemento/Ball/Fire` | `Assets/ART/Shaders/Ball/Ball_Fire.shader` | Yes | `pow` in `ComposeGlass` | High cost: `Layer` x2 (`Voronoi3` + `noise3` + `fbm3`). No `Fallback`. |
| `Elemento/Ball/Fire Diagram` | `Assets/ART/Shaders/Ball/Ball_Fire_Diagram.shader` | Yes | `pow` in `ComposeGlass` | Uses `_DiagramTime` L81. High cost (`Layer` x2). No `Fallback`. |
| `Elemento/Ball/Skin` | `Assets/ART/Shaders/Ball/Ball_Skin.shader` | Yes | `pow(saturate(...),8)` L102; `pow` in `ComposeGlass` | Uses `_Time.y + _ExtraTime` L71. `Layer` x2; styles 2/4 run `Voronoi3`/`fbm3`. No `Fallback`. |
| `Elemento/Ball/Water` | `Assets/ART/Shaders/Ball/Ball_Water.shader` | Yes | `pow(saturate(...),16)` L83; `pow` in `ComposeGlass` | High cost: `Layer` x2 (`Voronoi3` + `fbm3`). No `Fallback`. |
| `Elemento/Gate/ElementGate` | `Assets/ART/Shaders/Gate/ElementGate.shader` | Yes | `atan2` L241, L272 (`0,0`) | Mod cost (`_ELEMENT_EARTH` 3x3 `Cells`; `_FIRE` `Fbm`). No `Fallback`. |
| `Elemento/Hub/HubAurora` | `Assets/ART/Shaders/Hub/HubAurora.shader` | Yes | `pow(saturate(1-y), 1.6)` L98 | Cheap 1D `Noise`. No `Fallback`. |
| `Elemento/Hub/HubConductorPad` | `Assets/ART/Shaders/Hub/HubConductorPad.shader` | Yes | `atan2(p.x, p.y)` L80 (`0,0`) | Cheap SDF. `fwidth` under uniform `_Arrow`. No `Fallback`. |
| `Elemento/Hub/HubCrack` | `Assets/ART/Shaders/Hub/HubCrack.shader` | Yes | None significant | **High cost:** Un-unrolled 3x3 (L90) + 5x5 (L101) = 34 iters in `frag`. No `Fallback`. |
| `Elemento/HubGravityShaft` | `Assets/ART/Shaders/Hub/HubGravityShaft.shader` | Yes | **`fwidth(dist)` inside divergent `if (i.capness > 0.5)`** L92, L100 | Derivative artifact risk at cap rim. No `Fallback`. |
| `Elemento/Hub/HubLine` | `Assets/ART/Shaders/Hub/HubLine.shader` | Yes | `pow(run, 6)` L82 | Cheap. No `Fallback`. |
| `Elemento/Coolant` | `Assets/ART/Shaders/Level/Coolant.shader` | Yes | `clip(depth)` L71 in `Transparent`; `pow` L74; `UNITY_MATRIX_M` | `clip` disables early-Z. No `Fallback`. |
| `Elemento/CrackOverlay` | `Assets/ART/Shaders/Level/CrackOverlay.shader` | Yes | None significant (`fwidth` under uniform `_Stage`) | **High cost:** 34-iter un-unrolled loop L155-192, runs **twice (68 iters)** when `_Stage > 3` L230. No `Fallback`. |
| `Elemento/DashZone` | `Assets/ART/Shaders/Level/DashZone.shader` | Yes | `pow(sx, 5)` L141 | Cheap. No `Fallback`. |
| `Elemento/ElevatorArrow` | `Assets/ART/Shaders/Level/ElevatorArrow.shader` | Yes | None significant | Mod-low: `[unroll(4)]` loop L158. No `Fallback`. |
| `Elemento/NeonGrid` | `Assets/ART/Shaders/Level/NeonGrid.shader` | Yes | `FRONT_FACE_TYPE`/`IS_FRONT_VFACE` (safe) | Mod cost when `_ElementoDark > 0.5` (3x 8-iter loops L217,232,248). No `Fallback`. |
| `Elemento/NeonGridHeatMelt` | `Assets/ART/Shaders/Level/NeonGrid_HeatMelt.shader` | Yes | `clip(...)` L367 in `Transparent`; `FRONT_FACE_TYPE` | Moderate math. No `Fallback`. |
| `Elemento/NeonShape` | `Assets/ART/Shaders/Level/NeonShape.shader` | Yes | `FRONT_FACE_TYPE` (safe) | Cheap. No `Fallback`. |
| `Elemento/OrbCore` | `Assets/ART/Shaders/Level/OrbCore.shader` | **NO** (`DepthOnly` L126-163 omits `UnityPerMaterial`) | `pow(1-saturate(...), _RimPower)` L101 | **Breaks SRP Batcher** on multi-pass depth prepass. No `Fallback`. |
| `Elemento/OrbMist` | `Assets/ART/Shaders/Level/OrbMist.shader` | Yes | None | Cheap. No `Fallback`. |
| `EKA87/NeonLine` | `Assets/ART/Shaders/Level/TeaserNeonLine.shader` | Yes | `pow(across, 4)` L42 | Very cheap. No `Fallback`. |
| `Elemento/NeonParticle` | `Assets/ART/Shaders/Particles/NeonParticle.shader` | Yes | None | Cheap 2D SDFs. No `Fallback`. |
| `Elemento/Player/GlideSail` | `Assets/ART/Shaders/Player/GlideSail.shader` | Yes | `pow(1-nDotV, _FresnelPower)` L143, `pow` L168 | Uses `Lighting.hlsl` (`GlossyEnvironmentReflection`, `GetMainLight`). `FallBack Off` L192. |
| `Elemento/Player/GlideTrail` | `Assets/ART/Shaders/Player/GlideTrail.shader` | Yes | `pow(saturate(across), _CoreSharpness)` L73 | Very cheap. `FallBack Off` L82. |
| `Elemento/Player/HeldOrbDot` | `Assets/ART/Shaders/Player/HeldOrbDot.shader` | Yes | None | Very cheap. No `Fallback`. |
| `Elemento/Portal/FireCore` | `Assets/ART/Shaders/Portal/Portal_FireCore.shader` | Yes | `atan2(p.y, p.x)` L130 (`0,0`); `pow` L165 (`>=0.2`) | **Includes `Legacy/PortalLegacyCommon.hlsl` L62!** Mod cost (`LoopFbm` x3). No `Fallback`. |
| `Elemento/Portal/Frame` | `Assets/ART/Shaders/Portal/Portal_Frame.shader` | Yes | `atan2` L127 (`0,0`); `pow(1-behind, _PulseLength)` L129 | Mod-low: 6-iter unrolled loop L136. No `Fallback`. |
| `Elemento/Portal/TunnelWall` | `Assets/ART/Shaders/Portal/Portal_TunnelWall.shader` | Yes | None | Cheap. No `Fallback`. |
| `Elemento/Props/CityCarpet` | `Assets/ART/Shaders/Props/PropCityCarpet.shader` | **NO** (`DepthOnly` L247-283 omits `UnityPerMaterial`) | **`fwidth` inside divergent `surfType` branches** L135,143,169,187,196,209 | **Breaks SRP Batcher** + WebGL2 divergent `fwidth`. No `Fallback`. |
| `Elemento/Props/DustMotes` | `Assets/ART/Shaders/Props/PropDustMotes.shader` | Yes | None | Cheap (`EvalMoteLayer` x2). No `Fallback`. |
| `Elemento/Props/FGBlurred` | `Assets/ART/Shaders/Props/PropFGBlurred.shader` | **NO** (`DepthOnly` L95-131 omits `UnityPerMaterial`) | `pow(1-saturate(...),2)` L84 | **Breaks SRP Batcher** on multi-pass depth prepass. No `Fallback`. |
| `Elemento/Props/NodeFlare` | `Assets/ART/Shaders/Props/PropNodeFlare.shader` | Yes (`"DisableBatching"="True"` L18) | `UNITY_MATRIX_M` L62-64 | Cheap billboard star. No `Fallback`. |
| `Elemento/Props/SoftGlow` | `Assets/ART/Shaders/Props/PropSoftGlow.shader` | Yes | None (`pow` guarded `> 1e-4` L67, L74) | Very cheap. No `Fallback`. |
| `Elemento/Props/TracePulse` | `Assets/ART/Shaders/Props/TracePulse.shader` | Yes | None | Very cheap. No `Fallback`. |
| `Elemento/Title/CalloutLine` | `Assets/ART/Shaders/Title/CalloutLine.shader` | Yes | Missing `"RenderPipeline" = "UniversalPipeline"` L26 | UI shader (uses `_Drawn`, no `_Time`). No `Fallback`. |
| `Elemento/Title/TitleBallGlitch` | `Assets/ART/Shaders/Title/TitleBallGlitch.shader` | Yes | `pow(1-saturate(...), _RimPower)` L80; `_Time.y` L64 | Cheap. No `Fallback`. |
| `Elemento/Title/TitleFrame` | `Assets/ART/Shaders/Title/TitleFrame.shader` | Yes | Missing `"RenderPipeline" = "UniversalPipeline"` L57 | UI shader (no `_Time`). `NeonTube` x5 + `TitleValueNoise` x2. No `Fallback`. |
| `Elemento/Title/TitleGrid` | `Assets/ART/Shaders/Title/TitleGrid.shader` | Yes | None | Cheap. No `Fallback`. |
| `Elemento/Title/TitleTrace` | `Assets/ART/Shaders/Title/TitleTrace.shader` | Yes | Missing `"RenderPipeline" = "UniversalPipeline"` L34; `BlendOp Max` L40 | UI shader (uses `_TraceTime`, no `_Time`). No `Fallback`. |
| `Elemento/Tutorial/CeremonyArcs` | `Assets/ART/Shaders/Tutorial/Ceremony_Arcs.shader` | Yes | `atan2` L73 (`0,0`); `pow(ring,10)` L98 | Mod cost: 8-iter unrolled loop L78-94. No `Fallback`. |
| `Elemento/Tutorial/CeremonyShockwave` | `Assets/ART/Shaders/Tutorial/Ceremony_Shockwave.shader` | Yes | `atan2` L57 (`0,0`) | Cheap. No `Fallback`. |
| `Elemento/Tutorial/ElectricArc` | `Assets/ART/Shaders/Tutorial/ElectricArc.shader` | Yes | None | Very cheap. No `Fallback`. |
| `Elemento/Tutorial/IntroCube` | `Assets/ART/Shaders/Tutorial/IntroCube.shader` | Yes | `SAMPLE_TEXTURE2D_LOD` in `vert` L138 (WebGL2 ES 3.00 OK) | Mod-low: 8-iter loop L202-206 when dark + landed. No `Fallback`. |
| `Elemento/Tutorial/PowerSlateGlow` | `Assets/ART/Shaders/Tutorial/PowerSlateGlow.shader` | Yes | None | Very cheap. No `Fallback`. |
| `Elemento/Tutorial/ShellShatter` | `Assets/ART/Shaders/Tutorial/ShellShatter.shader` | Yes | `pow(saturate(edge.x), _EdgeSharp)` L106, `pow(facing,24)` L111 | Cheap. No `Fallback`. |
| `Elemento/Tutorial/TitleFrame` | `Assets/ART/Shaders/Tutorial/TitleFrame.shader` | Yes | `fmod(index, 5.0)` L101 | Cheap. No `Fallback`. |
| `Elemento/UI/AlertGrid` | `Assets/ART/Shaders/UI/AlertGrid.shader` | Yes | Missing `"RenderPipeline" = "UniversalPipeline"` L95; `pow` L352 | Rule-36 compliant (`_CardTime`/`_FlowTime`). No `Fallback`. |
| `Elemento/UI/HeatEdge` | `Assets/ART/Shaders/UI/HeatEdge.shader` | Yes | Missing `"RenderPipeline" = "UniversalPipeline"` L36; uses `_Time.y` L106,112,133,143; `pow` L109 | Freezes if `timeScale = 0`. No `Fallback`. |
| `Elemento/UI/PowerCardGrid` | `Assets/ART/Shaders/UI/PowerCardGrid.shader` | Yes | Missing `"RenderPipeline" = "UniversalPipeline"` L69; `pow(1-run,24)` L215 | Rule-36 compliant (`_CardTime`). No `Fallback`. |

### 3.2 `.hlsl` Include Files
- **`Assets/ART/Shaders/Ball/ElementCommon.hlsl`:** `ComposeGlass` (`:197`) evaluates `pow(1.0 - v.facing, rimPower)` where `1.0 - v.facing` hits `0.0` at sphere center (GLSL ES 3.00 `NaN` risk). `fbm3` (4 octaves × 8 hashes) and `Voronoi3` (27 cells) are heavy when called twice per pixel in double-sided ball shells.
- **`Assets/ART/Shaders/Portal/PortalCommon.hlsl`:** Clean (`Stroke` clamps `fwidth(d)` safely).
- **`Assets/ART/Shaders/Title/TitleCommon.hlsl`:** Clean (no `Core.hlsl` include of its own; callers include `Core.hlsl` first).
- **`Assets/ART/Shaders/Portal/Legacy/PortalLegacyCommon.hlsl`:** Actively depended on by `Portal_FireCore.shader:62` (cross-folder `Legacy/` dependency).

---

## 4. WebGL & Audio Readiness Check

- **`ElementoMusicEngine.cs` (`Assets/Scripts/Audio/ElementoMusicEngine.cs`):**
  - **WebGL `BakedClip` BPM / Beat-Pulse Drift (High for WebGL BakedClip mode):** `ElementoSynthDsp.RenderOfflineStereo()` (`ElementoSynthDsp.cs:527-538`) renders the offline `.wav` at `compiled.Bpm * (1f + flow * compiled.FlowBpmBoostPercent)` using `FlowCutoffDefault`. However, `ElementoMusicEngine.UpdateWebGlFallback()` (`:782-786`) and `LoadTrackInternal()` (`:457`) compute `secPerBar` using **unboosted** `Track.Bpm`. Whenever `FlowBpmBoostPercent > 0` and `FlowCutoffDefault > FlowCutoffMin`, `_webglBarPos`, `OnBeat`, `OnBarHeard`, and `_beatPulse` drift progressively out of sync with the baked audio clip.
  - **`OnAudioFilterRead` Guard (`:925`):** Not wrapped in `#if !UNITY_WEBGL` (harmless because WebGL doesn't invoke it and `_usingWebGlClip`/`_webStreaming` gate it, though `_silentCarrierClip` is still allocated at `:233` in `Awake()` even on WebGL).
  - **`LiveSynth` vs `BakedClip` Parity:** In `WebMusicStreamer` (`WebMusicStreamer.cs`, properly `#if UNITY_EDITOR || UNITY_WEBGL`-guarded), `Pump()` + `ReadHeard()` run on the main thread using `AudioClip.SetData` + `PlayScheduled` with `ignoreListenerPause = true` (`:88`). In `UpdateWebGlFallback()`, `OnLayerHit` and `OnLayerHeard` never fire (`:706` returns early), though `OnBeat` and `OnBarHeard` do (`:798-799`).
  - **`AudioListener.pause` vs `ignoreListenerPause`:** `ElementoMusicEngine` (`:230`), `WebMusicStreamer` (`:88`), `MusicVolume` (`:17`), and `ArchiveMediaWindow.VoiceSource` (`ArchiveMediaWindow.cs:94`) set `ignoreListenerPause = true`, so music/voice stay active when `CabinetMenu`/`PauseMenu` set `AudioListener.pause = true`. `LoadNow()` (`ElementoMusicEngine.cs:365`) resets `AudioListener.pause = false` on scene loads. Note: `ShopTerminal.Open()` freezes `Time.timeScale = 0f` without setting `AudioListener.pause = true`.
- **`ElementoSynthDsp.cs`:** Zero runtime allocations inside `ProcessBlock` (all voice pools, delay lines, Schroeder reverb combs/allpasses, and lock-free hit ring buffer are pre-allocated in constructor).
- **`Sfx.cs` (`Assets/Scripts/Core/Sfx.cs`) & `Sfx.prefab`:**
  - Pre-allocates `VoiceCount` (12) 2D `AudioSource`s in `Awake()` with zero per-play allocations.
  - **Prefab issue found:** `Assets/Prefabs/Managers/Sfx.prefab:319,326` currently contains **two** `TimeOrbMalus` entries in `Sounds[]` (the second overwrites `_entries[(int)SfxType.TimeOrbMalus]` in `Awake`).
  - Reads `GameSettings.SfxVolume` on every `PlayInternal()` (`:275`), hitting `PlayerPrefs.GetInt` each time.

---

## 5. Top 10 Prioritized Refactor / Fix Backlog

1. **Fix `HubStarCounter.Update()` per-frame `PlayerPrefs` + string allocation (`HubStarCounter.cs:93,98`)** — Eliminates ~20 `PlayerPrefs.GetInt` calls and ~40 string allocations every frame in `HUB`.
2. **Cache `GameSettings` properties in memory (`GameSettings.cs:8-40`)** — Eliminates per-frame `PlayerPrefs.GetInt` marshaling in `ElementoMusicEngine`, `LevelHUD`, `MusicVolume`, `CabinetMenu`, and `MainMenu` (huge win on WebGL IndexedDB-backed `PlayerPrefs`).
3. **Eliminate per-frame `List<Renderer>` / `GetComponentsInChildren` in `HeatMelter.LateUpdate()` (`HeatMelter.cs:135-137,314-342`)** — Prevents GC spikes during `OVERHEAT.SYS` boss chase (`W1_L16`).
4. **Make `HeatWaveShardWall` deterministic + `IResettable` (`HeatWaveShardWall.cs:131`, `HeatWave.cs:291,444-453`)** — Advances lethal kill offset on `LevelManager.IsClockRunning` and resets `_jagClock`, `CurrentSpeed`, `Embers`, and `SurgeRoar` on respawn.
5. **Fix WebGL `BakedClip` BPM drift (`ElementoMusicEngine.cs:457,782-786`)** — Match `ElementoSynthDsp.RenderOfflineStereo`'s default flow BPM boost so `_beatPulse` and `OnBeat` stay locked to baked audio in WebGL.
6. **Add `UnityPerMaterial` CBUFFER to `DepthOnly` passes in `OrbCore.shader`, `PropCityCarpet.shader`, `PropFGBlurred.shader`** — Restores SRP Batcher compatibility across all levels and dressed props.
7. **Fix `GlideSail.LateUpdate()` running `ReadSkinColor()` / `SetPropertyBlock` while sail is closed + cache `"_RimColor"` / `"_ExtraTime"` IDs (`GlideSail.cs:317,383-384`, `ShopTerminal.cs:340-341`)** — Removes unnecessary per-frame material property string lookups on the player and shop.
8. **Snap physics transforms & clear state in `ResetObject()` for `RotatingSaw`, `SpinArm`, `StompBlock`, `MovingPlatform`, `Cannon`, `DashZone`, `TutorialSign`** — Prevents 1-frame interpolation sweeps and stale trigger/warning states on 0.5 s respawn.
9. **Fix `TitleScreen.OnDestroy()` `InputAction` leak + `VideoSceneTransition`/`CutsceneVideo`/`IntroSequence` video event leaks + `PowerCard`/`SystemAlertCard` 1-frame `OnDestroy` unfreeze gap** — Prevents locked player controls or frozen `Time.timeScale = 0` after scene transitions/skips.
10. **Fix WebGL2 shader safety & duplicate `Sfx.prefab` entry** — Guard `pow(max(x, 1e-4), y)` in `ElementCommon.hlsl:197` (and ball/portal shaders), move `fwidth()` out of divergent branches in `HubGravityShaft.shader` & `PropCityCarpet.shader`, inline `PortalLegacyCommon.hlsl` out of `Legacy/`, and remove the duplicate `TimeOrbMalus` entry in `Sfx.prefab`.
