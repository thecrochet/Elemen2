# Elemento SFX Audit

**Audit Date:** 2026-12-19  
**Scope:** Static audit of `Assets/Scripts/` (excluding `Legacy/` and `Assets/ThirdParty/`), `Assets/PREFABS/Managers/Sfx.prefab`, `Assets/Prefabs/Managers/LevelCore.prefab`, all 61 non-Legacy `.unity` scenes, `Assets/Data/NoteLibrary.asset`, and `Assets/Audio/`.  
**Doc Drift Note:** `AI_CONTEXT/ARCHITECTURE.md` states `Core/Sfx` has `34 SfxType events`; the actual project file `Assets/Scripts/Core/Sfx.cs` has **48** `SfxType` entries (indices `0–47`). Per project rules, `Sfx.cs` is treated as the source of truth.

---

## 1. Existing `SfxType` Inventory (All 48 Entries in `Assets/Scripts/Core/Sfx.cs`)

Notes on columns:
- **Called By:** Active runtime scripts referencing `SfxType.<Name>` via `Sfx.Play` / `Sfx.PlayAt` (or serialized default fields). Excludes `Sfx.cs` itself, `ElementoMusicEngine.NotifySfx` (reactive music listener for 13 events), and Editor/Builder utilities (`ElementoElectroSfxGenerator.cs`, `ElementoStarHudTools.cs`).
- **Uses `FallbackOf`?:** Shows whether `Sfx.FallbackOf()` defines a fallback rule AND whether it currently triggers at runtime (given `Sfx.prefab` clips).
- **Critical Prefab Bug (Index 38 `TimeOrbMalus`):** `Assets/PREFABS/Managers/Sfx.prefab` contains **49** `Sounds` entries because `Type: 38 (TimeOrbMalus)` is serialized **twice**. Entry #1 has `SFX_TimeOrbMalus_01.wav`; Entry #2 has a **missing/unresolved GUID** (`81652031b64c342cc8dbc59c138d77c5`, `Clips.Length == 1`, element `null`). In `Sfx.Awake()`, Entry #2 overwrites `_entries[38]`. Because `Clips.Length` is `1` (not `0`), `FallbackOf(TimeOrbMalus)` does **not** run and `PlayInternal` exits silently at `if (clip == null) return;`.

| Index | Exact `SfxType` | Called By (script paths, or `UNUSED`) | Clips on `Assets/PREFABS/Managers/Sfx.prefab` (count + filenames) | Uses `FallbackOf`? | Matching `.wav` in `Assets/Audio/Sfx` |
|---:|---|---|---|---|---|
| 0 | `Jump` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 3 (`SFX_Jump_01.wav`, `SFX_Jump_02.wav`, `SFX_Jump_03.wav`) | No | `SFX_Jump_01.wav`, `SFX_Jump_02.wav`, `SFX_Jump_03.wav` |
| 1 | `DoubleJump` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 3 (`SFX_DoubleJump_01.wav`, `SFX_DoubleJump_02.wav`, `SFX_DoubleJump_03.wav`) | No | `SFX_DoubleJump_01.wav`, `SFX_DoubleJump_02.wav`, `SFX_DoubleJump_03.wav` |
| 2 | `WallJump` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_WallJump_01.wav`) | No | `SFX_WallJump_01.wav`, `SFX_WallJump_02.wav`, `SFX_WallJump_03.wav` |
| 3 | `Land` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_Land_01.wav`) | No | `SFX_Land_01.wav`, `SFX_Land_02.wav`, `SFX_Land_03.wav` |
| 4 | `Dash` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_Dash_01.wav`) | No | `SFX_Dash_01.wav`, `SFX_Dash_02.wav`, `SFX_Dash_03.wav` |
| 5 | `GroundPoundStart` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_GroundPoundStart_03.wav`) | No | `SFX_GroundPoundStart_01.wav`, `SFX_GroundPoundStart_02.wav`, `SFX_GroundPoundStart_03.wav` |
| 6 | `GroundPoundImpact` | `Assets/Scripts/Player/CC_ELEMENTO.cs`; `Assets/Scripts/Flow/IntroSequence.cs` | 1 (`SFX_GroundPoundImpact_01.wav`) | No | `SFX_GroundPoundImpact_01.wav`, `SFX_GroundPoundImpact_02.wav`, `SFX_GroundPoundImpact_03.wav` |
| 7 | `PadLaunch` | `Assets/Scripts/Level/Interactables/BouncePad.cs`; `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_PadLaunch_02.wav`) | No | `SFX_PadLaunch_01.wav`, `SFX_PadLaunch_02.wav`, `SFX_PadLaunch_03.wav` |
| 8 | `GlideOpen` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_GlideOpen_01.wav`) | No | `SFX_GlideOpen_01.wav`, `SFX_GlideOpen_02.wav`, `SFX_GlideOpen_03.wav` |
| 9 | `GravityFlip` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_GravityFlip_02.wav`) | No | `SFX_GravityFlip_01.wav`, `SFX_GravityFlip_02.wav`, `SFX_GravityFlip_03.wav` |
| 10 | `Death` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_Death_01.wav`) | No | `SFX_Death_01.wav`, `SFX_Death_02.wav`, `SFX_Death_03.wav` |
| 11 | `Respawn` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_Respawn_03.wav`) | No | `SFX_Respawn_01.wav`, `SFX_Respawn_02.wav`, `SFX_Respawn_03.wav` |
| 12 | `PowerUp` | `Assets/Scripts/Flow/PowerUnlockCeremony.cs` | 1 (`SFX_PowerUp_03.wav`) | No | `SFX_PowerUp_01.wav`, `SFX_PowerUp_02.wav`, `SFX_PowerUp_03.wav` |
| 13 | `Checkpoint` | `Assets/Scripts/Level/Flow/Checkpoint.cs` | 1 (`SFX_Checkpoint_01.wav`) | No | `SFX_Checkpoint_01.wav`, `SFX_Checkpoint_02.wav`, `SFX_Checkpoint_03.wav` |
| 14 | `BlockBreak` | `Assets/Scripts/Level/Interactables/DestructibleObject.cs`; `Assets/Scripts/Flow/IntroSequence.cs`; `Assets/Scripts/Flow/PowerUnlockCeremony.cs`; `Assets/Scripts/Level/Hazards/IcicleShard.cs`; `Assets/Scripts/Level/Hazards/MemoryLeak.cs` | 1 (`SFX_BlockBreak_03.wav`) | No | `SFX_BlockBreak_01.wav`, `SFX_BlockBreak_02.wav`, `SFX_BlockBreak_03.wav` |
| 15 | `LevelFinish` | `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_LevelFinish_02.wav`) | No | `SFX_LevelFinish_01.wav`, `SFX_LevelFinish_02.wav`, `SFX_LevelFinish_03.wav` |
| 16 | `CrumbleWarn` | `Assets/Scripts/Level/Platforms/CrumblingBlock.cs`; `Assets/Scripts/Level/Hazards/IcicleShard.cs` | 1 (`SFX_CrumbleWarn_02.wav`) | No | `SFX_CrumbleWarn_01.wav`, `SFX_CrumbleWarn_02.wav`, `SFX_CrumbleWarn_03.wav` |
| 17 | `CrumbleFall` | `Assets/Scripts/Level/Platforms/CrumblingBlock.cs`; `Assets/Scripts/Hub/HubDropHatch.cs`; `Assets/Scripts/Level/Interactables/BouncePad.cs`; `Assets/Scripts/Level/Platforms/ShipCannon.cs` | 1 (`SFX_CrumbleFall_01.wav`) | No | `SFX_CrumbleFall_01.wav`, `SFX_CrumbleFall_02.wav`, `SFX_CrumbleFall_03.wav` |
| 18 | `StompWarn` | `Assets/Scripts/Level/Hazards/StompBlock.cs`; `Assets/Scripts/Level/Platforms/MovingPlatform.cs` | 1 (`SFX_StompWarn_03.wav`) | No | `SFX_StompWarn_01.wav`, `SFX_StompWarn_02.wav`, `SFX_StompWarn_03.wav` |
| 19 | `StompImpact` | `Assets/Scripts/Level/Hazards/StompBlock.cs`; `Assets/Scripts/Level/Platforms/MovingPlatform.cs` | 1 (`SFX_StompImpact_02.wav`) | No | `SFX_StompImpact_01.wav`, `SFX_StompImpact_02.wav`, `SFX_StompImpact_03.wav` |
| 20 | `FireJetWarn` | `Assets/Scripts/Level/Hazards/FireJet.cs` | 1 (`SFX_FireJetWarn_03.wav`) | No | `SFX_FireJetWarn_01.wav`, `SFX_FireJetWarn_02.wav`, `SFX_FireJetWarn_03.wav` |
| 21 | `FireJetOn` | `Assets/Scripts/Level/Hazards/FireJet.cs` | 1 (`SFX_FireJetOn_02.wav`) | No | `SFX_FireJetOn_01.wav`, `SFX_FireJetOn_02.wav`, `SFX_FireJetOn_03.wav` |
| 22 | `LeaperWarn` | `Assets/Scripts/Level/Hazards/LavaLeaper.cs` | 1 (`SFX_LeaperWarn_01.wav`) | No | `SFX_LeaperWarn_01.wav`, `SFX_LeaperWarn_02.wav`, `SFX_LeaperWarn_03.wav` |
| 23 | `LeaperLeap` | `Assets/Scripts/Level/Hazards/LavaLeaper.cs` | 1 (`SFX_LeaperLeap_01.wav`) | No | `SFX_LeaperLeap_01.wav`, `SFX_LeaperLeap_02.wav`, `SFX_LeaperLeap_03.wav` |
| 24 | `LeaperSplash` | `Assets/Scripts/Level/Hazards/LavaLeaper.cs` | 1 (`SFX_LeaperSplash_01.wav`) | No | `SFX_LeaperSplash_01.wav`, `SFX_LeaperSplash_02.wav`, `SFX_LeaperSplash_03.wav` |
| 25 | `DashBoost` | `Assets/Scripts/Level/Flow/DashZone.cs`; `Assets/Scripts/Player/CC_ELEMENTO.cs` | 1 (`SFX_DashBoost_01.wav`) | No | `SFX_DashBoost_01.wav`, `SFX_DashBoost_02.wav`, `SFX_DashBoost_03.wav` |
| 26 | `LaneEnter` | **UNUSED** (`DashZone.ZoneMode.Lane` was removed) | 1 (`SFX_LaneEnter_01.wav`) | No (target of `FallbackOf(MenuMove)`) | `SFX_LaneEnter_01.wav`, `SFX_LaneEnter_02.wav`, `SFX_LaneEnter_03.wav` |
| 27 | `ChargeGain` | `Assets/Scripts/Player/CC_ELEMENTO.cs`; `Assets/Scripts/Hub/HubConductor.cs` | 1 (`SFX_ChargeGain_01.wav`) | Defined (`→ PowerUp`), inactive (has clip) | `SFX_ChargeGain_01.wav`, `SFX_ChargeGain_02.wav`, `SFX_ChargeGain_03.wav` |
| 28 | `GateCross` | `Assets/Scripts/Level/Interactables/ElementGate.cs`; `Assets/Scripts/Flow/PowerUnlockCeremony.cs`; `Assets/Scripts/Hub/HubBridgeSpark.cs` | 2 (`SFX_GateCross_01.wav`, `SFX_GateCross_02.wav`) | Defined (`→ PowerUp`), inactive (has clips) | `SFX_GateCross_01.wav`, `SFX_GateCross_02.wav`, `SFX_GateCross_03.wav` |
| 29 | `DiamondCollect` | `Assets/Scripts/Level/Flow/Diamond.cs`; `Assets/Scripts/Shop/ShopTerminal.cs` | 1 (`SFX_DiamondCollect_02.wav`) | Defined (`→ PowerUp`), inactive (has clip) | `SFX_DiamondCollect_01.wav`, `SFX_DiamondCollect_02.wav`, `SFX_DiamondCollect_03.wav` |
| 30 | `AtomCollect` | `Assets/Scripts/Level/Flow/Atom.cs` | 1 (`SFX_AtomCollect_03.wav`) | Defined (`→ PowerUp`), inactive (has clip) | `SFX_AtomCollect_01.wav`, `SFX_AtomCollect_02.wav`, `SFX_AtomCollect_03.wav` |
| 31 | `CannonShoot` | `Assets/Scripts/Level/Hazards/Cannon.cs`; `Assets/Scripts/Level/Platforms/ShipCannon.cs` | 1 (`SFX_CannonShoot_01.wav`) | No | `SFX_CannonShoot_01.wav`, `SFX_CannonShoot_02.wav`, `SFX_CannonShoot_03.wav` |
| 32 | `HazardHit` | `Assets/Scripts/Level/Hazards/Hazard.cs`; `Assets/Scripts/Level/Hazards/MemoryLeak.cs`; `Assets/Scripts/Level/Hazards/PolarityPanel.cs` | 1 (`SFX_HazardHit_01.wav`) | No | `SFX_HazardHit_01.wav`, `SFX_HazardHit_02.wav`, `SFX_HazardHit_03.wav` |
| 33 | `CrackHit` | `Assets/Scripts/Level/Interactables/DestructibleObject.cs`; `Assets/Scripts/Hub/HubConductor.cs` | 1 (`SFX_CrackHit_01.wav`) | No | `SFX_CrackHit_01.wav`, `SFX_CrackHit_02.wav`, `SFX_CrackHit_03.wav` |
| 34 | `StarLost` | `Assets/Scripts/UI/LevelHUD.cs`; `Assets/Scripts/UI/NeonStarCore.cs` | 1 (`SFX_StarLost_02.wav`) | No | `SFX_StarLost.wav`, `SFX_StarLost_01.wav`, `SFX_StarLost_02.wav`, `SFX_StarLost_03.wav` |
| 35 | `RechargeUse` | `Assets/Scripts/Level/Interactables/RechargeOrb.cs` | 1 (`SFX_RechargeUse_03.wav`) | No | `SFX_RechargeUse_01.wav`, `SFX_RechargeUse_02.wav`, `SFX_RechargeUse_03.wav` |
| 36 | `RechargeReturn` | `Assets/Scripts/Level/Interactables/RechargeOrb.cs` | 1 (`SFX_RechargeReturn_02.wav`) | No | `SFX_RechargeReturn_01.wav`, `SFX_RechargeReturn_02.wav`, `SFX_RechargeReturn_03.wav` |
| 37 | `TimeOrbCollect` | `Assets/Scripts/Level/Flow/TimeOrb.cs` | 1 (`SFX_TimeOrbCollect_01.wav`) | Defined (`→ PowerUp`), inactive (has clip) | `SFX_TimeOrbCollect_01.wav`, `SFX_TimeOrbCollect_02.wav`, `SFX_TimeOrbCollect_03.wav` |
| 38 | `TimeOrbMalus` | `Assets/Scripts/Level/Flow/TimeOrb.cs` | **DUPLICATE ENTRY:** #1 has 1 (`SFX_TimeOrbMalus_01.wav`); #2 overwrites it with 1 **MISSING GUID** (`81652031b64c342cc8dbc59c138d77c5`) | Defined (`→ StarLost`), **bypassed/broken** (array len 1, null clip) | `SFX_TimeOrbMalus_01.wav`, `SFX_TimeOrbMalus_02.wav`, `SFX_TimeOrbMalus_03.wav` |
| 39 | `CacheFlush` | `Assets/Scripts/Level/Platforms/CacheBlock.cs` | 1 (`SFX_CacheFlush_02.wav`) | No | `SFX_CacheFlush_01.wav`, `SFX_CacheFlush_02.wav`, `SFX_CacheFlush_03.wav` |
| 40 | `CoreChipLight` | `Assets/Scripts/UI/LevelEndCard.cs` | 1 (`SFX_CoreChipLight_02.wav`) | Defined (`→ ChargeGain`), inactive (has clip) | `SFX_CoreChipLight_01.wav`, `SFX_CoreChipLight_02.wav` |
| 41 | `CoreStamp` | `Assets/Scripts/UI/LevelEndCard.cs` | 1 (`SFX_CoreStamp_01.wav`) | Defined (`→ PowerUp`), inactive (has clip) | `SFX_CoreStamp_01.wav`, `SFX_CoreStamp_02.wav` |
| 42 | `CircuitComplete` | `Assets/Scripts/UI/LevelEndCard.cs` | 1 (`SFX_CircuitComplete_01.wav`) | Defined (`→ GateCross`), inactive (has clip) | `SFX_CircuitComplete_01.wav`, `SFX_CircuitComplete_02.wav` |
| 43 | `NewBestStamp` | `Assets/Scripts/UI/LevelEndCard.cs` | 1 (`SFX_NewBestStamp_03.wav`) | Defined (`→ Checkpoint`), inactive (has clip) | `SFX_NewBestStamp_01.wav`, `SFX_NewBestStamp_02.wav`, `SFX_NewBestStamp_03.wav` |
| 44 | `TimeDecrypt` | `Assets/Scripts/UI/LevelEndCard.cs` | 1 (`SFX_TimeDecrypt_01.wav`) | Defined (`→ TimeOrbCollect`), inactive (has clip) | `SFX_TimeDecrypt_01.wav`, `SFX_TimeDecrypt_02.wav` |
| 45 | `EndCardOpen` | `Assets/Scripts/UI/LevelEndCard.cs` | 1 (`SFX_EndCardOpen_01.wav`) | Defined (`→ RechargeReturn`), inactive (has clip) | `SFX_EndCardOpen_01.wav`, `SFX_EndCardOpen_02.wav` |
| 46 | `MenuMove` | `Assets/Scripts/UI/LevelEndCard.cs` | 1 (`SFX_MenuMove_02.wav`) | Defined (`→ LaneEnter`), inactive (has clip) | `SFX_MenuMove_01.wav`, `SFX_MenuMove_02.wav` |
| 47 | `MenuConfirm` | `Assets/Scripts/UI/LevelEndCard.cs`; `Assets/Scripts/Flow/CutsceneVideo.cs` | 1 (`SFX_MenuConfirm_01.wav`) | Defined (`→ RechargeUse`), inactive (has clip) | `SFX_MenuConfirm_01.wav`, `SFX_MenuConfirm_02.wav` |

---

## 2. Audio Played Outside `Sfx.cs`

Excludes `ElementoMusicEngine`, `WebMusicStreamer`, and `Legacy/`.

| Path (Script / Prefab / Scene / Asset) | Mechanism / Field | Trigger / Event | Current Clip (if any) | Type |
|---|---|---|---|---|
| `Assets/Scripts/Level/Hazards/HeatWave.cs` & `Assets/Prefabs/LEVEL/Hazards/HeatWave.prefab` | `public AudioSource Hum` (`Loop=1`, `PlayOnAwake=0`) | Continuous proximity/intensity/surge pitch-and-volume-modulated hum started in `Start()`, wound down in `CoolDown()` | **None** (`m_audioClip: {fileID: 0}` on `HeatWave.prefab`) | Ambient / SFX |
| `Assets/Scripts/Level/Hazards/HeatWave.cs` & `Assets/Prefabs/LEVEL/Hazards/HeatWave.prefab` | `public AudioSource SurgeRoar` | Plays once (`SurgeRoar.Play()`) on the frame the heat wave begins catching up (`_surgeTarget && !_wasSurging`) | **None** (`SurgeRoar: {fileID: 0}` on `HeatWave.prefab`) | SFX |
| `Assets/Scripts/Level/Hazards/HeatMelter.cs` (in `FIRE_BOSS.unity`, `W1_L16.unity`, `LEVEL_TEMPLATE_BOSS.unity`) | `public AudioSource BiteSound` (`PlayOneShot(BiteSound.clip)`) | Plays throttled (`MinSoundGap = 0.12s`) crunch whenever the heat wave eats a level piece (`PlayBite()`) | **None** (`BiteSound: {fileID: 0}` in all 3 boss scenes) | SFX |
| `Assets/Scripts/UI/SystemAlertCard.cs` (in `FIRE_BOSS.unity`, `W1_L16.unity`, `LEVEL_TEMPLATE_BOSS.unity` on `AlertCard`) | `public AudioSource Bell` (`Bell.Play()`) | Rings on the first `BellRings` (3) alarm flashes while the boss System Alert Card is open | **None** (`Bell` wired to `AudioSource`, but `m_audioClip: {fileID: 0}` in all 3 scenes) | UI / SFX |
| `Assets/Scripts/UI/PowerCard/PowerCard.cs` & `Assets/Prefabs/UI/PowerCard/PowerCard.prefab` | `public AudioSource OpenSound` (`OpenSound.Play()`) | Plays when the "NEW POWER" blueprint card opens (`Show()`) | **None** (`OpenSound: {fileID: 0}` on `PowerCard.prefab`) | UI |
| `Assets/Scripts/UI/ArchiveMediaWindow.cs` & `Assets/Prefabs/UI/ElementoMenu.prefab` (`MediaWindow`) | `public AudioSource VoiceSource` (`ignoreListenerPause = true`, also `VideoPlayer` audio target) | Plays recovered Voice note `AudioClip`s and Video note audio tracks inside the Archive popup | Dynamic at runtime from `NoteLibrary.asset` (`m_audioClip: {fileID: 0}` at rest) | Voice / Video Audio |
| `Assets/Scripts/UI/NoteLibrary.cs` & `Assets/Data/NoteLibrary.asset` | `public AudioClip Voice` on `NoteLibrary.Note` | Passed to `ArchiveMediaWindow.StartVoice()` when opening Voice notes | Note 03: `Assets/Audio/Sfx/SFX_AtomCollect_02.wav` (placeholder); Note 05: `Assets/Cinematics/Archive/AUDIO_2.wav`; Note 10: `Assets/Cinematics/Archive/AUDIO_1.wav`; Note 12: `Assets/Cinematics/Archive/AUDIO_3.wav` | Voice |
| `Assets/Scripts/UI/OscilloscopeGraphic.cs` | `public AudioSource Source` (read-only spectrum/output reader) | Visualizes `ArchiveMediaWindow.VoiceSource` waveform while playing (does not play audio itself) | Linked at runtime to `ArchiveMediaWindow.VoiceSource` | Voice (Visualizer) |
| `Assets/Scenes/Levels/Tutorial/W0_Tutorial.unity` (`IntroVideo`) | `VideoPlayer` → `AudioSource` (`m_TargetAudioSources`) | Plays audio embedded in the tutorial intro video (`guid: 0912b56c2dab73e4aa1d237a05cad53d`) | Embedded video track (`m_audioClip: {fileID: 0}`) | Cutscene / Video Audio |
| `Assets/Scripts/Flow/Tutorial/SceneWarmUp.cs` | Runtime temp `AudioSource` (`PlayOneShot(clip, 0f)`) | Plays configured `SfxType[] Sounds` clips at volume `0` on `Start()` to prevent first-play disk hitches | Reads clips from `Sfx.Instance.Sounds` | System (Silent Warm-up) |
| `Assets/Scripts/Core/MusicVolume.cs` | `[RequireComponent(typeof(AudioSource))]` | Scales a scene music `AudioSource` by `GameSettings.MusicVolume` (also checked on `Assets/Prefabs/Managers/Music.prefab` and `MainMenu.unity > Music`) | `m_audioClip: {fileID: 0}` (driven by `ElementoMusicEngine`) | Music Utility |
| `Assets/Scripts/Audio/MusicTrackAsset.cs` | `public AudioClip WebGLFallbackClip` | Optional baked clip slot for WebGL builds | Not checked per-track (50+ `.asset` tracks; not verified) | Music |
| `Assets/Scripts/Editor/ElementoElectroSfxGenerator.cs` | Editor `AudioClip.Create` + internal `AudioUtil` preview | Edit-mode preview playback of synthesized SFX clips | Procedural preview buffer only (Editor-only) | Editor Tool |

> **Architectural Warning (`AudioListener.pause`):** Both `CabinetMenu.cs` (`L554`) and `PauseMenu.cs` (`L95`) set `AudioListener.pause = true` while paused. `Sfx.cs` does **not** set `ignoreListenerPause = true` on its pooled `AudioSource`s. Therefore, adding `Sfx.Play(...)` calls inside `CabinetMenu` or `PauseMenu` will be **inaudible while paused** unless `Sfx.cs` uses a dedicated UI source with `ignoreListenerPause = true` (or `CabinetMenu` only pauses gameplay sources).

---

## 3. Silent Mechanics, UI, Hub, Tutorial & Boss Moments (Missing SFX)

| Category | Script Path | Event / Moment | Current Sound (None / Placeholder X) | Suggested `SfxType` Name | Priority |
|---|---|---|---|---|---|
| **UI** | `Assets/Scripts/UI/CabinetMenu.cs` | Pause / open arcade cabinet menu (`Open()`) | None *(also `AudioListener.pause = true` blocks `Sfx`)* | `MenuOpen` | Must-Have |
| **UI** | `Assets/Scripts/UI/CabinetMenu.cs` | Resume / close cabinet menu (`Close()`) | None | `MenuClose` | Must-Have |
| **UI** | `Assets/Scripts/UI/CabinetMenu.cs` | Navigate buttons / archive slots / options (`EventSystem` selection change) | None | Reuse `MenuMove` | Must-Have |
| **UI** | `Assets/Scripts/UI/CabinetMenu.cs` | Confirm button / open page / open note / toggle option (`ChangeOption`) | None | Reuse `MenuConfirm` | Must-Have |
| **UI** | `Assets/Scripts/UI/CabinetMenu.cs` | Back / Cancel / dismiss page (`Esc` / `B` / Back button) | None *(unreferenced `SFX_UiBack_03.wav` exists!)* | `MenuBack` | Must-Have |
| **UI** | `Assets/Scripts/UI/CabinetMenu.cs` | Locked/dim archive slot or offline button press | None | `MenuDeny` | Nice-to-Have |
| **UI** | `Assets/Scripts/UI/CabinetMenu.cs` | "FILE RECOVERED" toast banner (`ShowToast`) | None | `ToastNotify` | Nice-to-Have |
| **UI** | `Assets/Scripts/UI/ArchiveMediaWindow.cs` | Media popup opens (CRT line expand) / closes | None | `MediaWindowOpen` / Reuse `MenuBack` | Nice-to-Have |
| **UI** | `Assets/Scripts/UI/ArchiveMediaWindow.cs` | Replay media or corrupted/missing file error | None | Reuse `MenuConfirm` / `MenuDeny` | Nice-to-Have |
| **UI** | `Assets/Scripts/UI/PowersPanel.cs` | Switching selected power row (live ball stage preview) | None | Reuse `MenuMove` | Must-Have |
| **UI** | `Assets/Scripts/UI/PowerCard/PowerCard.cs` | "NEW POWER" blueprint card opens / boots | External `OpenSound` (unassigned / `null` on prefab) | `PowerCardOpen` | Must-Have |
| **UI** | `Assets/Scripts/UI/PowerCard/PowerCard.cs` | Charge % bar filling up & card dismissed (`Jump`) | None | `PowerCardClose` (or reuse `MenuConfirm`) | Nice-to-Have |
| **UI / Boss** | `Assets/Scripts/UI/SystemAlertCard.cs` | Boss alert alarm pulse (`BellRings = 3`) | External `Bell` (`m_audioClip` is `null` in all 3 boss scenes) | `AlertAlarm` | Must-Have |
| **UI / Boss** | `Assets/Scripts/UI/SystemAlertCard.cs` | Boss alert card opens & shatters on close (`ShatterTime`) | None | `AlertShatter` | Must-Have |
| **UI / Menu** | `Assets/Scripts/UI/MainMenu.cs` | `PRESS START` confirm, menu move, confirm, back, options change | None *(also `MainMenu.unity` has **no `Sfx` prefab**!)* | Reuse `MenuConfirm`, `MenuMove`, `MenuBack` | Must-Have |
| **UI / Menu** | `Assets/Scripts/UI/PauseMenu.cs` | Pause open, resume, button hover/click (legacy pause menu) | None *(superseded by `CabinetMenu`)* | Reuse `MenuOpen`, `MenuClose` | Nice-to-Have |
| **UI / HUD** | `Assets/Scripts/UI/ControlPrompt.cs` & `Assets/Scripts/Level/Flow/TutorialSign.cs` | Control prompt / tutorial sign fades in | None | `PromptAppear` | Nice-to-Have |
| **UI / HUD** | `Assets/Scripts/UI/TimeBonusHud.cs` | Time bonus HUD popup / clock adjustment tick | None *(TimeOrb itself plays `TimeOrbCollect`/`Malus`)* | None needed (covered by `TimeOrb`) | Nice-to-Have |
| **Shop** | `Assets/Scripts/Shop/ShopTerminal.cs` & `ShopPortal.cs` | Roll into kiosk & open skin shop / close shop | None | Reuse `MenuOpen` / `MenuClose` | Must-Have |
| **Shop** | `Assets/Scripts/Shop/ShopTerminal.cs` | Browse skins (`Select`), confirm prompt, equip owned skin | None | Reuse `MenuMove`, `MenuConfirm`; `SkinEquip` | Must-Have |
| **Shop** | `Assets/Scripts/Shop/ShopTerminal.cs` | Insufficient diamonds (`ACCESS DENIED`) | None | Reuse `MenuDeny` | Must-Have |
| **Shop** | `Assets/Scripts/Shop/ShopTerminal.cs` | Purchase skin (`TryBuy`) | Placeholder `SfxType.DiamondCollect` | `ShopPurchase` | Must-Have |
| **Hub** | `Assets/Scripts/Hub/LevelSelectTerminal.cs` & `HubPortal.cs` | Roll into world portal (open terminal), move rows, launch level, close, locked `ACCESS DENIED` | None | Reuse `MenuOpen`, `MenuMove`, `MenuConfirm`, `MenuBack`, `MenuDeny` | Must-Have |
| **Hub** | `Assets/Scripts/Hub/HubLock.cs` | Hub puzzle lock permanently opens (`Open()`) | None *(only child helpers like `HubBridgeSpark`/`HubDropHatch` play placeholders)* | `HubLockOpen` | Must-Have |
| **Hub** | `Assets/Scripts/Hub/HubContact.cs` | Contact activated (`Touch` / `GroundPound` / `Dash`) or timed discharge | None *(only Fire contacts with `HubConductor` play `ChargeGain`/`CrackHit`)* | `HubContactActivate`, `HubContactExpire` | Must-Have |
| **Hub** | `Assets/Scripts/Hub/HubConductor.cs` | Fire conductor charge & fizzle | Placeholder `ChargeGain` & `CrackHit` | `HubContactActivate`, `HubContactExpire` | Nice-to-Have |
| **Hub** | `Assets/Scripts/Hub/HubBridgeSpark.cs` | Fire bridge sparks across gap & rises | Placeholder `GateCross` | `HubLockOpen` | Nice-to-Have |
| **Hub** | `Assets/Scripts/Hub/HubDropHatch.cs` | Air hatch lid drops away | Placeholder `CrumbleFall` | `HubLockOpen` (or keep `CrumbleFall`) | Nice-to-Have |
| **Hub** | `Assets/Scripts/Hub/HubSocketGlow.cs` | World chip powers up from dim to lit | None | `HubChipPowerOn` | Nice-to-Have |
| **Hub** | `Assets/Scripts/Hub/GravityShaft.cs` | Entering/exiting purple gravity shaft (Water loadout toggle / forced return) | None *(only forced flip itself triggers `CC_ELEMENTO` `GravityFlip`)* | `GravityShaftEnter` | Nice-to-Have |
| **Hub** | `Assets/Scripts/Hub/StarGate.cs` | Blocked bump against locked star gate / door unlocked state | None | Reuse `MenuDeny` (if bump check added) | Nice-to-Have |
| **Hub** | `Assets/Scripts/Hub/HubLandslide.cs` | Keystone collapse cascade | Relies on `DestructibleObject` `BlockBreak` per block | None needed (covered by `BlockBreak`) | Nice-to-Have |
| **Flow / Tutorial** | `Assets/Scripts/Flow/IntroSequence.cs` | Sky drop whoosh before hitting cube; logo orbit/dolly zoom | None | `IntroDropWhoosh` | Nice-to-Have |
| **Flow / Tutorial** | `Assets/Scripts/Flow/IntroSequence.cs` | Cube shatter & floor slam | Placeholder `BlockBreak` & `GroundPoundImpact` | Keep or use `IntroCubeShatter` | Nice-to-Have |
| **Flow / Tutorial** | `Assets/Scripts/Flow/GridReveal.cs` | Neon world grid fades in (`Reveal()`) | None | `GridReveal` | Must-Have |
| **Flow / Tutorial** | `Assets/Scripts/Flow/PowerUnlockCeremony.cs` | Portal awaken (`GateCross`), charge rise/heartbeat loop (silent), shell shatter (`BlockBreak`), climax (`PowerUp`), PowerSlate appear (silent), PowerOnWave ripple (silent) | Placeholders (`GateCross`, `BlockBreak`, `PowerUp`); charge/slate/wave are **None** *(unreferenced `SFX_PowerAcquireLong_03.wav` exists!)* | `CeremonyCharge`, `CeremonyClimax`, `PowerOnWave` | Must-Have |
| **Flow / Title** | `Assets/Scripts/Flow/Title/TitleScreen.cs` & `TitleReveal.cs` & `TitleCard.cs` | Title frame draws, "EKA-87" neon lights up, ball materializes, camera dives into hub | None | `TitleReveal`, `TitleDive` | Nice-to-Have |
| **Flow / Level** | `Assets/Scripts/Level/Flow/LevelExitSequence.cs` | Ball glides to portal center & dives into tunnel | None *(only `LevelFinish` fires on `LevelGoal` touch)* | `PortalDive` | Nice-to-Have |
| **Flow / Level** | `Assets/Scripts/Level/Flow/DashZone.cs` (`ZoneMode.Hold`) | Ball caught/hovering in `DashHold` barrel (`EnterHold`) | None *(launch plays `DashBoost` in `CC_ELEMENTO`)* | `DashHoldCatch` | Must-Have |
| **Interactables** | `Assets/Scripts/Level/Interactables/WaterZone.cs` (`CoolantPool` / `CoolantPool_Float`) & `CC_ELEMENTO.cs` | Enter coolant pool (splash), exit hop out of pool | None | `WaterSplashIn`, `WaterSplashOut` | Must-Have |
| **Interactables** | `Assets/Scripts/Level/Interactables/WaterZone.cs` & `CC_ELEMENTO.cs` | Swim stroke (`ApplySwimStroke`) | Placeholder `SfxType.Jump` | `SwimStroke` | Must-Have |
| **Interactables** | `Assets/Scripts/Level/Interactables/GravityPad.cs` (`IcePad` & `VaporPad`) | Touching VaporPad (flip to ceiling) or IcePad (return to floor) | Indirect `SfxType.GravityFlip` via `CC_ELEMENTO.RequestGravity`; no pad-specific sizzle/freeze cue | `VaporPadFlip`, `IcePadFlip` | Nice-to-Have |
| **Interactables** | `Assets/Scripts/Level/Interactables/BouncePad.cs` | Ground-pound super-launch (`SlamOnly` / `Orb_Earth`), pad break, pad return (`Restore`) | Normal `PadLaunch` (same as mini bounce), `CrumbleFall` placeholder on break, **None** on `Restore()` | `SuperPadLaunch`, `PadReturn` (or reuse `RechargeReturn`) | Nice-to-Have |
| **Interactables** | `Assets/Scripts/Player/CC_ELEMENTO.cs` (`GiveAftershock`) | Gaining/expiring Earth Aftershock held orb charge | None | Reuse `ChargeGain` / `AftershockExpire` | Nice-to-Have |
| **Air** | `Assets/Scripts/Level/Air/GustLane.cs` & `AirCurrent.cs` & `CC_ELEMENTO.cs` | Gliding into horizontal GustLane push; intermittent wind warn & blow | None *(note: unused `LaneEnter` already exists in `Sfx.cs` and could be repurposed!)* | `GustEnter` (or reuse `LaneEnter`), `AirCurrentWarn` | Must-Have |
| **Air** | `Assets/Scripts/Level/Air/UpdraftFan.cs` & `AirCurrent.cs` & `CC_ELEMENTO.cs` | Gliding into vertical UpdraftFan lift; intermittent fan warn & on | None | `UpdraftLift`, `AirCurrentWarn` | Must-Have |
| **Platforms** | `Assets/Scripts/Level/Platforms/ConveyorPanel.cs` & `CC_ELEMENTO.cs` | Stepping/rolling on floor belt, clinging to wall conveyor (`_beltClinging`), top ledge hop | None *(wall-jumping off belt plays `WallJump`)* | `ConveyorCling` | Nice-to-Have |
| **Platforms** | `Assets/Scripts/Level/Platforms/ShipCannon.cs` | Platform shot, flicker warning, platform burst | Reuses `CannonShoot` on fire, `CrumbleFall` on burst; **None** on flicker warning | `ShipPlatformBurst` (or keep `CrumbleFall`) | Nice-to-Have |
| **Platforms** | `Assets/Scripts/Level/Platforms/MovingPlatform.cs` | Elevator shake/start & arrival | Placeholder `StompWarn` & `StompImpact` | `PlatformStart`, `PlatformArrive` | Nice-to-Have |
| **Platforms** | `Assets/Scripts/Level/Platforms/IceSurface.cs` & `CC_ELEMENTO.cs` | Sliding / reversing traction on ice surface | None | `IceSlide` | Nice-to-Have |
| **Platforms** | `Assets/Scripts/Level/Platforms/OneWayPlatform.cs` & `CC_ELEMENTO.cs` | Dropping down through one-way platform (`Down + Jump`) | None | `OneWayDrop` | Nice-to-Have |
| **Hazards** | `Assets/Scripts/Level/Hazards/LaserBeam.cs` | Beam flicker warning (`Phase.Warn`), beam activates (`Phase.On`), beam turns off (`Phase.Off`), moving laser wall sparks | None *(kill plays `HazardHit` via `Hazard.cs`)* | `LaserWarn`, `LaserOn`, `LaserOff` | Must-Have |
| **Hazards** | `Assets/Scripts/Level/Hazards/RotatingBeam.cs` | Turret beam continuously sweeping | None *(kill plays `HazardHit` via `Hazard.cs`)* | `LaserBeamLoop` *(needs looping source or proximity tick)* | Nice-to-Have |
| **Hazards** | `Assets/Scripts/Level/Hazards/PolarityPanel.cs` | Panel warning flash (`Phase.Warn`), Electrify mode activation (`Phase.On`), Flip mode activation | Kill plays `HazardHit`; Flip indirectly plays `GravityFlip`; **None** on Warn/On transitions | `PolarityWarn`, `PolarityOn` | Must-Have |
| **Hazards** | `Assets/Scripts/Level/Hazards/MemoryLeak.cs` | Jellyfish warning flicker (`warning`), electric ring discharge (`electric`), head ground-pound pop | Kill plays `HazardHit`; head stomp reuses `BlockBreak`; **None** on Warn/Discharge | `MemoryLeakWarn`, `MemoryLeakDischarge` | Must-Have |
| **Hazards** | `Assets/Scripts/Level/Hazards/DataShards.cs` | `Stream` mode flicker warning & stream on/off; `Drift` ambient | None *(kill plays `HazardHit` via `Hazard.cs`)* | `DataStreamWarn`, `DataStreamOn` | Must-Have |
| **Hazards** | `Assets/Scripts/Level/Hazards/IcicleShard.cs` | Triggered shake warn, launch flight, shatter impact | Placeholder `CrumbleWarn` & `BlockBreak`; **None** on launch | `IcicleLaunch`, `IcicleShatter` | Nice-to-Have |
| **Hazards** | `Assets/Scripts/Level/Hazards/RotatingSaw.cs` & `SpinArm.cs` | Saw / baton spin loop or whoosh | None *(kill plays `HazardHit` via `Hazard.cs`)* | `SawLoop` *(ambient/looping)* | Nice-to-Have |
| **Bosses** | `Assets/Scripts/Level/Hazards/HeatWave.cs` (`OVERHEAT.SYS`) | Proximity hum loop, catch-up surge roar, cool-down wind-down | External `Hum` & `SurgeRoar` (`null`/empty clips on `HeatWave.prefab`); CoolDown fades hum | `HeatWaveSurge` *(roar)* + assign looping `Hum` clip | Must-Have |
| **Bosses** | `Assets/Scripts/Level/Hazards/HeatMelter.cs` (`OVERHEAT.SYS`) | Heat wave devouring blocks/props (`PlayBite`) | External `BiteSound` (`null` in all 3 boss scenes) | `HeatMeltBite` | Must-Have |
| **Bosses** | `Assets/Scripts/Core/BossReward.cs` & `Assets/Scripts/Hub/PowerReward.cs` | Permanent power unlock on boss clear | None *(ceremony handles celebration audio via `PowerUnlockCeremony`)* | Covered by `CeremonyClimax` | Nice-to-Have |
| **Bosses** | `DEFENDER.BIN`, `FAN.DRV`, `CACHE_PURGE.BAT`, `BSOD.SYS` | Future world boss mechanics | **Not built yet** (no scripts exist in `Assets/Scripts/`) | Defer until built | N/A |
| **Flow / Secret** | `Assets/Prefabs/Level/Flow/SecretDoor.prefab` | Secret door trigger/open | **Stub prefab only** (empty GameObject with Transform only, no script/collider) | `SecretDoorOpen` (when implemented) | Nice-to-Have |

---

## 4. Audio Files & Folder Check

### 4.1 Folder-Casing Mismatch (`Assets/Audio/Sfx` vs `Assets/Audio/SFX`)
- **On Disk & in Git (`HEAD`):** `Assets/Audio/Sfx` (title-case `Sfx`).
- **In `Assets/Scripts/Level/Builders/ElementoStarHudTools.cs` (L14, L20–21):** Uses `Assets/Audio/Sfx` (matches disk).
- **In `Assets/Scripts/Editor/ElementoElectroSfxGenerator.cs` (L21, L28, L375, L538):** Hardcodes uppercase `"Assets/Audio/SFX"` (`DefaultOutputFolder`, UI instructions, and `sfx_manifest.json` template). On Windows NTFS this resolves silently, but it creates a casing mismatch with Git, Unity `AssetDatabase` exact string checks, and any external HTML Audio Studio manifest exporter. **Recommendation:** Standardize on `Assets/Audio/Sfx` (or rename the folder once via Unity/Git) so the generator, manifest, and disk match identically.

### 4.2 Audio Files Under `Assets/Audio/` (Unreferenced Check)
- **File types found:** `142` `.wav` files in `Assets/Audio/Sfx/`. **Zero** `.ogg`, `.mp3`, `.aif`, or `.aiff` files under `Assets/Audio/`. (`Assets/Audio/MusicTracks/` contains only `.asset` ScriptableObjects.)
- **Referenced in `Sfx.prefab`:** `53` unique `.wav` files (across 48 types; only `Jump`, `DoubleJump` have 3 clips wired, `GateCross` has 2, and all other 45 entries have 1 clip wired).
- **Referenced outside `Sfx.prefab`:** `1` `.wav` file — `Assets/Audio/Sfx/SFX_AtomCollect_02.wav` is wired as a placeholder Voice clip on Note 03 (`PLACEHOLDER 03`) in `Assets/Data/NoteLibrary.asset`.
- **Completely unreferenced under `Assets/Audio/`:** **`88` `.wav` files**, split into two groups:

1. **5 Orphan / Unmapped `.wav` Files (No Matching `SfxType` or Legacy Duplicate):**
   - `Assets/Audio/Sfx/SFX_PowerAcquireLong_03.wav` *(no `SfxType`; candidate for `CeremonyClimax`)*
   - `Assets/Audio/Sfx/SFX_UiBack_03.wav` *(no `SfxType`; candidate for `MenuBack`)*
   - `Assets/Audio/Sfx/SFX_UiConfirm_03.wav` *(duplicate naming of `SFX_MenuConfirm_*`)*
   - `Assets/Audio/Sfx/SFX_UiHover_02.wav` *(duplicate naming of `SFX_MenuMove_*`)*
   - `Assets/Audio/Sfx/SFX_StarLost.wav` *(legacy unnumbered clip from `ElementoStarHudTools.cs`, superseded by `SFX_StarLost_01/02/03.wav`)*

2. **83 Unused Variation Clips (`_01` / `_02` / `_03`) of Existing `SfxType`s** (present on disk in `Assets/Audio/Sfx/`, not wired into `Sfx.prefab`'s `Clips[]` arrays):
   - `SFX_AtomCollect_01.wav` *(note: `_02` is in `NoteLibrary.asset`, `_03` is in `Sfx.prefab`)*
   - `SFX_BlockBreak_01.wav`, `SFX_BlockBreak_02.wav`
   - `SFX_CacheFlush_01.wav`, `SFX_CacheFlush_03.wav`
   - `SFX_CannonShoot_02.wav`, `SFX_CannonShoot_03.wav`
   - `SFX_ChargeGain_02.wav`, `SFX_ChargeGain_03.wav`
   - `SFX_Checkpoint_02.wav`, `SFX_Checkpoint_03.wav`
   - `SFX_CircuitComplete_02.wav`
   - `SFX_CoreChipLight_01.wav`
   - `SFX_CoreStamp_02.wav`
   - `SFX_CrackHit_02.wav`, `SFX_CrackHit_03.wav`
   - `SFX_CrumbleFall_02.wav`, `SFX_CrumbleFall_03.wav`
   - `SFX_CrumbleWarn_01.wav`, `SFX_CrumbleWarn_03.wav`
   - `SFX_Dash_02.wav`, `SFX_Dash_03.wav`
   - `SFX_DashBoost_02.wav`, `SFX_DashBoost_03.wav`
   - `SFX_Death_02.wav`, `SFX_Death_03.wav`
   - `SFX_DiamondCollect_01.wav`, `SFX_DiamondCollect_03.wav`
   - `SFX_EndCardOpen_02.wav`
   - `SFX_FireJetOn_01.wav`, `SFX_FireJetOn_03.wav`
   - `SFX_FireJetWarn_01.wav`, `SFX_FireJetWarn_02.wav`
   - `SFX_GateCross_03.wav`
   - `SFX_GlideOpen_02.wav`, `SFX_GlideOpen_03.wav`
   - `SFX_GravityFlip_01.wav`, `SFX_GravityFlip_03.wav`
   - `SFX_GroundPoundImpact_02.wav`, `SFX_GroundPoundImpact_03.wav`
   - `SFX_GroundPoundStart_01.wav`, `SFX_GroundPoundStart_02.wav`
   - `SFX_HazardHit_02.wav`, `SFX_HazardHit_03.wav`
   - `SFX_Land_02.wav`, `SFX_Land_03.wav`
   - `SFX_LaneEnter_02.wav`, `SFX_LaneEnter_03.wav`
   - `SFX_LeaperLeap_02.wav`, `SFX_LeaperLeap_03.wav`
   - `SFX_LeaperSplash_02.wav`, `SFX_LeaperSplash_03.wav`
   - `SFX_LeaperWarn_02.wav`, `SFX_LeaperWarn_03.wav`
   - `SFX_LevelFinish_01.wav`, `SFX_LevelFinish_03.wav`
   - `SFX_MenuConfirm_02.wav`
   - `SFX_MenuMove_01.wav`
   - `SFX_NewBestStamp_01.wav`, `SFX_NewBestStamp_02.wav`
   - `SFX_PadLaunch_01.wav`, `SFX_PadLaunch_03.wav`
   - `SFX_PowerUp_01.wav`, `SFX_PowerUp_02.wav`
   - `SFX_RechargeReturn_01.wav`, `SFX_RechargeReturn_03.wav`
   - `SFX_RechargeUse_01.wav`, `SFX_RechargeUse_02.wav`
   - `SFX_Respawn_01.wav`, `SFX_Respawn_02.wav`
   - `SFX_StarLost_01.wav`, `SFX_StarLost_03.wav`
   - `SFX_StompImpact_01.wav`, `SFX_StompImpact_03.wav`
   - `SFX_StompWarn_01.wav`, `SFX_StompWarn_02.wav`
   - `SFX_TimeDecrypt_02.wav`
   - `SFX_TimeOrbCollect_02.wav`, `SFX_TimeOrbCollect_03.wav`
   - `SFX_TimeOrbMalus_02.wav`, `SFX_TimeOrbMalus_03.wav`
   - `SFX_WallJump_02.wav`, `SFX_WallJump_03.wav`

*(Note: 3 additional `.wav` files exist outside `Assets/Audio/` at `Assets/Cinematics/Archive/AUDIO_1.wav`, `AUDIO_2.wav`, `AUDIO_3.wav` — all 3 are referenced by `Assets/Data/NoteLibrary.asset`.)*

### 4.3 Scene `Sfx` Prefab Overrides Check (All 61 Non-Legacy Scenes)
- **`Assets/Prefabs/Managers/LevelCore.prefab`:** Nests `Assets/PREFABS/Managers/Sfx.prefab` with only standard Transform + `m_Name` overrides (**0** `Sfx` script/clip overrides).
- **All 49 scenes containing `LevelCore`:** **0** scenes have any override on `LevelCore > Sfx` (`Sounds`, `MasterVolume`, `VoiceCount`, `HearDistance`, `MaxPan`).
- **`Assets/Scenes/Hub/HUB.unity`:** Instantiates `Sfx.prefab` directly (no `LevelCore`), with only standard Transform + `m_Name` overrides (**0** `Sfx` script/clip overrides).
- **Scenes with NO `Sfx` prefab / `LevelCore`:** `Assets/Scenes/Menus/MainMenu.unity`, `Assets/Scenes/Boot.unity`, `Assets/Scenes/Levels/World1_Fire/W1_CINE_ENDING.unity`, `Assets/Scenes/Hub/OLD_HUB.unity`, `Assets/Scenes/Demo/PREFAB_list.unity`, and the 6 `Assets/Cinematics/*.unity` scenes. *(Important: `MainMenu.unity` must have `Sfx.prefab` added before `MainMenu.cs` can play UI sounds via `Sfx.Play`.)*

---

## 5. Proposed Master Sync Summary

### 5.1 Current `SfxType` Counts
- **Total `SfxType` entries in `Sfx.cs`:** `48` (indices `0–47`)
- **Actually called by active runtime scripts:** `47`
- **Unused in active runtime scripts:** `1` (`26 = LaneEnter`, leftover from removed `DashZone.ZoneMode.Lane`; still kept as `FallbackOf(MenuMove)` and could optionally be repurposed for `GustLane` instead of adding a new entry, though keeping enum semantics clean is safer)
- **Broken on `Sfx.prefab`:** `1` (`38 = TimeOrbMalus`, duplicated entry overwrites valid clip with missing GUID `81652031b64c342cc8dbc59c138d77c5`)

### 5.2 Exact Append-Only New `SfxType` List (Add at END of `Sfx.cs`, Never Reorder `0–47`)

Naming matches `Sfx.cs` PascalCase and Audio Studio export format `SFX_<SfxType>_01.wav` (folder: `Assets/Audio/Sfx`).

#### Must-Have (Indices `48–80` — 33 entries)
```csharp
    // --- UI, Menus, Shop & Cards (Must-Have) ---
    MenuOpen,            // 48  CabinetMenu / ShopTerminal / LevelSelectTerminal open
    MenuClose,           // 49  CabinetMenu / ShopTerminal / LevelSelectTerminal close
    MenuBack,            // 50  Back / cancel (can wire existing SFX_UiBack_03.wav)
    MenuDeny,            // 51  Locked level, insufficient diamonds, locked archive slot
    ShopPurchase,        // 52  Buying a skin in ShopTerminal (replaces DiamondCollect)
    SkinEquip,           // 53  Equipping an owned skin in ShopTerminal
    PowerCardOpen,       // 54  PowerCard "NEW POWER" blueprint opens
    AlertAlarm,          // 55  SystemAlertCard boss alarm bell/siren pulse
    AlertShatter,        // 56  SystemAlertCard shatters on close

    // --- Hub Progression (Must-Have) ---
    HubLockOpen,         // 57  HubLock puzzle permanently opens (bridge / chip / hatch)
    HubContactActivate,  // 58  HubContact / HubConductor activated
    HubContactExpire,    // 59  Timed HubContact / HubConductor fizzles out

    // --- Tutorial & Ceremony Flow (Must-Have) ---
    GridReveal,          // 60  Tutorial GridReveal neon floor fade-in
    CeremonyCharge,      // 61  PowerUnlockCeremony rising energy charge
    CeremonyClimax,      // 62  PowerUnlockCeremony burst / unlock (can wire SFX_PowerAcquireLong_03.wav)
    PowerOnWave,         // 63  PowerOnWave light wave sweeping the level

    // --- World Mechanics & Hazards (Must-Have) ---
    DashHoldCatch,       // 64  DashZone (Hold barrel) catches the ball
    WaterSplashIn,       // 65  Entering WaterZone (CoolantPool)
    WaterSplashOut,      // 66  Hopping out of WaterZone (CoolantPool)
    SwimStroke,          // 67  Swimming stroke in CoolantPool (replaces Jump)
    GustEnter,           // 68  Gliding into GustLane (or repurpose unused LaneEnter #26)
    UpdraftLift,         // 69  Gliding into UpdraftFan column
    AirCurrentWarn,      // 70  Intermittent GustLane / UpdraftFan warning blink
    LaserWarn,           // 71  LaserBeam flicker warning before firing
    LaserOn,             // 72  LaserBeam activates
    PolarityWarn,        // 73  PolarityPanel warning flash
    PolarityOn,          // 74  PolarityPanel activates (Electrify / Flip pulse)
    MemoryLeakWarn,      // 75  MemoryLeak jellyfish warning flicker
    MemoryLeakDischarge, // 76  MemoryLeak electric kill ring activates
    DataStreamWarn,      // 77  DataShards (Stream mode) warning blink
    DataStreamOn,        // 78  DataShards (Stream mode) activates

    // --- Boss: OVERHEAT.SYS (Must-Have) ---
    HeatWaveSurge,       // 79  HeatWave catch-up surge roar (or wire HeatWave.SurgeRoar)
    HeatMeltBite,        // 80  HeatMelter devouring a block/prop (or wire HeatMelter.BiteSound)
```
*(Note: `HeatWave.Hum` is a continuous pitch/volume-modulated loop, so it should remain a dedicated looping `AudioClip` on `HeatWave.prefab`'s `Hum` `AudioSource` — e.g. `SFX_HeatWaveHum_Loop.wav` — rather than a one-shot `SfxType`.)*

#### Nice-to-Have (Indices `81–96` — 16 entries)
```csharp
    // --- Polish & Distinct Variants (Nice-to-Have) ---
    ToastNotify,         // 81  CabinetMenu "FILE RECOVERED" toast banner
    MediaWindowOpen,     // 82  ArchiveMediaWindow CRT popup opens
    PowerCardClose,      // 83  PowerCard dismissed
    PromptAppear,        // 84  ControlPrompt / TutorialSign fades in
    HubChipPowerOn,      // 85  HubSocketGlow world chip powers up
    GravityShaftEnter,   // 86  Entering purple GravityShaft in Hub
    TitleReveal,         // 87  TitleScreen / TitleCard "EKA-87" neon ignition
    TitleDive,           // 88  TitleScreen camera dive into Hub
    PortalDive,          // 89  LevelExitSequence dive into End_Portal tunnel
    VaporPadFlip,        // 90  VaporPad ceiling flip distinction
    IcePadFlip,          // 91  IcePad floor return distinction
    SuperPadLaunch,      // 92  Ground-pound super launch on BouncePad / Orb_Earth
    LaserOff,            // 93  LaserBeam shuts off
    PlatformStart,       // 94  MovingPlatform elevator start (replaces StompWarn)
    PlatformArrive,      // 95  MovingPlatform elevator arrive (replaces StompImpact)
    IcicleLaunch,        // 96  IcicleShard launches off ceiling/wall
```

### 5.3 Not Verified
- **Live Editor / Runtime Playback:** Not verified (audit was static file-based only; Unity Editor Play Mode and WebGL builds were not run).
- **Audio Waveform / Loudness / Clip Quality:** Not verified (`.wav` binary contents were not listened to or analyzed).
- **External HTML Audio Studio File:** Not verified (not present inside this repository; only Unity WebGL `Builds/*/index.html` exist in the repo).
- **`MusicTrackAsset.WebGLFallbackClip` Assignments:** Not verified across the 50+ `.asset` files under `Assets/Audio/MusicTracks/`.
- **`Legacy/` and `Assets/ThirdParty/`:** Excluded per audit instructions (not read / not verified).
- **Origin of Missing GUID `81652031b64c342cc8dbc59c138d77c5`** on `Sfx.prefab`'s duplicate `TimeOrbMalus` entry: confirmed absent from all non-Legacy/non-ThirdParty `.meta` files; whether it ever existed in `Legacy/` or was deleted is not verified.
