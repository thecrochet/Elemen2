# CURRENT_TASK — POLISH3: the title stays over the tutorial world; the HUB appears only after Start (build)

Mode: build
Docs to read: `AI_CONTEXT/TUTORIAL_PLAN.md` (only sections CINE3, POLISH2), `CODING_RULES.md`
Files you may touch: `Assets/Scripts/Flow/Title/**`, `Assets/ART/Shaders/Title/**`, `Assets/ART/Materials/Title/**`, `Assets/Scripts/Flow/Tutorial/**`, `HubFadeIn.cs`, `MainMenu.cs`, `W0_Tutorial.unity`, `HUB.unity`, `TUTORIAL_PLAN.md`.

Add a "POLISH3" checklist at the end of `TUTORIAL_PLAN.md` and keep it updated. Before writing any scene or asset, list the changes and wait for the user's OK. No build unless the user asks: test in Play mode.

## What the user wants (in their words)
"I didn't want the fade to black when we go to the title. On this slate I just want to see the title with the tutorial props a bit faint in the background, like a big city. Give more space to the title we see for the first time. Core idea: not feeling a transition. I just want the HUB to be visible after we press Start."

## New flow (tutorial path only; Boot with a save keeps today's HUB title, unchanged)
1. Ceremony → pull-back to the aerial view → the frame draws ON out of the level (unchanged).
2. **No fade to black, no HUB yet.** When the frame closes, the title appears inside it OVER THE LIVE TUTORIAL WORLD, still in `W0_Tutorial`:
   - the lit tutorial world dims to a faint skyline (`WorldDim`, start about 0.25 of its climax brightness): props and terrain read like a distant city behind the title;
   - optional very slow camera drift (`DriftSpeed`, start 0.3 u/s, 0 = still), so the city feels alive;
   - motes/plumes/arcs may stay on at low strength if they look good; nothing flashes (Flashes OFF safe).
3. **More room for the first title:** EKA-87 bigger (`TitleScale`, start about 1.35) and the frame's inner details (crosshairs, ticks, overshoots) lighter (`DetailAlpha`, start about 0.5), so the name dominates. Same fonts and colours. PRESS START / PRESS ESC as in POLISH2 (only Start / Esc).
4. **On Start** (no menu on this path, straight in as decided in CINE3):
   - freeze the current image for the hand-over (the title doesn't move, so a frozen frame is invisible);
   - activate the HUB (already loaded in the background since the pull-back) UNDER the frozen image: its hitch is hidden;
   - inside the frame, cross-dissolve from the frozen tutorial city to the live HUB title view (`HandOverTime`, about 0.6 s). The frame lines and the title never blink or move during this;
   - then exactly today's HUB sequence: the ball glitches in, the dive, control.
5. Remove the fade-to-black end of POLISH2 from this path (keep the code if it is an `EndMode` option; set the tutorial to the new mode, call it `TitleOverWorld`).

## Rules
- All new values in the Inspector with tooltips (`WorldDim`, `DriftSpeed`, `TitleScale`, `DetailAlpha`, `HandOverTime`).
- No black frame, no flash, no visible jump of the frame or the text at the Start press (check frame by frame).
- If the HUB is not ready when Start is pressed, keep the title up (PRESS START keeps pulsing) until it is, then hand over. Never show a loading screen.
- 0 GC per frame from new code. Console 0/0.

## Done when
- Screenshots in `Recordings/POLISH3/`: title over the faint tutorial city (Flashes ON and OFF), mid hand-over, first HUB frame after the dive.
- A frame-by-frame list around the Start press: every frame is title-over-tutorial, the dissolve, or the HUB view. Worst frame time at the hand-over.
- Play the REAL tutorial ending once (ceremony included), not a shortcut.
- Then STOP and report (no build).