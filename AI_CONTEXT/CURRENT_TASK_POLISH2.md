# CURRENT_TASK — POLISH2: callout prompts, PRESS START keys, fade to black into the HUB title (build)

Mode: build
Docs to read: `AI_CONTEXT/TUTORIAL_PLAN.md` (only sections T2a, T2c, CINE3, POLISH1), `CODING_RULES.md`, `KNOWN_ISSUES.md` (item 8, input conflicts)
Files you may touch: see "Allowed files" below.

Agent: Claude Code. Do POLISH1 first. Add a "POLISH2" section with a tick checklist at the end of `TUTORIAL_PLAN.md` and keep it updated.
Input: never change bindings in `InputSystem_Player.inputactions`; if Esc / Start is shared with another action that would fire on the title, report it.

## Rules
- No git writes. Do not edit `ProjectSettings/` or `Packages/`.
- Before running any builder/editor script that creates or changes assets or scenes, list what it will create/change and WAIT for the user's OK.
- Prefer Inspector values; every new number in the Inspector with a tooltip. 0 GC per frame. Flashes OFF: nothing blinks.

## Allowed files
`Assets/Scripts/Flow/Tutorial/**` (TutorialSign, HesitationHint, ButtonPrompt…), a new `CalloutPrompt` prefab + material in the tutorial folders, `Assets/Scripts/Flow/Title/**`, `Assets/ART/Shaders/Title/**`, `Assets/ART/Materials/Title/**`, `MainMenu.cs`, `W0_Tutorial.unity`, `HUB.unity`, `TUTORIAL_PLAN.md`.

## 1. Hint prompts become a small callout from the ball
Keep ALL the timing of today (a hint shows only if the player hesitates or fails, hides for good once the action is done, device-aware). Only the look changes. Reference: the user's mock-up "[A] JUMP": a thin line leaves the ball (small dot on the ball's edge), goes up diagonally, then runs horizontally under a short label.
- Label: Share Tech Mono (already in `Assets/ART/Fonts/TMP/`), uppercase, `[A] JUMP` / `[SPACE] JUMP`, `[A] WALL JUMP`, `[RT] RUN` / `[SHIFT] RUN` (from the real bindings, as `ButtonPrompt` does today). Small and clean: about 26 px high at 1080p (a bit bigger than the mock-up), cold white-cyan at reduced alpha, a soft glow only.
- Appear: the line draws out of the ball (about 0.25 s), then the label fades/types in. Hide: the reverse. Flashes OFF: plain fades.
- It follows the ball smoothly in screen space, flips to the other side when near a screen edge, never covers the ball, always fully on screen.
- Inspector: font size, line lengths and angle, offsets, colours, draw/hide times, follow smoothing. Make it ONE reusable prefab `CalloutPrompt` used by the 3 hints; the old big signs are switched off, not deleted.

## 2. PRESS START opens only with Start
On the HUB title, today any key or button works. Only these may open it: gamepad Start, and the keyboard key bound to the pause/menu action (Esc today). Read the binding from the input actions (the action the pause menu uses) so a rebind still works. Everything else does nothing. Change the label if needed so the screen tells the truth for the last device used (e.g. "PRESS START" / "PRESS ESC"); report what you chose.

## 3. Clean fade to black between the tutorial reveal and the HUB title
Today, after the frame closes, the frozen level picture and grid cross-fade into the HUB and it looks messy. New end of the reveal:
1. the outer frame closes (as now);
2. the frozen level picture, its grid and the lead-in lines fade to BLACK (`FadeOut` about 0.6 s);
3. hold black (`BlackHold` about 0.3 s): the HUB is activated here, its hitch hidden;
4. the HUB title fades in from black (frame, text, grid floor; `FadeIn` about 0.8 s);
5. then PRESS START appears.
Put `EndMode` (FadeToBlack / CrossFade = today) and the 3 times in the Inspector, default FadeToBlack. Flashes OFF unchanged (fades only).

## Done when
- Screenshots in `Recordings/POLISH2/`: each of the 3 callouts on keyboard and on gamepad, a callout near a screen edge, the reveal at frame closed / black / title fading in / PRESS START.
- Proof that other keys and buttons do nothing on the title and that Start / Esc work.
- Console 0/0, 0 GC from new code. ONE build in `Builds/POLISH2/`, then STOP with a short user checklist.
