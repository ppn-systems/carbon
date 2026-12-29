# Survival Needs (Hunger, Rest, Mood)

Tiered colony survival needs (`engine/Carbon.Survival`). Config: [`resources/config/needs.json`](../../resources/config/needs.json) and [`resources/config/food.json`](../../resources/config/food.json). All rates are per **real minute**, independent of tick rate.

## 1. Hunger & Starvation

Food drains from `needs.json:foodMax` at `needs.json:foodDecayPerMinute`, scaled by what the body does (`needs.json:foodActivity`: resting, idle, walking, fighting, sprinting, swimming). Work costs more food than standing still.
- **Thresholds**, as shares of a full stomach:

| State | Begins below | Effect |
| :--- | :--- | :--- |
| Fed | | health regeneration on |
| Hungry | `needs.json:hungryThreshold` | lower mood |
| UrgentlyHungry | `needs.json:urgentlyHungryThreshold` | lower mood, slower (`needs.json:urgentlyHungrySpeedScale`), **no health regeneration** |
| Starving | empty | lowest mood, slowest (`needs.json:starvingSpeedScale`), **no health regeneration** |

- **Malnutrition**: while starving, severity rises by `needs.json:malnutritionGainPerMinute` and is lethal at 1. Every `needs.json:starvationDamageIntervalSeconds` it deals `needs.json:starvationDamageBase` plus severity times `needs.json:starvationDamagePerSeverity`. It falls by `needs.json:malnutritionRecoveryPerMinute` once there is food again.

## 2. Eating & Food Spoilage

- `EatActionSystem.BeginEat` answers `Conflict` while the player eats or food is at `needs.json:fullThreshold` or above. A meal takes `food.json:eatSeconds`; damage other than starvation interrupts it (`MealInterruptedEvent`) and the item is kept. On completion, `EatActionSystem` adds nutrition and mood memory, rolls poisoning via `FoodPoisoningRoll.Sample` (ADR-026 secret key) and publishes `MealCompletedEvent`.
- **Food poisoning**: the `poisoned` status effect (ADR-029) for `needs.json:poisonDurationSeconds`. It lowers mood (`needs.json:poisonMood`) and speed (`needs.json:poisonSpeedScale`), stops health regeneration and takes a share of full health on each tick (`status_effects.json`). It never kills.
- **Food buffs ([ADR-029](../adr/ADR-029-server-authoritative-status-effects.md))**: a cooked dish grants one effect of `status_effects.json` group `meal` through `grantsStatusEffect` in `items.json`: *vigor* (health regeneration), *second wind* (stamina regeneration), *light step* (speed), *focus* (damage) or *hearty meal*, which is several at once. A player holds one: a new dish replaces it, whichever is stronger. A better dish lasts longer (`items.json:items.grantsStatusDurationSeconds`); the buff survives a relog and ends at death. Raw food and bread give none. The tooltip names the buff and its minutes.
- **Spoilage ([ADR-016](../adr/ADR-016-perishable-food-freshness.md))**: A food with `food.json:spoilSeconds` above zero spoils while it is in the inventory of a player in the world, not in a chest, and turns into `food.json:spoilsInto` (`rotten_food`, which feeds little and often poisons). Raw meat, fish and forage spoil. Cooked dishes and raw [farm crops](farming.md) do not.

## 3. Rest ([ADR-018](../adr/ADR-018-rest-need-sleep-and-sit.md)) & Mood

Rest drains from `needs.json:restMax` at `needs.json:restDecayPerMinute`, scaled by `needs.json:restActivity`.
- **Modes (`GameAction.Rest`)**: a bed (`wood_bed`) in reach (`needs.json:bedReachTiles`) restores `needs.json:restRecoveryPerMinute`, and under a roof more (`needs.json:comfortRecoveryMultiplier`). Sitting without a bed restores only a part of it (`needs.json:sitRecoveryMultiplier`). Moving, combat, or damage wakes the player; eating does not. Nobody rests while swimming (medium water or deeper), aboard a boat or holding a ridden mount: the request is refused, and a resting player is stood up when one of those begins. Leaving the world stands the player up first, so a sleeper keeps the Rested buff. Lying down in your own bed, or a host's, makes it your home ([travel](travel-and-shrines.md)).
- **[Hot springs](hot-springs.md)**: ten seconds standing still in the pool fills rest at once. It gives no Rested buff and makes no home.
- **Sleeping until dawn ([ADR-200](../adr/ADR-200-the-world-keeps-its-hour.md), [ADR-203](../adr/ADR-203-friends-on-the-same-network.md))**: in an own world, a player alone in it and lying in a bed at night may sleep to 06:00 with the interact key. With friends in the world nobody presses anything: once every player in every one of its worlds lies in a bed, five seconds pass in which anybody can still get up, then the night passes for all. One who is awake, dead, in a mine or in a rift holds it up. A dedicated server skips no night. Every world's clock goes forward once; each sleeper wakes whole and Rested; hunger, food in the bag, furnaces, regrowth, effects and fields advance by the time slept. A blood moon or its warning, frozen time or a hunting monster rule it out, and the screen says which.
- **Decorated rooms ([ADR-092](../adr/ADR-092-home-decoration.md), [building.md](building.md))**: in a closed room, *warm* / *cosy* / *luxurious* speed up sitting and sleeping recovery (`structures.json:cosiness.restBonus`) and raise mood (`structures.json:cosiness.moodBonus`) while the player is inside. Both end on leaving the room or opening a wall; no combat number or income changes.
- **Bedroom ([ADR-125](../adr/ADR-125-sprinklers-and-bedroom-rest.md))**: sleeping in a bed in a closed room that is a bedroom ([building.md](building.md)) adds `needs.json:bedroomRestBonus` to that room bonus.
- **Thresholds**: Tired below `needs.json:tiredThreshold` (lower mood). VeryTired below `needs.json:veryTiredThreshold` (also slower, `needs.json:veryTiredSpeedScale`). Exhausted at zero (slower still, `needs.json:exhaustedSpeedScale`, and **no health regeneration**).
- **Mood**: `needs.json:moodBaseline` plus what hunger, tiredness, poison, the room and recent meals add or take away. Speed penalties multiply each other.

## 4. Integration

- **Server (`World/Needs`)**: `NeedsService` runs `EatActionSystem` + `NeedsSystem`; `SurvivalEvents` hands what they publish to meals and starvation; `BagSpoilage` ages food in its own step. The values travel in `PlayerStatsChangedEvent` when a threshold or a meal changes, and on a fixed period (`PlayerReport.StatsPeriodTicks`). Food, malnutrition and rest are saved with the character ([ADR-015](../adr/ADR-015-survival-needs-persistence.md)); nothing drains offline. Death clears malnutrition, poison and food memories, fills rest, and leaves food at `NeedsService.RespawnFoodFraction` of full or more.
- **Refusals said by the client** (`ItemUseRules`; the server decides and sends no reason): a meal is *still eating* or *too full* (the synced `fullThreshold`); a potion is held back only when it would change nothing (nothing below its maximum, no granted status, no cleansable effect active). Hunger has no say in a potion.
- **Potion cooldown**: `ConsumableCooldown.PotionSeconds` on server and client. The hotbar veils the waiting slots, and a click during the wait neither plays nor sends. Meals and fireworks do not wait. The wait survives leaving the world ([progression.md](../gameplay/progression.md)), and the server sends it in `PlayerStatsChangedEvent`.
- **Client**: `VitalsClusterWidget` shows hunger and rest as two tiles beside the health and mana bars ([hud-ui.md](../art/hud-ui.md#bottom-of-the-screen)). A caption above them says the state while the player is hungry, tired, poisoned, eating or resting.
