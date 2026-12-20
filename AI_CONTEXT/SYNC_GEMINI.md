# SYNC_GEMINI: Refresh Gemini Project Snapshot

Read `AGENTS.md` and `GEMINI.md`. **This file overrides `AI_CONTEXT/CURRENT_TASK.md`.**

## Rules
- **Strictly read-only:** only overwrite `AI_CONTEXT/GEMINI_SYNC.md`. Do NOT modify any scripts, scenes, prefabs, materials, settings, or Git state.
- Use `unity-pipeline` (`unity command ...`). If the Editor cannot be reached, stop and report.
- Never leave the Editor in Play Mode.

## Steps
1. Verify Editor connection:
   ```powershell
   unity status
   ```
2. Run the silent snapshot exporter via `unity-pipeline`:
   ```powershell
   unity command script eval --caller plugin --skill unity-pipeline "return GeminiSyncExporter.ExportSilent();"
   ```
3. Check the live Console and read `AI_CONTEXT/CURRENT_TASK.md`:
   ```powershell
   unity command console status
   unity command console get --level error --tail 5
   unity command console get --level warn --tail 5
   ```
4. Append a short **Live Editor Check** section at the bottom of `AI_CONTEXT/GEMINI_SYNC.md`:
   - Current Console error and warning counts (from `groundTruth.consoleErrors` / `groundTruth.consoleWarnings`), plus the first 5 error/warning messages if any exist.
   - A 3-line summary of what `AI_CONTEXT/CURRENT_TASK.md` currently says (goal, mode/status, next or remaining work).
5. Confirm Editor is not in Play Mode (`unity command editor status`).

## Report Format (3 short bullets only)
- **Snapshot written:** `AI_CONTEXT/GEMINI_SYNC.md` (with file size).
- **Console status:** error count, warning count, and Play Mode state.
- **Next step:** Drop `AI_CONTEXT/GEMINI_SYNC.md` into Gemini's notebook before starting your design session.
