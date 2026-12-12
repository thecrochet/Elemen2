# EKA-87 (Elemento): Agent Rules (source of truth)

EKA-87 is a 2.5D precision platformer with a 3D explorable hub, in Unity 6 (6000.3, URP 17.3, New Input System,
Cinemachine 3, Kinematic Character Controller). It is also a showcase of Unity technology. The user designs,
Claude reviews important changes, and agents (Antigravity, Claude Code) execute one task at a time.
The user is new to programming: explain in plain words.

## Read order (load only what the task needs)
1. This file (always).
2. `AI_CONTEXT/CURRENT_TASK.md` (always: it is the task, and its `Mode:` line decides your permissions).
3. Only the docs on its `Docs to read:` line. Nothing else unless you hit a real blocker.

## Modes (set by the `Mode:` line of CURRENT_TASK.md)
| Mode | You may | You may not |
|---|---|---|
| `audit` | read anything the task needs, write the one report/plan file the task names | change the project |
| `level` | everything in "Level permissions" below | code, prefab assets |
| `build` | everything in `level`, plus create/edit `.cs` files, prefabs and editor builders **only inside the folders listed on `Files you may touch:`** | anything outside those folders |

### Level permissions (level and build modes)
- Create or duplicate the scene the task names; place, parent and remove objects you added.
- Use existing prefabs and `GameObject > Elemento` menus; set any Inspector value on scene instances.
- Add or remove components on scene objects (scene overrides). Never Apply overrides to a prefab asset.
- For a new look, duplicate a material into a new one. Never edit an existing shared material.

### Build permissions (build mode only)
- Inspector first: before writing code, check whether a field, component or prefab variant already does it.
  If yes, use that and say so.
- New code is small, commented in plain words, and keeps every existing Inspector default working.
- Editor builders (menu items) show a dialog listing everything they will create, change or delete, wait for
  OK, and only touch objects under their own root object. Builders must be safe to run again.
- After any script change: compile, read the Console. 0 new errors, 0 new warnings.

## Always forbidden (every mode)
- Git writes (commit, push, pull, merge, reset, restore, stash, switch). `git status`, `git diff`, `git log` are fine.
- Packages, Project Settings, Quality Settings. Build Settings only to add a scene the task names.
- Deleting, renaming or moving existing assets, unless the task names them.
- Reordering enum values (`PowerUpType`, `PowerMask`, `DashZone.ZoneMode`, `NeonBlock.AnchorType`, `VfxType`,
  `SfxType`, `HitSource`): append only.
- Writing `.unity` / `.prefab` YAML by hand, or temporary `.cs` files to get around a limit.
- Input smoothing or sluggish acceleration in `CC_ELEMENTO`. Controls stay tight everywhere.

## Numbers: what to read and what to decide
- **Gameplay tuning** (speeds, jump heights, dash distance, timings already in scripts/prefabs): read them,
  never invent them. Write "not verified" for anything you did not check.
- **Layout and design** (positions, sizes, how many platforms, where a secret goes) inside the brief's targets:
  that is your job. Decide, log the decision in the task's plan file, move on.

## Keep moving (anti-loop rules)
- Analysis budget: after the docs on `Docs to read:` plus about 10 project lookups, start acting (or, in audit
  mode, start writing). More reading needs a reason you can name.
- Never run the same query or read the same file more than twice. If a result is unclear, note it and continue.
- Unsure but reversible? Make the most reasonable choice, write it under "Assumptions" in your report, continue.
- Stop and ask ONLY when: the next step deletes or overwrites the user's work, needs a file outside the
  allowed list, contradicts the 4 pillars, or the task contradicts itself. Ask once, clearly, then wait.
- If the Unity CLI cannot reach the Editor after 2 tries, stop and report. Do not search for workarounds.
- A multi-session task keeps a checklist file (named in the task). Tick items as they finish so the next
  session resumes there instead of re-analysing.

## Unity Editor access (Unity Pipeline)
- The Editor is already open. Drive it with the Unity CLI (`unity` command) through the Unity Pipeline package,
  using the `unity-pipeline` skill. Start with `unity status`, then `unity command` to list commands. Never guess names.
- Never launch Unity or search for `Unity.exe`. Never leave the Editor in Play mode.
- Batch scene work into few `eval` calls and read the result back after each.

## Efficiency
- Never read `AI_CONTEXT/PARTICLE_DUMP*.txt`, `Library/`, `Temp/`, `Logs/` unless the task names them.
- Search before you read; read ranges of long files. Do not re-read a file you just edited.
- Print short results (names, positions, values), never whole hierarchies or files.
- One task per chat / session.

## Report format (end of every task or session)
1. Files changed (path, one line each). Run `git status` first; flag anything outside the allowed list.
2. How to verify in the Editor (exact steps).
3. Inspector slots the user must wire by hand (object, field, value), or "None".
4. Assumptions and decisions you made; anything unverified, risky or surprising.
Keep it short.
