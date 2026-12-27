# CURRENT_TASK: New skin shop in the hub (Claude Code)

Mode: claude-code-build
Branch: `HUB-SHOP-REDESIGN`. Three phases, ONE PER SESSION. The user confirms the phase in the chat. Do only that phase, report, stop.
Written on Dec 27 2026 against `cec4dce`. The shop code was written in chat and compiled against stand-ins: it has NEVER run in Unity. If the project disagrees with this file, trust the project and say so.

Docs to read: this file, `AI_CONTEXT/CODING_RULES.md`, section "Hub exceptions" of `AI_CONTEXT/ARCHITECTURE.md`.
Pictures (the look to match): `AI_CONTEXT/hub_refs/shop_ref.jpg` (the shop), `AI_CONTEXT/hub_refs/shop_menu_ref.png` (the menu). The numbers in them (money, prices, 5 / 16) are examples.

## The idea
- The shop is a CPU socket. A big ball wearing the chosen skin floats in a light beam, with 3 orbits, an element tile on the left and a bank screen on the right.
- The menu is a slate like the power cards: a periodic table WITHOUT the two extra bottom rows, a card for the selected skin, a "?" square under francium, and a row of 4 molecules.
- Every skin is an element. Skins that fit no element are molecules. Base skin = XENON 54 (id stays `stock`).

## Files you may touch
Code:
- `Assets/Scripts/Shop/`: `ShopTerminal.cs`, `ShopPortal.cs`, `SkinCatalog.cs`, `PeriodicTable.cs`, `ShopRing.cs`, `ShopTableGrid.cs`, `Editor/SkinShopBuilder.cs`
- `Assets/ART/Shaders/Ball/Ball_Element.shader`, `Assets/ART/Shaders/Hub/ShopBeam.shader`

Assets, through the Unity Editor (`unity-pipeline`, `eval` allowed), never as text:
- `Assets/Prefabs/Hub/Places/SkinShop.prefab`, and `SkinShop_Before.prefab` (the builder makes it once)
- `Assets/Data/SkinCatalog.asset`
- The new materials in `Assets/ART/Materials/Hub/Shop/` and `Assets/ART/Materials/Ball/Elements/`
- `Assets/Scenes/Hub/HUB.unity`: only `Lobby/SkinShop`, the new `Lobby/Shop_Path` (see "The way to the shop"), switching off the 6 old blocks listed there,
  and `Vfx > Custom Skin Colors` in phase 3

Everything else is off limits. In particular:
- `ShopSave.cs`: the save files task owns it. If it must change, stop and report.
- Prices and currency: the user sets them later. Do not balance them.
- Existing shaders and shared materials (power cards, `M_Hub_Core`...), `Player.prefab`, `Vfx.cs`, `BallGlow.cs`.
- `HUB_LAYOUT` (except switching off the 6 old blocks), `HubLayout.asset`, `HUB_BG_PROPS`, `HUB_RACES`, and the scenes `HUB 1`, `HUB_XX`, `OLD_HUB`.
- No Git writes, no packages, no Project / Quality / Build Settings.
`HUB 1.unity` uses the same shop prefab, so its shop changes too. This is expected.

## The way to the shop (user, 2026-12-27)
Players without any power fall a lot on the way to the shop. Why: the old blocks are only 3 deep with 2.5 gaps, so a held jump taken at the edge flies over the next block: just past it when walking (6.1), far past it when running (8.9).
Wanted: easy to reach from the very start of the game, but still a SMALL parkour challenge. No power needed, no moving part, no hazard.

Put this in a new empty object `Lobby/Shop_Path` (position 0, scale 1), NOT inside `HUB_LAYOUT`: the layout builder deletes there what is not in its asset.
Blocks = copies of `HUB_LAYOUT/Shop/Step_Shop_1` (NeonBlock, same material), resized with `NeonBlock > Size`, never with the Transform scale.

| Object | Position (centre) | Size | Top | Z from..to | Gap before it |
|---|---|---|---|---|---|
| (lobby edge) | | | 0 | ..-30 | |
| `Shop_Step_1` | -2, -0.5, -35.5 | 6, 3, 5 | +1 | -33..-38 | 3 |
| `Shop_Step_2` | 2, 0.5, -43.5 | 6, 3, 5 | +2 | -41..-46 | 3 |
| (old island, stays as it is, now a resting place) | 0, -0.5, -57 | 16, 1, 16 | 0 | -49..-65 | 3 |
| `Shop_Step_3` | 0, -0.5, -70.5 | 6, 3, 5 | +1 | -68..-73 | 3 |
| (the new shop, its front edge) | 0, -0.7, -84 | | 0 | -77.5.. | 4.5: the one real jump |

The first two blocks climb on purpose: a higher landing shortens the jump, so a running player lands on the block and not past it. Calculated on the way there: every jump uses at most
69 % of a walking jump, and a running jump held to the end lands 5.1 to 5.2 deep on a block 5 deep, on its last edge. On the way back, running from `Shop_Step_2` down to `Shop_Step_1` still flies over it: accepted.

- `CP_Shop`: a copy of `HUB_LAYOUT/Air/CP_Bridge_Air`, on the old island at (0, 2, -51.5), in front of the shaft. A fall on the last part starts again from there.
- `CP_Shop_Lobby`: a second copy at (0, 2, -27.5), at the lobby end. Without it, a player who comes back and falls near the lobby is sent to the island.
  Check their `RespawnPoint` (y 0.1, on the ground, facing the shop) and that they light up like the other hub checkpoints. If one sits on top of `HubSpawn` or gets in the way of the arrival, move it and say so.
- Switch OFF (never delete) the old blocks replaced by this path: `Step_Shop_1`, `Step_Shop_2`, `Step_Shop_2 (1)`, `Step_Shop_3`, `Step_Shop_3 (1)`, `Step_Shop_3 (12)`.
  The other old blocks, on the sides of the island, stay.
- Known limit, put it in your report: if `Build Layout` runs again, it can bring the old blocks back.

## Rules
1. If a value can be tuned in the Inspector, tune it there, not in code. BUT the builder owns `ShopKiosk/Look`, `ShopCanvas/Panel` and `ShopPreview/Thumbs`:
   running it again rebuilds them. So a change to a shape, a size or a position inside them goes in `SkinShopBuilder.cs`. Materials are made only if missing: tune those on the asset.
2. The builder menu `GameObject > Elemento > Hub > Skin Shop` opens 2 dialogs, which block the CLI. NEVER call it yourself: ask the user to click it, and wait.
3. Protect the save. Before any Play test, copy all `Shop_*` keys (owned and spent keys are built in `ShopSave.cs`). Put them back at the end and show the comparison.
   Test money and reset: right-click on ShopTerminal > `Testing`. Never erase any other save key.
4. Never run the GPU profiler. Never draw the play camera into a render texture. Every test loop waits a frame and stops after 90 s. Never leave Play mode on.
5. Save only the assets you changed.

## Phase 1: install and make it work
1. `git status` first. Only the shop scripts, the 2 shaders and `AI_CONTEXT` files may be changed or new. Anything else: stop and ask.
2. Compile. Fix errors in the allowed files only. 0 errors, 0 new warnings, both shaders compile without error.
3. Check that the space for the shop is empty: a box 18 x 20 x 18 around (0, 5, -84). By reading the scene file nothing is there. If something is, report it before going on.
4. STOP: ask the user to run the builder: `Redraw`, then `NEW SPOT`. Expected place: (0, -0.7, -84), turned 180 degrees, full size, still inside `Lobby`.
   (The old island also holds the gravity shaft of secret door E, so there is no room for a full-size shop there.)
5. Build `Lobby/Shop_Path` and switch off the 6 old blocks, as in "The way to the shop". Read the real edges in the scene and correct the gaps if they differ from the table by more than 0.1.
6. Check the result:
   - No missing script, no pink material, no empty slot on `ShopTerminal` and `ShopPortal`.
   - `SkinCatalog`: 17 skins. The old skins kept their Id, material and price. `stock` = XENON, 54, Xe. `EKA-87` (119) has no material: normal, it shows as "?".
   - Run the check a second time after the user runs the builder again with `DON'T MOVE IT`: nothing doubled, no value of the catalog lost.
7. Play test, keyboard then gamepad if one is plugged in:
   - The path with only jump and wall jump: 5 times there and back walking, 5 times running, full jumps held. Give the number of falls and where. On the way there, a normal jump must never fail, walking or running.
     If the last jump feels unfair, move `Shop_Step_3` 0.5 closer to the shop first, before any other change.
   - From the lobby, without touching the camera, the player sees the first blocks and the shop's lit sign behind the island. If the sign is hidden, say so, do not add lights.
   - The ball rolls onto the socket without getting stuck, and cannot fall inside it.
   - Fall once in each gap: the ball comes back at the last checkpoint, both ways. The shaft of secret door E still works.
   - Open, move to every square that can be selected, buy with test money, refuse a purchase without enough money, equip, close. The ball in the hub wears the skin.
   - Mouse works too. The game is frozen while the menu is open and starts again after. Esc / B closes the shop only, not the pause menu.
   - Leave the hub and come back: the skin is still equipped.
8. Save the prefab, the catalog and the scene. Screenshots: the shop from the front, the menu, the whole path seen from the lobby.

## Phase 2: the look (the user judges)
1. Same angle as the pictures. Make a list of the differences, the biggest first, and show it with your screenshots BEFORE changing anything. Wait for the user's choice.
2. Look at these first:
   - Thin sharp neon edges on nearly black faces, in line with the rest of the hub. Glow never washes out the shape.
   - The beam is soft and does not hide the ball. The text of both screens reads well from where the ball stands. Signs are not mirrored.
   - Menu: the font, frame, title and lines match the power cards. The table is aligned. No text cut or overlapping, also at 1280 x 720 and 16:10.
   - The 16 small balls show their real skin and are not black, cropped or pink.
   - Carbon, Copper, Gold, Mercury, Bismuth and Uranium each read as their element, as the thumbnail, the big ball and the player's ball. Uranium stays acid yellow (green is the Earth power).
   - The shop is also right when the hub is still dark (no world opened).
3. After each round: screenshots, then wait. At most 3 rounds per session.
4. If the builder changed: ask the user to run it again (`DON'T MOVE IT`).

## Phase 3: colours, cost and last checks
1. Wear each of the 6 new skins: `BallGlow` and the particles (trail, sparks, wall slide) must match it. The new shader is made so that `Vfx.ReadSkinColors` uses `_RimColor`.
   If one still looks wrong, first change `Rim Color` on its material, then use `Vfx > Custom Skin Colors` in the hub. If that would be needed in every level scene, stop and report.
2. Wear each new skin in one level: the death effect, the respawn, a dash (the skin changes to Fire and comes back).
3. Cost, same view of the shop, before and after (`SkinShop_Before.prefab` = before): frame time, batches, garbage per frame. The target is a Web build. Goal: at most +0.5 ms, 0 garbage per frame with the menu shut.
   The small balls are photographed once, not every frame: check it.
4. Open and close the menu 20 times, then leave the hub: nothing stuck (time scale, controls, cursor, music).
5. Do not make a build.

## Done when
Every point of the phase is checked, the Console shows 0 new errors or warnings, Play mode is off, the save is as before (show the comparison), and `git status` lists only allowed files.

## Report
AGENTS.md format. Say for each point: tested in Play mode, only read, or not tested.
