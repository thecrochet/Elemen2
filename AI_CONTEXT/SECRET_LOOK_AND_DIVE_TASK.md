# CURRENT_TASK: BAD SECTORS, final look and DESCEND (Claude Code)

Mode: claude-code-build
Three steps, L1 (the look, DONE on Jan 2), L1B (hazards and ball) and L2 (the dive), ONE PER SESSION. The user names the step in the chat. Do only that step, report, stop.
Written by reading `main` at d89d588 (Jan 2 2027), never tested in Unity. If the project disagrees with this file, trust the project and say so.
`[USER]` = decided. `[DEFAULT]` = proposed: ask the user about every one of the step before you start.

## Check first. If one is false, stop and say so
1. `SecretView.cs`, `SecretTemplateBuilder.cs`, `SecretSky.shader`, `SecretPixel.shader` are in the project and compile.
2. `LEVEL_TEMPLATE_SECRET` and `SECRETA_L01` to `L03` exist (made by `Elemento > Secret > Build Secret Template`).
3. The pictures are in `AI_CONTEXT/refs/`: `Secret_Fire_Portal_And_Themes.png`, `Descend_Storyboard.png`, and `secret_look_reference.py`. Look at them before you plan.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md` (L2 only).
Permission: only the files listed in the step. No Git writes, no packages, no Project / Build Settings, no build profiles, never delete or rename assets, never leave Play mode on.
Scenes, prefabs and data are changed through the Unity Editor (`unity-pipeline`), never as text. No shader variants (`multi_compile`).
Saves: before any Play test ask the open Editor for `SaveFile.Folder`, copy that folder away, put it back at the end and prove it is identical.
Start with a short plan (files, objects, risks) and wait for the user's yes.

---------------------------------------------------------------------------------------------------
# STEP L1: the look

## Decided
- [USER] Flat 2D from the side, dark, big pixels, brick blocks with a black heart, few colors. Target: the big picture of `Secret_Fire_Portal_And_Themes.png`.
- [USER] The ball is the light, but the platforming stays fair: never blind (see Readability).
- [USER] One palette and one theme per portal. Portal A (Fire) = DEAD HEATSINK, amber. The other themes are NOT part of this task.
- [USER] No prefab is remade. Only block materials, the background and the camera picture change.
- [USER] The black hole is the start portal of these levels.

## 1. The pixel grid
- One pixel is ALWAYS 1/16 of a world unit. 16:9 shows 24 x 13.5 units = 384 x 216 pixels, so each one is 5 x 5 on a 1080p screen.
- In `SecretView`: replace `PixelsHigh` by `PixelsPerUnit` (16). Number of rows = height of the view x 16. The normal framing (distance 32) shows 24 units wide. A Camera Zone that goes farther shows MORE pixels, never bigger ones.
- The grid stays stuck to the world, as `_Shift` does today. The bricks and the grid must fall on the same pixels.

## 2. Blocks: new `SecretBlock.shader`
- For `NeonBlock` cubes, and for shapes of `NeonShapeMesh` (read how `NeonGrid.shader` finds the edges of both). World size read from the object, like NeonGrid.
- Everything is computed at the middle of a 1/16 u pixel. A moving block computes it in its own space, so its bricks never swim.
- Recipe in `scene()` of `secret_look_reference.py`: bricks 16 x 8 pixels with an offset every second row, dark mortar, some lighter and some damaged; top edge 1 pixel very bright then 1 pixel bright; left and right edges 1 pixel; the last 4 pixels at the bottom look eaten; darker and darker toward the inside until black.
- The shade (0 to 7) is turned into one of the 8 colors of the palette, with the 4 x 4 dither.
- Put it on `M_Level_Secret`, `M_Level_Secret_Walls`, `M_Ledge_Secret`, `M_OneWay_Secret`. Keep these names: the Level Sketcher writes them. One-way platforms must still read as different from solid blocks [DEFAULT: only the top edge and 4 pixels of bricks, see-through below].

## 3. The light of the ball
- Reuse the position `BallGlow` already sends. Full near the ball, gone at about 6 u, in dithered steps.
- It acts on blocks and background only. Hazards, diamonds, portals, orbs, gates and the ball keep their own light everywhere.
- Turn off the dark shades of `SecretPixel.shader` on what is already drawn with a palette, if it dithers twice.

## 4. Readability [USER]
- The top edge of every solid block is always visible on the whole screen, also far from the ball: about half of its full light. Side edges about a third. Both are sliders ("Edge far from the ball").
- The background is always darker than the block edges, everywhere, also next to the ball.
- Fairness test: a picture with the light of the ball at 0. Every place to land, every wall to jump on, every hazard and the finish must be found in 2 seconds. Show it to the user.

## 5. The theme of a portal: new `SecretLook` (ScriptableObject, Create > Elemento > Secret Look)
- 8 colors, the background material, light radius and strength, edge light far from the ball.
- `SecretView` gets `Look` (the theme) and `Variation` (a number: the same background, other fins, chains and holes), so the 3 levels of a portal do not look the same.
- Changing `Look` in the Inspector changes the whole level at once. Nothing else to touch.
- Create `Look_A_Heatsink` in `Assets/Data/Secret/`. Colors in `PAL['amber']`.

## 6. Background: `SecretSky.shader`
- A drop-down `Scene`: Heatsink, Void (numbers and `if`, no variant). Recipes: `bg('heat')` and `bg('void')`. Write it so a new scene is one new function.
- Slow parallax, moving by whole pixels.
- Cost: draw it ONCE PER GAME PIXEL, not per screen pixel: a small target (about 385 x 217) filled by a pass before the opaque objects, shown by the `Sky` quad with point sampling. This is the biggest saving of this task.

## 7. The hole is the start
- A black hole about 4.3 u wide behind the spawn point, behind the play plane, drawn with the same pixels: black disc, 2 pixel ring (pale violet, darker on one side), broken thin circles that turn slowly toward it. Violet in every theme. Recipe: `hole()`.
- In `LEVEL_TEMPLATE_SECRET` and the 3 test levels: it replaces the LOOK of `StartPortal`. The spawn point does not move. No collider.
- After a death the ball comes back at once beside it, with no animation.

## Files
New: `SecretBlock.shader`, `SecretHole.shader` (`Assets/ART/Shaders/Secret/`), `SecretLook.cs` (`Assets/Scripts/Secret/`), `Assets/Data/Secret/Look_A_Heatsink.asset`, the materials they need in `Assets/ART/Materials/Secret/`.
Edit: `SecretView.cs`, `SecretTemplateBuilder.cs` (so a rebuild gives the same result), `SecretSky.shader`, `SecretPixel.shader`, the 4 block materials, `LEVEL_TEMPLATE_SECRET`, `SECRETA_L01` to `L03`.

## Done when
1. Pictures 1920 x 1080 of the 3 test levels next to the reference, the fairness picture of each, and one at 16:10.
2. Camera moving slowly then fast: no swimming bricks, no flicker of the thin edges. A moving platform too.
3. A level with one of each: one-way, slope, moving platform, crumbling block, dash wall, cable, orb, gate. Nothing looks broken or unreadable. List what does not fit.
4. `SecretView` off: a normal level is exactly as before.
5. GPU and CPU time of `SECRETA_L02` and of `W1_L04`, same resolution, with the `Web` quality level. Goal: the secret level is not slower. Give the numbers.
6. 0 garbage per frame. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
# STEP L1B: hazards, ball and special blocks

L1 is done: blocks, background, hole and readability are right, do not change them. What is left is everything that is NOT a brick: next to the reference it looks washed out.
Target: the big picture of `Secret_Fire_Portal_And_Themes.png`. Recipes: the spikes, the saw and the ball in `scene()` of `secret_look_reference.py`.

1. **Spikes**: pure red, 4 flat shades (`3a0208`, `a50b16`, `ff2a2a`, `ff9a80`): bright left side, dark right side, light only on the left edge. Today they are pale pink, half see-through, with a white outline. They must be solid.
2. **Saw**: the same 4 reds, a dark hole in the middle with a light ring, and TEETH. Today it is a smooth dark dome. The teeth stay INSIDE the radius of today: the collider does not change and the picture never lies about where it kills. It must be seen turning.
3. **The other hazards** (jets, lasers, stomp blocks, icicles, beams): list how each one reads on the dark background, with a picture. Change only those that are hard to see.
4. **Ball**: solid. Black-violet inside, bright violet ring 2 pixels thick, a few lit dots that roll with it, one white pixel highlight. The black hole and the background never show through it. It is the brightest violet thing of the screen: the eye finds it at once. Only in secret levels: no change for the tutorial, which uses the same material.
5. **Diamond**: blue as in the reference (`19b7ff`, `a8f4ff`, `0b6fc0`), not white. Its glow smaller.
6. **Crumbling block**: must be told from a solid block before you step on it. [DEFAULT] the same bricks, cracked through, with gaps in its top edge, and its edges in the red family.
7. **Dash wall**: [DEFAULT] the same bricks with a bright orange dashed edge all around and diagonal marks.
8. Hazards, diamonds and special blocks do not depend on the light of the ball.

How: new materials and, if needed, ONE small shader `SecretObject.shader` in `Assets/ART/Shaders/Secret/`. No prefab is edited. The material is put on in the scenes, through `SecretTemplateBuilder`, and its names are written in the report: the Level Sketcher will use them.
[DEFAULT] names: `M_Secret_Hazard` (spikes, saws), `M_Secret_Crumble`, `M_Secret_DashWall`, `M_Secret_Ball`.

Done when: the 3 `next_to_reference` pictures again, one picture with every object side by side, one with the ball in front of the hole, the fairness pictures again. Normal levels and the tutorial unchanged. 0 garbage, Console clean.

---------------------------------------------------------------------------------------------------
# STEP L2: the dive

Look at `Descend_Storyboard.png`. It replaces the `DECOMPILING...` second of `HubSecretCard`.

## Decided
- [USER] One single move from the hub to the level, about 2.2 s. ALWAYS the full length.
- [USER] The same move in reverse after the third level.

## 1. DESCEND, in the hub
The card closes at once. Controls and menus off. Times are fields, in unscaled seconds.
1. 0.00 to 0.35, the hub goes dark (the light mask `HubSecretCard.DimHub` uses today). The camera leans in, the picture bends toward the hole.
2. 0.35 to 0.75, the ball is lifted off the floor. A stream of ITS OWN color (the equipped skin) leaves it toward the hole.
3. 0.75 to 1.35, it goes around the hole 1.5 turns, faster and faster, smaller. Its color becomes a flat disc of light around the hole, seen from the side: it passes behind the hole and in front of it. What is left is the dark purple ball.
4. 1.35 to 1.65, it is stretched into a thread and crosses the edge. The ring goes white. The sound stops.
5. 1.65 to 2.20, the hole grows over the camera until the screen is black.
- The bending: one full-screen pass around the hole, only while the dive plays, added like `AetherRewindView` does.
- The ball is moved by the script and never fights the controller: read `HubRace.BeginSuck` / `TickSuck` / `TakeCamera` and do the same. It starts from wherever the ball stands when the card closes, from both sides of the portal.

## 2. The loading
- Start `LoadSceneAsync` with `allowSceneActivation = false` at the press. Activate only on the black screen. Not ready yet: stay black, the ring breathes faintly. Never a frozen picture with something moving in it.
- The music: read `ElementoMusicEngine.LoadSceneWithFade` first. Same fade, same time scale and same world sounds as today. If that file must change, stop and ask.
- The scene is not in the build: `DATA UNREADABLE`, as today, and no dive.

## 3. The arrival, in the level (about 1 s)
- The picture starts black, then giant pixels (about 20 rows) that shrink to the normal size in 0.5 s. What they show first is the black hole of the start, filling the screen, which goes back to its size.
- The hole spits the purple ball out to the spawn point. It replaces the arrival of `SecretView`. The player has the controls when it lands. The clock still waits for the first input.
- [DEFAULT] Levels 2 and 3: the same arrival, shorter (0.6 s), because the ball goes straight from one to the next.
- Never after a death or a restart.

## 4. The way back
- After the third level, NEXT on the end card: giant pixels, the hole opens on the finish portal and takes the ball and the camera. Black.
- Hub: the camera comes out of the secret portal, the disc turns the other way, the ball is thrown out about 3 u in front of it, on solid floor, and its color floods back from the disc. Then the controls.
- The hub must put the ball beside THE SECRET PORTAL it comes from. `HubArrival.Returns` is also the list of the worlds of the level list: do NOT add secret worlds to it. Use a separate list. No level list opens. It must work together with the light reveal of an arrival (`HubLightDirector.RevealShort`).
- [DEFAULT] Leaving from the pause menu or with LEAVE: the ball is simply placed beside the portal, no animation.

## 5. Careful
- `GameSettings.Flashes` off: no white ring flash, no fast pixel change, soft fades.
- Any interruption (scene change, Stop Play, focus lost): time, controls, camera, menus, light and ball skin are given back.
- The 3 lives, FILE DELETED, the tombstones and the atom are NOT part of this task.
- New sounds at the END of `SfxType`, existing race sounds as stand-ins.

## Files
New: `HubSecretDive.cs`, `SecretDive.shader`, its material, a small disc mesh made in code.
Edit: `HubSecretCard.cs`, `SecretView.cs`, `HubArrival.cs`, `SecretPortal.prefab`, `HUB.unity` (the secret portal and the arrival only), the sound list, the 3 test levels.

## Done when
1. 6 pictures next to the storyboard, and 4 of the way back.
2. DESCEND 10 times: from the front and the back, rolling fast, with 3 different skins (one that cannot dissolve), with Jump and Dash mashed.
3. The 3 levels in a row, then back: the ball stands beside the portal, its skin is right, the card does not open by itself, the camera works.
4. Stop Play and focus lost in the middle of each part: nothing stuck.
5. Flashes off.
6. GPU time of the worst frame of the dive, `Web` quality level, next to the same view without it. Goal: +3 ms at most. Longest frame during the loading. Give the numbers.
7. World portals, race, rings: as before. Console: 0 new errors or warnings.

---------------------------------------------------------------------------------------------------
## Report (each step)
AGENTS.md format. For each "Done when" point: tested in Play mode, only read, or not tested. What the user should try with his own hands.