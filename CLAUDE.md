# EKA-87 (Elemento): Claude Code entry

@AGENTS.md

The rules in AGENTS.md apply to you exactly as they apply to Antigravity. Below: Claude Code extras only.

## Spend the usage limit carefully
- Read only what the task needs. Never read `Library/`, `Temp/`, `Logs/`, `PARTICLE_DUMP*.txt`, or `.unity` /
  `.prefab` / `.mat` YAML. Ask the Editor through the `unity` command line instead, and print short results
  (names, positions, field values), never whole hierarchies.
- Do not re-read a file you already read this session unless it changed.
- Batch Editor work: one `eval` per group of objects, then one read-back.
- Long builds go in a re-runnable editor builder (menu item with a confirmation dialog), not in hundreds of
  separate edits.
- Multi-session tasks (like the hub) keep a checklist file (`AI_CONTEXT/HUB_PLAN.md`). Tick each item the
  moment it is done, so a fresh session can resume after `/clear` or after the usage limit resets.
- When you hit about 70 % of the context, finish the current item, tick it, and stop with a report.

## Unity Pipeline
If the `unity-pipeline` skill is not found under `.claude/skills/`, use the `unity` command
directly (`unity status`, then `unity command`) and tell the user to copy the skill folder there.
