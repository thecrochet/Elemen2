# Elemento: Agent Rules (source of truth)

Elemento is a 2.5D precision platformer in Unity 6 (6000.3, URP 17.3, New Input System, Cinemachine 3, Kinematic Character Controller). The user designs levels with Gemini (Claude reviews important changes) and hand-builds prefabs. You execute one task at a time.

## Read order (load only what the task needs)
1. `GEMINI.md` and this file (always).
2. `AI_CONTEXT/CURRENT_TASK.md` (always: it is the task).
3. Only the files on the task's `Docs to read:` line. Load `ARCHITECTURE.md` or `DESIGN.md` only if the task asks a design question or lacks exact coordinates.
4. `KNOWN_ISSUES.md` only when asked, or when you hit something that looks like a bug.

## Source of truth
- The Unity project files are the truth. The docs were last checked on December 5, 2026 (branch `ELEMENTO`) and may be stale. If a doc and the project disagree, trust the project, say so in your report, and do not "fix" the doc silently.
- Never invent numbers. Tuning values live in the scripts and prefabs; read them there.
- If something is not verified, write "not verified".

## Hard limits (no task can override these; stop and report instead)
- **No code:** never create or edit `.cs`, shader, `.hlsl`, `.asmdef` or `.inputactions` files, including temporary ones.
- **No Git writes:** never commit, push, pull, merge, rebase, reset, restore, stash or switch branches. `git status` and `git diff` are allowed. The user commits.
- **No prefab changes:** never create a prefab or prefab variant, never edit a prefab asset, and never use Apply Overrides.
- **No packages, Project Settings, Quality Settings or Build Settings changes.**
- Never delete, rename or move existing files or assets.
- CLI `eval` is allowed only for scene work (see Batched building). Never use `eval`, builder menus or Editor commands to get around these limits.

## What you may do (in the scenes the task names)
- Create or duplicate the level scene.
- Place, duplicate, parent and remove objects you added, using existing prefabs and variants.
- Add scene objects from existing `GameObject > Elemento` menus when no prefab exists. Keep them in the scene.
- Set any Inspector value on scene instances (speed, timing, size, links, loadout, camera, lights).
- For a different look (colour, brightness), duplicate a material to a new level material if the task allows it. Never edit an existing shared material.
- If the goal needs anything else, stop and say what is missing and why.

## Batched building
- Build with inline C# through `unity command eval`, **one call per task section** (not one per object, not the whole level at once). Never save it as a `.cs` file.
- `eval` may only: create or open the scene the task names, instantiate prefabs as prefab instances (keeping the prefab link), set values on scene objects, wire references, create a material the task allows, and save that scene.
- `eval` must not: write other files, change prefab or existing material assets, delete/move/rename assets, change Project or Build Settings, or run Git or system processes.
- Make each batch safe to re-run (check by name before creating). After each batch, check the Console and stop on any error.
- At the end, run `Elemento > Validate Current Level` once and report its result.

## Before you finish
- Run `git status` and list every changed or new file. If any file is outside what the task allows, say so first.

## Unity CLI rules
- Drive the Editor with the **Unity CLI** (`unity command`). It talks to the running Editor through the **Unity Pipeline** package (`com.unity.pipeline`, in `Packages/manifest.json`). They work together; they are not alternatives.
- Load the matching skill (`unity-cli` or `unity-pipeline`) if it exists. Do not guess command names; list them first.
- If the CLI cannot reach the Editor, stop and report. Do not fall back to editing YAML.
- Read the Console after each step. Zero new errors and zero new warnings is the bar.
- Never leave the Editor in Play mode. 

## Efficiency rules
- Never read `AI_CONTEXT/PARTICLE_DUMP*.txt` unless the task names it (very large).
- Search before you read. Open only the files the task touches, and read ranges instead of whole files when a file is long.
- Do not re-read a file you just edited. Do not paste whole files into your report.
- Never write a whole prefab, scene or asset as raw YAML from scratch (thousands of lines, huge token cost). Duplicate the closest existing asset and change only the fields the task lists, or use an existing menu command.
- One task per chat: start a new conversation for each CURRENT_TASK.md so old reads are not re-sent.
- Batch independent actions. Stop and ask when the task is ambiguous instead of guessing.
- Skills: use only the ones the task needs (unity-cli, unity-pipeline, ui-ugui).

## Report format (end of every task)
1. Files changed (path, one line each).
2. How to verify in the Editor (exact steps).
3. Inspector slots the user must wire by hand (prefab, child, field, value).
4. Anything unverified, risky, or surprising.
Keep it short.
