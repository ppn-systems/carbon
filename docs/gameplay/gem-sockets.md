# Gem Sockets

Server-authoritative gem sockets on weapons and armour ([ADR-093](../adr/ADR-093-gem-sockets.md), [ADR-099](../adr/ADR-099-gem-cutting-packet.md),
[ADR-197](../adr/ADR-197-strike-until-it-rises.md), [ADR-198](../adr/ADR-198-more-gems.md), [ADR-226](../adr/ADR-226-gems-to-level-five.md)).
The forge window (`GameAction.Forge`) has two tabs for gems: **Socket Gems** drills sockets, sets and removes; **Combine Gems**
combines gems and cuts rough ones. Numbers live in
[`resources/config/gems.json`](../../resources/config/gems.json) (synced to clients).

## Sockets and gems

- A weapon or armour piece can have sockets, as many as its tier says (`gems.json:socketsByTier`). Accessories and tools
  have none. A piece has no open socket until one is drilled; what is drilled and what sits in it travel with the item.
- A gem has a kind and a level, from I to V. `gems.json:gems` lists the kinds: each gives one stat in a weapon and another in armour,
  stronger at each level, and names the item of each level.
- A socketed item never stacks. Loose gems of one kind and level do.
- A weapon's gems count while it is held; armour gems count while it is worn.

## Drilling

Sockets are drilled in order, one attempt at a time, at a forge in reach. An attempt costs the gold of the piece's tier
(`gems.json:drill.goldByTier`) and one drill bit (`drill.bit`, forged or bought from the smith), and opens the next socket
with the chance of that socket (`drill.chances`). A miss costs the gold and the bit only; the piece, its level and its gems
are never harmed. The server rolls on its own secret stream. One press may ask for up to 100 attempts and stops when the
socket opens or the gold or bits run out.

## Actions

All need a forge in reach and are refused while the bag is held: in a trade, a duel or a guild war, or while a commit holds
the character's saves. A refusal spends nothing.

| Action | Cost | Result |
| :--- | :--- | :--- |
| Insert | `gems.json:insertGoldPerTier` × item tier | Needs a drilled, empty socket. Never fails. |
| Remove | insert fee × `gems.json:removeCostMultiplier` | The gem returns to the bag and the socket stays open. Refused when the bag has no room. |
| Cut | one rough gem (`gems.json:roughGem`) | `gems.json:cutCount` random level I gems, each rolled on the server's secret stream. Refused unless the bag holds the worst case. |
| Combine | `gems.json:combineCount` gems of one kind and level, and the gold of the level made (`gems.json:combineGold`) | One gem of the next level, up to V. Never fails. |
| Combine all | the same, for each combination made | All of one kind the gold pays for, lowest levels first, so that what one level makes counts towards the next. Refused whole when what comes out does not fit. |

Gold is ledgered as `CurrencyReason.Socketing`. Vendors do not buy gems.

## The combine tab

It shows the kinds with how many of each the bag holds, the five levels of the chosen kind, three gems of a level running
into the next, and what the chosen gem and the next give in a weapon and in armour. It opens on a gem that can be combined
and paid for, and its tab wears a mark while there is one. The socket tab leads to it with the gem it shows. The bag's
answer plays the combination: the three run together and a light grows with the level; Reduce Motion, Reduce Flashes and
low graphics quality tone it down. `CombineAllGems` asks for all of a kind and `CombineGems` for one combination.

Levels IV and V come from combining. ADR-226 D4 also gives them to the high chests of the tower, which are not in the game yet.

## Bonuses

Each percentage adds to the same total as enchantment lines and armour set bonuses, then applies once; the existing caps hold
on the sum. Topaz armour adds to the defence of the piece it sits in. An amethyst in a weapon adds execute damage (targets
under `WeaponEnchantDamage.ExecuteHealthFraction` of their health); no gem gives lifesteal. A full set of level III gems, and
one of level V, raises neither kill speed nor survival past the limit `GemBalanceTests` sets for the balance simulation; how the values were
measured is in [ADR-100](../adr/ADR-100-gem-values.md) and [ADR-198](../adr/ADR-198-more-gems.md).

## Gems of the hunt

Three kinds raise what the wearer's own kills pay, and nothing else: power, potential and gold. Each has its own percent,
with no cap; a party splits first, then each member's gems raise their own part. Gold is raised when the monster's pile is
picked up. Quests, crafting, harvests and admin grants are not raised. What a kill leaves over is carried to the next
(`KillGains`). The character sheet shows the gains when the worn gems give any.

## Where gems are kept

Sockets travel with the item through the bag, chests, ground loot, trade, the guild vault and the auction house, whose
window shows the item card of the row under the cursor. A piece with no socket drilled
stores nothing for them.
