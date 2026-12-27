# Survival Needs (Hunger, Rest, Mood)

Tiered colony survival needs (`engine/Carbon.Survival`). Config: [`resources/config/needs.json`](../../resources/config/needs.json) and [`resources/config/food.json`](../../resources/config/food.json). All rates are per **real minute**, independent of tick rate.

## 1. Hunger & Starvation

Food is `0..100`, draining at `1.6667 × activityMultiplier` per minute:
- **Multipliers**: Resting `0.4` (150 min), Idle `0.5` (120 min), Walking `1.0` (**60 min** to starving), Fighting `1.75` (34.3 min), Sprinting `2.0` (30 min), Swimming `2.5` (24 min).
- **Thresholds**: Fed `≥25%` (mood 0, ×1.0, regen on) · Hungry `<25%` (−6, ×1.0, regen on) · UrgentlyHungry `<12.5%` (−12, ×0.8 speed, **regen blocked**) · Starving `0` (−20, ×0.65 speed, **regen blocked**).
- **Malnutrition**: While starving, severity rises `+0.1/min` (lethal at 1.0 = **10 min**). Every **5s** deals `0.25 + 1.0 × severity` damage. Recovers at `0.05/min` once food > 0.

## 2. Eating & Food Spoilage

- `EatActionSystem.BeginEat` checks state (`Conflict` if eating or food ≥`fullThreshold`, 90%). Meal takes `eatSeconds`; any non-starvation damage interrupts (`MealInterruptedEvent`) without consuming the item. On completion, `MealCompletedEvent` adds nutrition, mood memory, and rolls poisoning via `FoodPoisoningRoll.Sample` (ADR-026 secret key).
- **Food poisoning**: 2 min (`poisoned` status effect, ADR-029): −12 mood, ×0.85 speed, regen blocked, 1 dmg/2s (non-lethal).
- **Food buffs ([ADR-029](../adr/ADR-029-server-authoritative-status-effects.md))**: a cooked dish grants one effect of `status_effects.json` group `meal` through `grantsStatusEffect` in `items.json`: *vigor* (health regeneration ×1.25), *second wind* (stamina regeneration ×1.25), *light step* (speed ×1.05), *focus* (damage ×1.04) or *hearty meal*, the strongest. A player holds one: a new dish replaces it, whichever is stronger. It lasts 5 minutes for a `simple` dish of `food.json`, 10 for `fine` (the moonflower elixir too), 15 for `lavish`, survives a relog and ends at death. Raw food and bread give none. The tooltip names the buff and its minutes.
- **Spoilage ([ADR-016](../adr/ADR-016-perishable-food-freshness.md))**: Raw food spoils while online (`raw_meat` 20m, `slime_jelly` 30m, `berries` 40m → `rotten_food`: +5 food, 60% poison, −10 mood). Cooked meals (`cooked_meat`, `roast_meat`, `bread`, `stew`, `slime_jelly_preserve`, `arcane_pie`, and the dishes made from [farm crops](farming.md)) never spoil. Raw crops do not spoil either.

## 3. Rest ([ADR-018](../adr/ADR-018-rest-need-sleep-and-sit.md)) & Mood

Rest is `0..100`, draining at `0.8333 × multiplier` per minute (idle `0.8`, walk `1.0` = 120 min, sprint/fight/swim `1.5`).
- **Modes (`T` key)**: Sitting `+3/min` · Bed (`wood_bed`) `+10/min` · Enclosed roofed bed `+15/min`. Moving, combat, or damage wakes the player; eating does not. Nobody rests while swimming (medium water or deeper), aboard a boat or holding a ridden mount: the request is refused, and a resting player is stood up when one of those begins. Leaving the world stands the player up first, so a sleeper keeps the Rested buff. Lying down in your own bed, or a host's, makes it your home ([travel](travel-and-shrines.md)).
- **Decorated rooms ([ADR-092](../adr/ADR-092-home-decoration.md), [building.md](building.md))**: in a closed room, *warm* / *cosy* / *luxurious* speed up sitting and sleeping recovery by **5 / 10 / 15 %** and add **+2 / +4 / +6** mood while the player stands inside (`cosiness` in `structures.json`). Both end on leaving the room or opening a wall; no combat number or income changes.
- **Bedroom ([ADR-125](../adr/ADR-125-sprinklers-and-bedroom-rest.md))**: sleeping in a bed in a closed room that is a bedroom ([building.md](building.md)) adds `bedroomRestBonus` (0.5) to that room bonus.
- **Thresholds**: Rested `≥28%` · Tired `<28%` (−6 mood) · VeryTired `<14%` (−12 mood, ×0.93 speed) · Exhausted `0` (−18 mood, ×0.85 speed, **regen blocked**).
- **Mood**: `50 + hunger + rest + poison + up to 4 timed food memories`. Speed penalties stack multiplicatively (starving + exhausted + poisoned ≈ ×0.47).

## 4. Integration

- **Server (`World/Needs`)**: `NeedsService` runs `EatActionSystem` + `NeedsSystem`; `SurvivalEvents` hands what they publish to meals and starvation; `BagSpoilage` ages food in its own step. Syncs via `PlayerStatsChangedEvent` (serialize orders 18–24) on threshold/meal changes and every 10 ticks. Persists via `0006_character_needs` ([ADR-015](../adr/ADR-015-survival-needs-persistence.md)) and `0007_character_rest`; pauses offline. Death resets malnutrition/poison and clamps food ≥50%.
- **Refusals said by the client** (`ItemUseRules`; the server decides and sends no reason): a meal is *still eating* or *too full* (the synced `fullThreshold`); a potion is held back only when it would change nothing (nothing below its maximum, no granted status, no cleansable effect active). Hunger has no say in a potion.
- **Potion cooldown**: `ConsumableCooldown.PotionSeconds` (1.5 s) on server and client. The hotbar veils the waiting slots, and a click during the wait neither plays nor sends. Meals and fireworks do not wait. The wait survives leaving the world ([progression.md](../gameplay/progression.md)), and the server sends it in `PlayerStatsChangedEvent`.
- **Client**: `VitalsClusterWidget` shows hunger and rest as two tiles beside the health and mana bars ([hud-ui.md](../art/hud-ui.md#bottom-of-the-screen)). A caption above them says the state while the player is hungry, tired, poisoned, eating or resting.
