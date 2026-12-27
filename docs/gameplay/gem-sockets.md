# Gem Sockets

Server-authoritative gem sockets on weapons and armour ([ADR-093](../adr/ADR-093-gem-sockets.md), [ADR-099](../adr/ADR-099-gem-cutting-packet.md)).
The **Gems** tab of the forge window (`GameAction.Forge`) sets, removes, cuts and combines gems. Numbers live in
[`resources/config/gems.json`](../../resources/config/gems.json) (synced to clients).

## Sockets and gems

- A weapon or armour piece has sockets by its tier (`gems.json:socketsByTier`). Accessories and tools have none. The
  count comes from the item, so it is not stored; only the gems in the sockets are.
- A gem has a kind and a level. `gems.json:gems` lists the kinds: each gives one stat in a weapon and another in armour,
  stronger at each level.
- A socketed item never stacks. Loose gems of one kind and level do.
- A weapon's gems count while it is held; armour gems count while it is worn.

## Actions

All need a forge in reach and are refused while the bag is held: in a trade, a duel or a guild war, or while a commit holds
the character's saves. A refusal spends nothing.

| Action | Cost | Result |
| :--- | :--- | :--- |
| Insert | `gems.json:insertGoldPerTier` × item tier | Never fails. |
| Remove | insert fee × `gems.json:removeCostMultiplier` | The gem returns to the bag. Refused when the bag has no room. |
| Cut | one rough gem (`gems.json:roughGem`) | A random level I gem, rolled on the server's secret stream. |
| Combine | `gems.json:combineCount` gems of one kind and level | One gem of the next level. |

Gold is ledgered as `CurrencyReason.Socketing`. Vendors do not buy gems.

## Bonuses

Each percentage adds to the same total as enchantment lines and armour set bonuses, then applies once; the existing caps hold
on the sum. Topaz armour adds to the defence of the piece it sits in. An amethyst in a weapon adds execute damage (targets
under `WeaponEnchantDamage.ExecuteHealthFraction` of their health); no gem gives lifesteal. A full set of the highest gems
raises neither kill speed nor survival past the limit `GemBalanceTests` sets for the balance simulation; how the values were
measured is in [ADR-100](../adr/ADR-100-gem-values.md).

## Where gems are kept

Sockets travel with the item through the bag, chests, ground loot, trade, the guild vault and the auction house, whose
window shows the item card of the row under the cursor. Inventory and chunk data
written before sockets load unchanged, without gems.
