# CURRENT_TASK: Hub void fall, soft dissolve and return = PHASE E of the hub work (Claude Code)

Mode: claude-code-build
One session. Phases A, B, C and D1 (Fire unlock camera) are done and committed. D2 (the other worlds' cameras) comes AFTER this one.
Checked against branch `hub-work-ClaudeCode` at commit d0ed0c6 (Dec 24 2026). If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md` (Performance, Shader Rules). Nothing else unless a step names it.

Permission: a Claude Code build task. The user allows changes ONLY to the files listed below (confirmed in the chat message that starts the task).
All other AGENTS.md limits stay: no Git writes, no packages, no Project/Quality/Build Settings, never delete or rename assets, never leave Play mode on.
Scenes, prefabs and materials are changed through the Unity Editor (`unity-pipeline` skill), never as text. `HUB.unity` is the only scene to edit.

NEVER run the GPU profiler and NEVER draw the play camera into a render texture: it crashed Unity on Dec 24. Screenshots = the Game view at 1920x1080.
Frame times = log `Time.unscaledDeltaTime` from a script, not the Profiler.

## Goal
In the hub, falling into the void is not a punishment. The ball comes apart smoothly while it falls, then comes back together at its return point.
Calm, dreamy, quiet. It must not look or sound like a death.

## Decisions
- User, 2026-12-23: smooth disintegration in the void, not harsh; the ball rematerialises when it comes back. Hub only.
- User, 2026-12-23: the ball comes back at the last return point touched, as today (never the last ledge).
- User, 2026-12-23: two custom sounds, made by the user in the Audio Studio.
- Defaults the user can veto after seeing them: the times in section 2; the dip to dark in section 5; controls return before the ball is fully formed.
- Levels keep their instant death and respawn, unchanged to the frame.

## How it is today
- `RespawnManager` in `HUB.unity`: `KillY` -55, `KillTopY` 75, `RespawnDelay` 0.25 (its slider stops at 0.5). Past the line it calls `KillPlayer()`.
- `CC_ELEMENTO.Die()` stops the ball dead, plays `SfxType.Death` and the `VfxType.Death` burst. `Respawn()` plays `SfxType.Respawn` and its burst.
- `BallVisuals` hides the ball in the same frame as the death and shows it in the same frame as the respawn.
- So the Inspector alone cannot do this: there is no fade anywhere, and the ball disappears at once.
- The lowest floors in `HubLayout.asset` (Air) are at y -39.5. From the lobby the ball falls about 2 s before it reaches -55.
- Checkpoints in the hub are silent (`Sfx` > Checkpoint > Volume 0) and the hub `Sfx` has Use 3D Distance ON. Leave both as they are.
- `HubUnlockDirector` (D1) plays the world unlock shots: `IsPlaying` says one is running. It ends its shot cleanly by itself when the ball is
  `CharacterState.Dead` or jumps more than `RespawnJump`. Do not edit it.
- `HubLightDirector.LateUpdate` sends the ball's halo (`HaloStrength`) every frame: the fade needs a multiplier there.
- `ElementoMusicEngine` listens to the `Death` sound. In quiet mode that sound does not play, so the music does not react: that is what we want.
- Return points: `Checkpoint` boxes in the hub, plus the spawn point that `HubArrival` moves. Keep them.
- Ball shaders: most use `ElementCommon.hlsl`. The Christmas shop skins and the snow globe (Shader Graph) do not.

## Files you may touch
- New: `Assets/Scripts/Hub/HubVoidFade.cs`; `Assets/ART/Shaders/Ball/BallDissolve.hlsl`; `Assets/Prefabs/VFX/Hub/FX_VoidDissolve.prefab`,
  `FX_VoidReform.prefab` and their materials
- Edit: `RespawnManager.cs`, `CC_ELEMENTO.cs` (only the optional quiet parameter of section 3), `BallVisuals.cs`, `HubLightDirector.cs`; the ball and skin
  shaders the player can wear in the hub (one include + one call each); `SG_SnowGlobe_Crystal.shadergraph`; `HUB.unity`

## 1. When it starts
The fade starts when EITHER is true:
1. Free fall over the void, true without a break for `VoidTime` (0.35 s): falling, not gliding, not dashing, not in water or an air current, not on an `ElectricCable` (state `Cable`) or in a hold zone (state `Held`), more than
   `VoidDepth` (12 u) below the last ground, and nothing solid under the ball down to the kill line.
2. The safety line: y below `FadeLineY` (-42, just under the lowest floor), or above the matching top line for a flipped ball. Choose the top line above
   every ceiling the ball can roll on.
- From then on the fall cannot be cancelled. A player who can still save himself must never be taken: a long legal drop (Water to the lobby, the lobby
  into the open Air hatch) must never start it.
- Never during a world unlock shot (`HubUnlockDirector.Instance.IsPlaying`), the title screen or an open level list. If the ball does fall past the kill line
  during a shot, `RespawnManager` does exactly what it does today, so the shot ends cleanly.

## 2. The sequence: starting values, all in the Inspector with tooltips
| Beat | Seconds | What happens |
|---|---|---|
| 1 Dissolve | 0.7 | The ball breaks into small square cells, from the bottom up. The cells drift gently UP like the hub motes and fade. The ball keeps sinking and slows down softly, no sudden stop. Its halo dims with it. |
| 2 Travel | 0.3 | Nothing left but a few motes. The ball moves to its return point. |
| 3 Reform | 0.6 | Motes gather at the return point, the cells close from the bottom up, the halo comes back. |
- Controls return `ControlBack` (0.35 s) after the reform starts. A button held or pressed before that must not make the ball jump or dash.

## 3. Code
- `HubVoidFade` (one in the hub) runs the sequence. `RespawnManager` hands the fall to it when one exists; with none, it does exactly what it does today.
- Quiet mode: `Die(bool quiet = false)` and an optional `quiet` on `Respawn`: no death / respawn sound or burst. All the rest is the same code path, so
  resettable objects still reset.
- The motor is stopped during the dissolve. The soft sinking is done on the ball's VISUAL only, then put back exactly.
- `BallVisuals` keeps the ball visible while a fade runs, and accepts a dissolve amount (0 = whole, 1 = gone). Held orbs, the sail and the Earth charge fade
  or close at the start of beat 1.
- The Restart button in the hub: no wait, skip beat 1 and play only the reform.
- If the hub is left or disabled in the middle: the dissolve goes back to 0, the ball is whole, controls work.
- No allocation per frame. Nothing is instantiated during play.

## 4. The look
- `BallDissolve.hlsl`: one function, square cells + a little noise, with a thin soft edge in the ball's own colour. Driven by one global `_BallDissolve`, whose
  default 0 leaves every shader exactly as it is. At 0 the picture must be identical to before, in levels too.
- It works with EVERY skin the shop sells. If one cannot take the dissolve, it shrinks softly to nothing instead: say which one.
- Particles: at most 60, small squares, colour from the skin worn. No burst, no shockwave, no flash, no red, no camera shake.
- `GameSettings.Flashes` OFF: same sequence, no bright edge.

## 5. Camera
- The camera does not dive after the ball: it slows down softly while the ball dissolves.
- During Travel the picture dips to dark (about 80 %, never full black) and the camera jumps while it is dark, already behind the ball. No hard cut visible.
- The orbit camera and the mouse / right stick work normally right after.

## 6. Sound
- Nothing from `Death` or `Respawn`. The music never stops.
- Two optional clip fields with a volume each on `HubVoidFade`: `Dissolve Clip` and `Reform Clip`. The user makes both in the Audio Studio:
  `SFX_VoidDissolve_01.wav` (about 0.7 s, a soft airy crumble) and `SFX_VoidReform_01.wav` (about 0.6 s, the same idea reversed), in `Assets/Audio/Sfx/`.
- If the files are there, link them. If not, leave the fields empty (silence, no warning) and say so in the report. Never use another sound instead.
- Play them in 2D at the game's SFX volume (the Options slider must work on them).

## Done when
1. Screenshots 1920x1080: dissolve at 25 / 50 / 75 %, the dark moment, reform at 25 / 50 / 75 %. Base skin, one shop skin, one Christmas skin.
2. Fall once off the lobby and off each open world, and once upwards while flipped: right return point, normal gravity, no harsh sound.
3. Legal drops and saves never start it: Water to the lobby, the lobby into Air, a glide over the void, a late double jump back to the edge.
4. Mashing every button during the fade: nothing happens when the controls come back.
5. Ten falls in a row, and one Restart press during each beat: the ball is always whole and at the right size.
6. W1_L01: death and respawn as before, same delay, same sound, same picture.
7. The Fire unlock shot still plays to the end for both pads (`HubUnlockShots` > Play Test Shot, Test Route 0 and 1), and a death forced during it still
   gives the controls back.
8. Every save key written by a test is put back. Console: 0 new errors / warnings. No frame above 25 ms during the sequence (logged, no profiler).

## Report
AGENTS.md format, plus the screenshots, the final values, what you changed from this file and why, and what the user must do by hand.