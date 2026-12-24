# Elemento: Agent Rules (source of truth)

Elemento is a 2.5D precision platformer in Unity 6 (6000.3, URP 17.3, New Input System, Cinemachine 3, Kinematic Character Controller). The user designs levels with Gemini (Claude reviews important changes) and hand-builds prefabs. You execute one task at a time.

## Read order (load only what the task needs)
1. This file (always).
2. `AI_CONTEXT/CURRENT_TASK.md` (always: it is the task).
3. `AI_CONTEXT/ARCHITECTURE.md` for any level or scene task.
4. `AI_CONTEXT/DESIGN.md` for gameplay or level tasks.
5. `AI_CONTEXT/KNOWN_ISSUES.md` only when asked, or when you hit something that looks like a bug.

## Source of truth
- The Unity project files are the truth. The docs were last checked on December 24, 2026 (branch `main`) and may be stale. If a doc and the project disagree, trust the project, say so in your report, and do not "fix" the doc silently.
- Never invent numbers. Tuning values live in the scripts and prefabs; read them there.
- If something is not verified, write "not verified".

## Hard limits (only the two exceptions below can lift some of these; otherwise stop and report)
- **No code:** never create or edit `.cs`, shader, `.hlsl`, `.asmdef` or `.inputactions` files, including temporary ones.
- **No Git writes:** never commit, push, pull, merge, rebase, reset, restore, stash or switch branches. `git status` and `git diff` are allowed. The user commits.
- **No prefab changes:** never create a prefab or prefab variant, never edit a prefab asset, and never use Apply Overrides.
- **No packages, Project Settings, Quality Settings or Build Settings changes.**
- Never delete, rename or move existing files or assets.
- Do not use CLI `eval`, builder menus or Editor commands to get around these limits.

## Claude Code build exception (only when CURRENT_TASK.md says `Mode: claude-code-build`)
For Claude Code only, never for Antigravity / Gemini. It is active only when the user ALSO confirms the phase in the chat. Then, and only for the files listed in that phase:
- You MAY create and edit the listed `.cs`, shader and `.hlsl` files.
- You MAY create and edit the listed prefabs, materials, data assets and scene, through the Unity Editor (`unity-pipeline`, its `eval` included), never by editing them as text files.
- You MAY run a builder menu the task names. A menu that opens a dialog blocks the CLI: ask the user to click it.
- Still forbidden, always: Git writes, packages, Project / Quality / Build Settings, deleting, renaming or moving existing assets, and any file that is not listed.
- One phase per session. Stop and report at its end.

## Cinematics exception (only when CURRENT_TASK.md says `Mode: cinematic`)
Cinematics are built by Editor-only builder scripts, the same way as `EKA87TeaserBuilder.cs`. In a cinematic task, and only then:
- You MAY create NEW `.cs` files, and only the ones the task names, inside `Assets/Scripts/Cinematics/Editor/`. Each file is Editor-only (wrapped in `#if UNITY_EDITOR`).
- You MAY run the builder menu that you wrote in this task. It creates a NEW folder under `Assets/Cinematics/` with a new scene, Timeline, material and Volume profile.
- You MAY edit the `.cs` files you created in this task until they compile with 0 errors and 0 warnings.
- You may NOT edit any existing `.cs` file, including `EKA87TeaserBuilder.cs` and the runtime components `TeaserNeonDrawing`, `TeaserCameraMove`, `TeaserPath`, `TeaserGrow`. You may not write shaders. If a runtime component is missing a feature, stop and report.
- Every other hard limit above still applies. Read `AI_CONTEXT/CINEMATIC_BRIEF.md` before writing any cinematic code.

## What you may do (in the scenes the task names)
- Create or duplicate the level scene.
- Place, duplicate, parent and remove objects you added, using existing prefabs and variants.
- Add scene objects from existing `GameObject > Elemento` menus when no prefab exists. Keep them in the scene.
- Set any Inspector value on scene instances (speed, timing, size, links, loadout, camera, lights).
- For a different look (colour, brightness), duplicate a material to a new level material if the task allows it. Never edit an existing shared material.
- If the goal needs anything else, stop and say what is missing and why.

## Before you finish
- Run `git status` and list every changed or new file. If any file is outside what the task allows, say so first.

## Unity CLI rules
- Drive the Editor with the **Unity CLI** (`unity command`). It talks to the running Editor through the **Unity Pipeline** package (`com.unity.pipeline`, in `Packages/manifest.json`). They work together; they are not alternatives.
- Load the `unity-pipeline` skill if it exists (never the `unity-cli` skill). Do not guess command names; list them first.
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
- Skills: use only the ones the task needs (unity-pipeline, ui-ugui).

## Report format (end of every task)
1. Files changed (path, one line each).
2. How to verify in the Editor (exact steps).
3. Inspector slots the user must wire by hand (prefab, child, field, value).
4. Anything unverified, risky, or surprising.
Keep it short.