# CURRENT_TASK: ISO.EXE showroom, ISOTOPES page, TRIALS (Claude Code)

Mode: claude-code-build
Branch: `ball-shop`. Four phases, ONE PER SESSION. The user confirms the phase in the chat. Do only that phase, report, stop.
Written on Dec 27 2026, updated Dec 28 against `bd44dd3`. It replaces phases 2 and 3 of the old shop task. If the project disagrees with this file, trust the project and say so.

**State (Dec 28):** phases 1, 2, 2B and 3 (showroom, missing pieces, REBUILD, ISOTOPES page) are DONE. **Next = phase 4, TRIALS, the last one.**
The user may have tuned `ShopStage`, `ShopSynthesis`, `ShopCamera`, `IsotopesStage` and `IsotopesPanel`: no builder may put their default values back. Do not touch what the shop and the ISOTOPES page look like or do.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`.
Pictures to match, in `AI_CONTEXT/hub_refs/` (`iso_*.jpg`, 16:9). `iso_6` and `iso_7` win over `iso_1`, `iso_2` and `iso_3`. They are approved by the user. The numbers in them (money, 5 / 16, progress) are examples.

## The idea
- **The shop = ISO.EXE**, a showroom at the real CPU socket: list on the left, a very big ball on the right.
- **The periodic table moves to the player menu**: page ISOTOPES, where the player looks at his skins and changes them, also during a level.
- **TRIALS** = the achievements, another page of the player menu.

## Words (exact)
| Where | Text |
|---|---|
| Shop: title of the list, 3D sign on the building | `ISO.EXE` |
| Shop: the two groups of the list | `UNSTABLE SAMPLES` (not bought), `STABLE SAMPLES` (owned) |
| Menu: title / top right corner | `ISOTOPES // YOUR SPECIMENS` / `C:\ISO.EXE` |
| Menu: counter | `STABLE SAMPLES 5 / 16` |
| State of a skin | `ACTIVE` (worn), `SYNTHESIZED` (owned), `UNSTABLE` (for sale, not bought, grey), `UNDISCOVERED` (not found) |
| Buttons | `SYNTHESIZE` (buy), then `CONFIRM`; `TRANSMUTE` (wear); in the menu, on a skin not bought: `SYNTHESIZE IT IN ISO.EXE`, grey, does nothing |
| While buying | `STABILIZING...`, then the stamp `STABLE`, `SAMPLE 6 / 16 SECURED` |
`SKINS.EXE` must not remain anywhere. Every text is an Inspector field. Button names follow the pad in use, like today.

## Limits, for every phase
1. You may change: everything in `Assets/Scripts/Shop/`, `SkinShop.prefab`, `SkinCatalog.asset` (never an `Id` or a price), `Materials/Hub/Shop`, `Materials/Ball/Elements`, `Ball_Element.shader`, `ShopBeam.shader`,
   `Lobby/SkinShop` in `HUB.unity`, plus the files named in the phase. New files are welcome. Anything else: ask first.
2. `ShopSave.cs`, `SaveFile.cs`, prices and currency do not change. All saving goes through `SaveFile` (never `PlayerPrefs`), so everything belongs to one save file.
3. `Lobby/Shop_Path`, the hub diamonds (`Diamond.cs`, their ids and places), `HUB_LAYOUT`, `HUB_BG_PROPS`, the other hub scenes, `Player.prefab`: do not touch.
4. A value to tune = Inspector. A shape owned by a builder = change the builder. Builder menus open dialogs that block the CLI: ask the user to click, and wait.
   A new builder says what it creates and asks first. Everything is made in Unity: no imported picture, sound or model.
5. Menus and shop run with `Time.timeScale = 0`: use unscaled time everywhere, also for the camera.
6. 0 garbage per frame while a page is open and nothing changes. No camera renders when its page is closed. The target is a Web build.
7. Before any Play test: copy the `Saves_Editor` folder outside the project, put it back at the end, prove it is identical. Never erase a real save.
8. Never run the GPU profiler, never draw the play camera into a render texture, never leave Play mode on. Every test loop has a time limit.
9. No Git writes, no packages, no Project / Quality / Build Settings, no build.
10. At the start of each phase: `git status` must be clean, except the files of `AI_CONTEXT`. Show a short plan (files, objects, risks) and wait for the user's yes before changing anything.

---

## Phase 1: the showroom, DONE (`iso_1_shop.jpg`, `iso_2_shop_owned.jpg`)
**Camera.** When the shop opens, the view flies to the socket in about 0.6 s and back when it closes. Look at how the unlock shots of the hub move the camera (`HubUnlockShots`) and use the same way.
Closing or changing scene in the middle of the flight must never leave the camera or the controls stuck.

**The ball.** Use the shop's own display ball, not a render texture. It grows to about 45 % of the screen height while the shop is open, and stands on the podium, in the beam, at about 70 % of the screen width.
Whatever hides it (front pylons, side screens, sign) is switched off while the shop is open.
Add a gold rail on each side of the podium, with sleepers and feet, going out of the picture left and right. It stays there when the shop is closed: it must not block the way to the shop, nor catch the ball of the player.

**The roll.** Going DOWN the list: the ball rolls out to the left and the next one rolls in from the right. Going UP: the opposite. 0.9 s, slow start and slow end, both at the same speed, never touching each other.
It really rolls: the turn matches the distance. When the player holds the button or presses fast, do not queue: jump to the last choice. The list itself always answers at once.
The right stick or Q / E still spins the ball by hand.

**Orbits.** CHANGED by phase 2B: no orbit at all around the big ball.

**The list.** A slate in the style of the power cards, on the left 40 % of the screen. Two groups: the skins for sale by price, then the owned ones, base skin first.
Row = symbol, name, price with the diamond (always a losange) or the state. Selected row = purple fill, pink border, `>`. Worn = pink text. Note of the skin at the bottom.
Skins from secret levels and the ultimate skin never appear here. The list must still work with 40 skins (it scrolls).
**The plate** under the ball: name, number (or `Molecule`), price, state, button.

**Clean up.** The table, the element card and the 36 small balls leave the shop. Keep that code: phase 3 needs it. The `Testing` context menus stay.
The outside of the shop keeps its tile, its bank screen and its display ball.

Done when: 1) same picture as the references, side by side, at 16:9, 16:10 and 1280 x 720, no text cut. 2) Keyboard, gamepad and mouse all work. 3) Buy, refuse, equip, leave, come back: right each time, and the ball outside wears the right skin.
4) Open and close 20 times, also during the flight: nothing stuck. 5) The shop also looks right when no world is opened (dark hub).

## Phase 2: the buying animation, DONE (`iso_3_buying_1..4.jpg`)
It must make the player happy. 3.9 s in total. The money and the skin are saved at the START: leaving in the middle loses nothing.
| Time | What happens |
|---|---|
| 0.0 | 12 diamonds fly one after the other from the bank into the ball, the bank goes down, the room goes dark (about 60 %). A gold bar starts to fill under the plate. The button hides. |
| 0.6 | UNSTABLE: the ball loses its colour, shakes more and more, with pink and cyan glitch copies cut in slices. 3 gold orbits spin fast and out of place. Text `STABILIZING...` |
| 1.9 | It shrinks to 70 % for an instant, dark. |
| 2.0 | SNAP: it comes back 15 % too big, in full colour. Soft flash, one ring, about 28 sparks. The light comes back. The orbits lock in their place. |
| 2.1 | Stamp `STABLE` + `SAMPLE 6 / 16 SECURED` on a dark band with gold lines, above the ball. |
| 2.6 | The ball jumps once with a full turn and lands. It is worn (`ACTIVE`). The list moves it to STABLE SAMPLES. |
| 3.9 | The stamp is gone, the player has control again. |
- A press on A after 0.5 s jumps to the snap at 2.0. A press after that ends it.
- `GameSettings` flashes off: no flash and no glitch flicker, only the shake, the colours and the orbits.
- TRANSMUTE (wearing a skin already owned) = a short version: one jump, one ring, 0.6 s.
- Start from what phase 1 built: `ShopStage` (balls, orbits, beam, podium), `ShopCamera`, `ShopTerminal`. Nothing of phase 1 may look or feel different when no animation plays.
- Closing the shop, leaving the scene or losing the focus of the window in the middle must give everything back, like `GiveBack()` does today. The menu must not open under the animation.
- Sounds: only existing `SfxType` ones, chosen so that they climb during the shake and land on the snap (for example `CeremonyCharge`, `CeremonyClimax`, `ShopPurchase`: check how they sound and how long they last). Give the list. If a new sound would be much better, say which one: do not make it.
- Glitch and loss of colour must work for every skin shader without editing all of them. Propose how in the plan (for example an extra shell or copies of the ball with one small shader).

- If you need the builder menu: first prove that a redraw keeps the look of today, screenshots before and after.

Done when: the 4 moments match the pictures, for the 15 skins on sale, Glass (a Shader Graph) included. No garbage after the first purchase. Skipping at any moment always ends in the right state.

## Phase 2B: missing pieces, and the REBUILD animation, DONE (`iso_6_rebuild.jpg`, `iso_7_unstable.jpg`)
Both pictures come from animated mockups approved by the user (Dec 28). This phase wins over phases 1 and 2 where they disagree.
The user's reasons: the gold orbits hide the skin he just bought, the grey ones look like scratches on the screen, and the purchase should feel more cinematic, without weight.

**A. The big ball in the shop**
- No orbit around it any more, gold or grey, owned or not. Delete what nothing uses after that (grey orbits, `ShopOrbit.shader` and its materials if they are free).
- Owned = whole, still, clean, nothing around it.
- Not bought = MISSING PIECES: the ball is cut in square cells, 6 faces x 8 x 8, like `BallDissolve.hlsl`. About 20 % of the cells are holes: dark inside, with a very faint cyan line around.
  Around 5 % blink slowly. A few squares have come loose and float just above their place, 5 or 6 float a bit further. They keep the look of the skin. The skin must stay easy to judge: it is for sale.
- A very short glitch, about once per second (0.1 s): the pieces jump, or the holes change place, and the ball shivers. Discreet. Its rhythm and strength are fields. With the option Flashes off: no glitch, no blinking, only the slow floating.
- The holes belong to the ball: they turn with it when it rolls or spins. Always the same holes for the same skin.

Suggestion, cheap and without a new shader (find better if you can):
- holes = one dark mesh made by code, only the missing cells, a hair above the ball, child of the ball. Two or three versions of it are enough for the blinking and the glitch.
- loose squares = one mesh with only those cells, drawn with the skin's own material, a little bigger than the ball (the skins are computed in object space, so the pattern stays right). Check every skin, Glass and the globes too.
- so no extra camera at rest. The photo camera of `ShopSynthesis` stays for the purchase only.

**B. The ball outside the shop, in the hub:** it KEEPS its 3 gold orbits and electrons, the user likes them as atoms. Make them shine a bit more (HDR colour, a value on the material). They fold away when the shop opens.

**C. The purchase: REBUILD, 5.0 s**
| Time | What happens |
|---|---|
| 0.0 | Saved first, like today. The room goes dark (about 70 %). The camera starts a slow push towards the ball: about 40 % closer and 2 degrees of roll at 2.9 s. 12 diamonds fly from the bank and form a spiral around the ball. |
| 0.45 | The ball loses its colour and shakes. |
| 0.95 | The diamonds dive into the centre: warm light inside. The ball BREAKS into its cells. They fly out to about twice its size and swirl slowly around the light, front and back. |
| 1.5 | The pieces come back one by one, from the top to the bottom (`TopFirst` on, like the approved mockup), in full colour. Each one lights up for an instant when it lands. |
| 1.95 | The missing pieces arrive too, as gold squares: the player's diamonds repair the ball. The last one lands at 2.75. |
| 2.82 | Everything stops, no sound: only the thin gold lines between the pieces glow. |
| 3.0 | SNAP: the lines vanish, a band of light goes up the ball, soft flash, one big flat ring on the floor, about 40 square sparks. The camera jumps back to its place in 0.35 s with a tiny shake. The room is lit again. |
| 3.12 | Stamp `STABLE`, `SAMPLE 6 / 16 SECURED`, like today. |
| 3.55 | The jump with a full turn. `ACTIVE`. The list moves the skin. |
| 5.0 | Stamp gone, control back. |
- Keep everything phase 2 decided about safety: A after 0.5 s = the snap, after the snap = the end; B leaves at once; one single exit gives everything back, the camera too; the clock waits for a rolling ball; TRANSMUTE short version; focus loss.
- Flashes off: no flash, no light on landing, no camera shake. The rest stays.
- Pieces: one mesh made once, moved by its shader from the clock, pictured with the photo of the ball that phase 2 already takes. No GameObject per piece, no particle system, 0 garbage per frame.
- Extend `ShopGlitch` or `ShopBurst` rather than adding files. At most ONE new shader, and the number of shaders of the shop must not be higher than today.
- What the old show used and this one does not (slices, shrink, orbit boost): remove the fields and the code.
- Sounds: same rules. One small sound per group of landing pieces, its pitch climbs. Silence from 2.82 to 3.0. `Riser`, when filled, now ends at 2.82.
- The builder menu asks "Default values" or "Keep my values". Old values are wrong for this version: tell the user which button to click, and why.

**Done when:** 1) Unstable and clean look right for the 15 skins, still, rolling and spun by hand, side by side with `iso_7`. 2) The 6 moments match `iso_6` for 4 different skins, Glass included; the 11 others checked at 1.3 and 2.2 s.
3) Skips at 7 moments, leaving, focus loss, scene change: everything given back, camera at its exact place. 4) Flashes off. 5) Frame time of the shop, unstable ball shown, before and after. Number of shaders before and after.
6) The ball outside: screenshot before and after.

## Phase 3: the ISOTOPES page, DONE (`iso_4_menu.jpg`)
Files: `CabinetMenu.cs`, `ElementoMenu.prefab` (one new page, one new button), a new `IsotopesPanel.cs` and its builder (same way as `PowersPanel` and `ElementoPowersPanelBuilder`).
- New button `ISOTOPES` in the main list. The button column is almost full (570 high): find a clean place for 2 more buttons (`TRIALS` comes in phase 4), in the hub AND in a level.
- The page reuses the periodic table made for the shop: same places, same movement between the squares, element card on the left, note, molecules, `?` under francium.
- **Squares:** owned = a little bigger than the others, clean white border, bright blue fill, ball in full colour. Worn = the same, with a purple border and glow, NO gold.
  For sale = small grey dim ball with the SAME missing pieces as in the shop (still picture, no glitch, no floating squares), thin dashed border; its card shows the REAL look, whole and in colour. If the holes tire the eye at this size, show both versions to the user.
- **Same holes as the shop:** made with `ShopCells`. The hole patterns chosen by hand are on `ShopStage > HolePatterns`, which only exists in the hub, and this page also opens in the levels: move them to `SkinCatalog` (one optional number per skin, the 3 globes keep theirs) and let the shop read them there. Same look in the shop before and after. Everything else = dark, symbol only. The cursor = 4 white corners around the square, so it is never confused with the worn one.
- The card and button say the state and the action (see Words). Only TRANSMUTE does something here. Nothing can be bought in this page.
- Opaque skins (tree, snowman) needed a runtime copy of their material in the shop, because the beam washed out their colours. Check that they show right in the table and on the card.
- The shop and the page always agree: a skin bought or worn in one is right in the other, without leaving the scene. The file screen of the title too (`FileBalls`).
- The small balls and the big one must show the same look as the shop. In the frozen menu they use `_ExtraTime`, like the shop (Glass stays still, that is accepted).
- Do not touch the phase 1 and 2 behaviour of the shop.
- **During a level:** the ball changes at once (`BallVisuals.RefreshSkin`), with its glow, particles and glide sail. If the ball wears a power skin at that moment, the new skin appears when the power skin ends.
- The small balls are photographed once when the page opens. Only the big one is drawn while the page is open. Look at `FileBalls` (one camera, far below, one ball per frame). In a level, the photo place must be far from the level and invisible to it.

Done when: right in the hub and in 2 levels, with 1, 5 and 16 owned skins. All squares can be reached. Back returns to the main page on the same button. The other pages of the menu work as before. Frame time of the open page given for a level.

## Phase 4: TRIALS (`iso_5_trials.jpg`)
Files: `CabinetMenu.cs`, `ElementoMenu.prefab`, `RespawnManager.cs` and `LevelManager.cs` (small hooks only: an event for a real death, one for a restart, one for a finish), new files in `Assets/Scripts/Progress/` and `Assets/Data/TrialCatalog.asset`.

**What phase 3 left ready:** the lines of the main menu are 48 high, and 11 of them fit in a level: `TRIALS` goes under `SECTORS`, in the hub and in a level. Follow the way of `IsotopesPanel` and its builder (page, slots, back on the same button).
`ElementoMenuUpgradeBuilder` still has the old line height (56): put 48 there, only this number, so nobody brings the tall lines back.
The commit of phase 3 is your base: read its real code before planning.

**The list is data.** `TrialCatalog` (ScriptableObject): Id, Name, Text, Kind, Target, and a world / level / race when the kind needs it. About 100 will come later: adding one of an existing kind must need no code. The Ids are saved: never rename one. Never reorder the kinds.
| Id | Name | Text | Rule |
|---|---|---|---|
| first_spark | FIRST SPARK | Finish the tutorial | the tutorial is finished in this save file |
| firewall_down | FIREWALL DOWN | Beat the Fire boss | Fire power owned forever |
| overclocked | OVERCLOCKED | Collect 24 chips | total chips |
| full_speed | FULL SPEED | Get all 48 chips of World 1 | all the chips of `World_Fire`; the number in the text comes from the data |
| crystallized | CRYSTALLIZED | Find 24 diamonds | diamonds found, hub included (`LevelProgress.GameTotals`), not the ones left to spend |
| pure_sample | PURE SAMPLE | 3 chips, all diamonds and the atom in one level | any level that has an atom (today: 4 and 7). All-time, not in one run |
| exhausted | EXHAUSTED | Win the atom of the Fire race | the Fire race's own atom, read from its data. Do not write a note number in the code: it changed from 11 to 12 |
| collector | COLLECTOR | Own 5 isotopes | base skin included |
| stable | STABLE | Finish 10 different levels without dying | see below |
| chain_reaction | CHAIN REACTION | Finish 3 levels in a row without dying | see below: chained with NEXT LEVEL |
| cold_blooded | COLD BLOODED | Beat the Fire boss without dying | see below, level 16 |
| half_life | HALF-LIFE | Die 100 times | real deaths in levels |

**Without dying:**
- A try starts when the player enters the level: from the hub, the level list, NEXT LEVEL, or RESTART on the end card after a finish.
- It is spoiled by a real death (`KillPlayer`), by the restart button, and by RESTART in the pause menu, which loads the scene again: the new scene must still know it is spoiled.
- Only in ranked levels (a `LevelManager`, not Free mode, not the tutorial, not the hub, not a hub race).
- STABLE counts different levels. CHAIN REACTION = 3 levels that follow each other (for example 5, 6, 7), going from one to the next with NEXT LEVEL on the end card.
  It goes back to 0 at the first spoiled try, even when the level is not finished, and when the player leaves to the hub, the title or another level (before or after the finish). A clean finish after that counts as 1 again. A replay with RESTART on the end card does not add to the chain.
- HALF-LIFE counts real deaths only, in levels only. A restart while alive does not count. Write the save at most once per death (`SaveFile.Save()` already groups the writes).

**When a trial is won:** saved forever in the save file. A small gold card, bottom right: `TRIAL COMPLETE` + the name, 2.5 s, one after the other. Never over the celebration slate, a cinematic, a power card, the end card's stamps or the buying animation: it waits. If the scene changes before it was shown, it shows in the next scene. It must never cover the HUD timer or a button.
No skin and no money are given for now.
**Old saves:** the first time, everything already earned is given at once with ONE card (`4 TRIALS COMPLETE`), not one card each.
**The page:** button `TRIALS`. Cards in 2 columns, hexagon badge, name, text, progress bar and `17 / 24`, or gold with a tick and `COMPLETE`. Title `TRIALS // 5 OF 12 COMPLETE`. It scrolls (100 later), with keyboard, gamepad and mouse.
Progress is computed when the page opens and at a few moments (level finished, skin bought, race won, power won, death), never every frame.
Testing context menus, Editor only: win the selected trial, forget all the trials of this file.

Done when: each of the 12 rules is tested in Play mode, with a yes case and a no case for the 4 "without dying / die" ones. Another save file has its own trials. Erasing a file erases them. Speed of a death and of a finish: unchanged.

---

## Report (each phase)
AGENTS.md format. For each "Done when" point: tested in Play mode, only read, or not tested. Screenshots next to the reference pictures. What the user should try with his own hands.