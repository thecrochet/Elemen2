# CURRENT_TASK: ISO.EXE showroom, ISOTOPES page, TRIALS (Claude Code)

Mode: claude-code-build
Branch: `polish-skins-shop`. Four phases, ONE PER SESSION. The user confirms the phase in the chat. Do only that phase, report, stop.
Written on Dec 27 2026, updated Dec 28 against `bd44dd3`. It replaces phases 2 and 3 of the old shop task. If the project disagrees with this file, trust the project and say so.

**State:** phase 1 (showroom + polish) is DONE and approved. Its commit is `09590db`, named "skin shop phase 2" by mistake: the buying animation does NOT exist yet. Next = phase 2.
The last polish of phase 1 (slate, smoother balls, beam, rail feet) was put in the prefab and in `SkinShopBuilder` separately, and the redraw was never tested.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`.
Pictures to match, in `AI_CONTEXT/hub_refs/` (`iso_*.jpg`, 16:9). They are approved by the user. The numbers in them (money, 5 / 16, progress) are examples.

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

**Orbits.** Owned: 3 clean gold orbits with their electrons. Not bought: thin, broken, grey, flickering.

**The list.** A slate in the style of the power cards, on the left 40 % of the screen. Two groups: the skins for sale by price, then the owned ones, base skin first.
Row = symbol, name, price with the diamond (always a losange) or the state. Selected row = purple fill, pink border, `>`. Worn = pink text. Note of the skin at the bottom.
Skins from secret levels and the ultimate skin never appear here. The list must still work with 40 skins (it scrolls).
**The plate** under the ball: name, number (or `Molecule`), price, state, button.

**Clean up.** The table, the element card and the 36 small balls leave the shop. Keep that code: phase 3 needs it. The `Testing` context menus stay.
The outside of the shop keeps its tile, its bank screen and its display ball.

Done when: 1) same picture as the references, side by side, at 16:9, 16:10 and 1280 x 720, no text cut. 2) Keyboard, gamepad and mouse all work. 3) Buy, refuse, equip, leave, come back: right each time, and the ball outside wears the right skin.
4) Open and close 20 times, also during the flight: nothing stuck. 5) The shop also looks right when no world is opened (dark hub).

## Phase 2: the buying animation (`iso_3_buying_1..4.jpg`)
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

## Phase 3: the ISOTOPES page (`iso_4_menu.jpg`)
Files: `CabinetMenu.cs`, `ElementoMenu.prefab` (one new page, one new button), a new `IsotopesPanel.cs` and its builder (same way as `PowersPanel` and `ElementoPowersPanelBuilder`).
- New button `ISOTOPES` in the main list. The button column is almost full (570 high): find a clean place for 2 more buttons (`TRIALS` comes in phase 4), in the hub AND in a level.
- The page reuses the periodic table made for the shop: same places, same movement between the squares, element card on the left, note, molecules, `?` under francium.
- **Squares:** owned = a little bigger than the others, clean white border, bright blue fill, ball in full colour. Worn = the same, with a purple border and glow, NO gold.
  For sale = small grey dim ball, thin dashed border; its card shows the REAL look. Everything else = dark, symbol only. The cursor = 4 white corners around the square, so it is never confused with the worn one.
- The card and button say the state and the action (see Words). Only TRANSMUTE does something here. Nothing can be bought in this page.
- **During a level:** the ball changes at once (`BallVisuals.RefreshSkin`), with its glow, particles and glide sail. If the ball wears a power skin at that moment, the new skin appears when the power skin ends.
- The small balls are photographed once when the page opens. Only the big one is drawn while the page is open. Look at `FileBalls` (one camera, far below, one ball per frame). In a level, the photo place must be far from the level and invisible to it.

Done when: right in the hub and in 2 levels, with 1, 5 and 16 owned skins. All squares can be reached. Back returns to the main page on the same button. The other pages of the menu work as before. Frame time of the open page given for a level.

## Phase 4: TRIALS (`iso_5_trials.jpg`)
Files: `CabinetMenu.cs`, `ElementoMenu.prefab`, `RespawnManager.cs` and `LevelManager.cs` (small hooks only: an event for a real death, one for a restart, one for a finish), new files in `Assets/Scripts/Progress/` and `Assets/Data/TrialCatalog.asset`.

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
| chain_reaction | CHAIN REACTION | Finish 3 levels in a row without dying | see below |
| cold_blooded | COLD BLOODED | Beat the Fire boss without dying | see below, level 16 |
| half_life | HALF-LIFE | Die 100 times | real deaths in levels |

**Without dying:**
- A try starts when the player enters the level: from the hub, the level list, NEXT LEVEL, or RESTART on the end card after a finish.
- It is spoiled by a real death (`KillPlayer`), by the restart button, and by RESTART in the pause menu, which loads the scene again: the new scene must still know it is spoiled.
- Only in ranked levels (a `LevelManager`, not Free mode, not the tutorial, not the hub, not a hub race).
- STABLE counts different levels. CHAIN REACTION goes back to 0 at the first spoiled try, even when the level is not finished. The same level 3 times in a row does not count: 3 different ones.
- HALF-LIFE counts real deaths only, in levels only. A restart while alive does not count. Write the save at most once per death (`SaveFile.Save()` already groups the writes).

**When a trial is won:** saved forever in the save file. A small gold card, bottom right: `TRIAL COMPLETE` + the name, 2.5 s, one after the other. Never over the celebration slate, a cinematic, a power card or the buying animation: it waits.
No skin and no money are given for now.
**Old saves:** the first time, everything already earned is given at once with ONE card (`4 TRIALS COMPLETE`), not one card each.
**The page:** button `TRIALS`. Cards in 2 columns, hexagon badge, name, text, progress bar and `17 / 24`, or gold with a tick and `COMPLETE`. Title `TRIALS // 5 OF 12 COMPLETE`. It scrolls (100 later), with keyboard, gamepad and mouse.
Progress is computed when the page opens and at a few moments (level finished, skin bought, race won, power won, death), never every frame.
Testing context menus, Editor only: win the selected trial, forget all the trials of this file.

Done when: each of the 12 rules is tested in Play mode, with a yes case and a no case for the 4 "without dying / die" ones. Another save file has its own trials. Erasing a file erases them. Speed of a death and of a finish: unchanged.

---

## Report (each phase)
AGENTS.md format. For each "Done when" point: tested in Play mode, only read, or not tested. Screenshots next to the reference pictures. What the user should try with his own hands.