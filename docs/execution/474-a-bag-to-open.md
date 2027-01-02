# Prompt 474: a bag to open

Runs on the branch of prompt 455, `feat/455-a-tower-without-a-top`, in pull request #1019, before that is merged. The owner looked at #1019 and asked why the reward is not simply one thing in the bag that is opened. Decided by [ADR-230](../adr/ADR-230-a-bag-to-open.md).

## Goal

A fifth floor of the tower pays one bag. The player holds it, clicks, and has what was in it. Everything that #1019 built only to tell of a chest's contents goes.

## Findings

- No item can be opened today. `ConsumableUseService.TryUse` takes the item in the hand and asks, in one order, `ThrownItemUse`, `ScrollMapAndBaitUse` and `ConsumablePurpose.Take`. `ItemUseRules` in the client refuses a use and says why before it sends.
- `RewardDelivery.TryPutAll` and `CanTakeAll` put stacks into the bag or change nothing.
- The draw of a chest is in `engine/Carbon.Economy/Tower/` (`TowerLoot`, `TowerLootEntry`, `TowerReward`, `TowerPay`, `TowerPayRoller`), its tables in `tower.json:heights[].chest`, `picks`, `gemKinds` and `sureGemLevel`.
- The lists on the wire are `TowerHeightWire` and `TowerItemWire`; the client reads them in `TowerChestPage`, `TowerModalWidget` and `TowerFloorBanner`.
- `TowerStore` keeps what waits at the keeper as item ids and counts. A bag is such an item, so the store stays as it is.

## Decisions already made

- Items 640 to 648 are yours: `tower_bag_1` to `tower_bag_6`, one for each height of `tower.json`, and `gem_bag_1` to `gem_bag_3`. Names: "Túi quà tháp I" to "VI" and "Túi ngọc I" to "III"; "Tower bag I" to "VI" and "Gem bag I" to "III".
- The picture is a tied bag, drawn in the hand of the other items, with a colour for each height; a gem bag shows a gem on it.
- Weights, picks, gem kinds and gem levels move to `item_bags.json` unchanged. `tower.json` names the bag and the gem bag of a height.
- The gold of a floor, its chest gold included, is paid at once as now.
- The shop price of a bag is below the mean value of what it holds, so that opening it is never the worse choice.

## Tasks

1. `engine/`: an item says in `items.json` that it is a bag. The loader refuses a bag without an entry in `item_bags.json`, an entry without its item, an unknown item, an empty table and weights that are not positive. One type draws the contents from a table and a random stream.
2. `server/`: using a bag from the hand opens it under the world lock: room for the largest draw first, then the draw from the secret gameplay key, then bag out and contents in, as one change. Merge equal things into stacks. Refused, it costs nothing. Mark the character for the save as other uses do.
3. Tower: a fifth floor pays its bag, a tenth also its gem bag. Delete what then has no user: the draw of the chest in `Carbon.Economy/Tower`, `GameplayDomain.Tower` only if the waves do not use it, the lists in the packets and their tests. Update the golden manifests.
4. Client: a press with the bag in the hand opens it, by the rule the server uses, with words when there is no room. What was gained is shown by the means that exist for gained items; build no window. A sound that exists is enough.
5. Tower window: the chosen floor shows its gold and the bag's picture with the item card that every item has. The floor-passed banner shows the gold and the bag. Delete the cells of possible contents and the code behind them.
6. Balance: the simulation values a bag at the mean of its contents. The report says "no violation" without a threshold moved.
7. Documents: `challenge-tower.md`, `economy.md`, and the pictures of 455 that changed, taken again in both languages.

## Tests

- A bag opens once: two presses in one tick, a disconnect after the press, and a save and load between never give twice nor lose the bag.
- No room: the bag stays, nothing is given, and the client sends nothing.
- Every shipped bag over many draws gives only things of its table and the stated number of draws; a gem bag always one gem of its level.
- A passed fifth floor pays exactly one bag, a tenth the two; a floor passed before none; with a full bag they wait at the keeper.
- No weight or table of contents is in a packet: the manifests show it.

## Declared paths

`contracts/Carbon.Contracts.Adventures/**`, `engine/Carbon.Items/**`, `engine/Carbon.Economy/**`, `server/Carbon.Application/World/{Actions,Tower,Hosting}/**`, `server/Carbon.Runtime/Configuration/**`, `server/Carbon.Handlers/Adventures/**`, `server/Carbon.Abstractions/**`, `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Hud/{Activities,Windows,Elements,ItemCells,Composition}/**`, `app/Carbon.App.Networking/**`, `app/Carbon.App/Gameplay/**`, `app/Carbon.App.Rendering/**` and `graphics/**` for the pictures of the items only, `resources/config/**`, `resources/localization/**`, `resources/art/**`, `tools/balance-sim/**`, `tools/screenshots/**`, `docs/**`, `tests/**`.

## Out of scope

Bags from other features. An opening window or animation. Chances shown to the player. The climb, the levels and the arena.

## Definition of done

- [ ] The tests above pass and fail with their change taken out.
- [ ] `git grep -n "TowerItemWire\|TowerChestPage" -- contracts app server` finds nothing.
- [ ] The balance report has no violation and the thresholds are those of `f37cef6e3`.
- [ ] Pictures in both languages: the window, the banner, a bag in the hero's bag with its card, before and after opening.
- [ ] The pull request's text tells of both prompts, and `CI OK` is green.
