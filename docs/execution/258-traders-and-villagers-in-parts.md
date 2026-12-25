# 258 — Traders and villagers in parts

> **Type:** refactor
> **Scope:** `server`, `engine`, `tests`
> **Depends on:** 164 (part 2), 186, 195 (part 3), 247 (merged)
> **ADR:** none (follows ADR-111 and ADR-130)
> **Declared paths:**
> - `server/Carbon.Application/World/Commerce/**`
> - `server/Carbon.Application/World/Actors/**`
> - `server/Carbon.Application/World/Seasons/SeasonService.cs`
> - `server/Carbon.Application/World/Replication/ChunkDeltaServer.cs`
> - `server/Carbon.Application/World/Persistence/WorldSaveService.cs`
> - `server/Carbon.Application/World/AuthoritativeWorld*.cs`
> - `engine/Carbon.Economy/Trading/**`
> - `engine/Carbon.Maps/Settlements/**`
> - `engine/Carbon.Progression/Actors/**`
> - `docs/economy.md`, `docs/architecture.md` where they name a class that moves
> - `tests/**`

## Context

Read on master f66633ad7; nothing was built for this prompt. Check each statement before you act on it. Where the code differs, keep the intent and say so in the pull request.

`server/Carbon.Application/World/Actors/SettlementNpcSpawner.cs` (624 lines, 11 constructor parameters) has five reasons to change:

- it builds the village of a site once;
- it knows who lives where: guard, smith, merchant, general trader, ore broker, provisioner, scroll merchant and fortune teller of a village, the keeper of a shrine, and the permanent people of Skyhaven. Eight methods repeat the same twelve-argument `new NpcActorProfile(…)` with their own numbers for health, speed and patrol;
- it finds the tile a villager can stand on;
- it creates the entity, also for `WanderingTraderService` and `SeasonService`, which take the whole spawner for that one method;
- it puts to rest the villagers whose ground is not loaded.

`TraderKeyOf` and `StyleOf` are rules of a trader and of a village, asked by other services. `(VillageBuildingRole)8` stands for a role that does not exist.

`server/Carbon.Application/World/Commerce/TradeService.cs` (509 lines, 12 constructor parameters) queues requests, resolves trader and reach, sells, buys, writes the stock message into the tick buffer, and turns sales into bytes and back. Its `Execute` lists about 80 command kinds that all answer `Invalid`, so every new command must be added to a class that has nothing to do with it. The ids of the trader profiles are strings in the service, two of them (`"merchant"`, `"general"`) only at their use. `NullTraderStockStore` exists because the store may be missing.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

**D1. Who lives where is a rule of the settlements.** An engine type (for example `Carbon.Maps/Settlements/SettlementCast`, or where the layers allow it to see what it needs) answers for a kind of settlement: which posts it has, each with the archetype, the building or the place beside another post, the patrol, the trader profile if it trades, and what happens without that building (the smith stands at the edge of the plaza). It is data in code in one readable table, not eight methods. Skyhaven's own posts that stand in code today (auctioneer, tower keeper, rift keeper) join the same form; those of `skyhaven.json` keep coming from there.

**D2. Health and speed stand with the archetype or the post, once.** Numbers that differ today stay different. No number changes.

**D3. One class places, one creates, one rests.** On the server: `VillagePopulation` (which sites and chunks are done, builds the village first, asks the cast), `VillagerPlacer` (standable tile, first free tile around a point), `VillagerSpawner` (the entity with its profile and network id) and `VillagerRest`. `WanderingTraderService` and `SeasonService` take only the parts they use. The names are a proposal; one task each is not.

**D4. The key and the style of a trader move to the engine**, beside `TraderIdentity`, `TraderKind` stays a wire kind. The key's numbers stay bit for bit: they seed the stock and name the stored sales, and a test pins three known keys. The scroll merchant's post gets a name in place of `(VillageBuildingRole)8`, with the same key.

**D5. The profile ids have one home** in the engine (`TraderProfiles` or in `TraderCatalog`), all of them, and the mapping to the wire kind stands in the server beside the message that needs it. An unknown profile trades as a general store and the wandering trader stays `None`, as today.

**D6. The trade with a trader in parts:** `TraderReach` (who, which trader, near enough, not departed), `TraderCounter` (sell and buy on the tick), `TraderStockMessage` (offers, prices of the bag, clock, into the outbound buffer), `TraderSalesLedger` (load, take the changed, save, give back; the bytes of a record in one codec). `TradeService` keeps the queue and the port. `WorldSaveService` takes the ledger, not the trade.

**D7. A command of another feature is refused by one arm.** The list of 80 kinds goes: `TraderOpen`, the two batches, everything else `Invalid`. Look whether an analyzer forced the list (then the switch becomes an `if`); do not switch an analyzer off.

**D8. No missing store.** The store is always given; `NullTraderStockStore` goes. Tests use the in-memory store they have.

## Tasks

1. Record first, on the old code: for three seeds the whole list of villagers (archetype, tile, health, speed, patrol, profile, key, style) of one village of each kind, a shrine and Skyhaven, and the stock message of each trader kind with a filled bag. Commit the recording as a test that stays green to the end. The same for the refusals: dead, too far, unknown trader, departed trader, frozen bag, malformed batch, changed prices, sold out.
2. D1 to D5. 3. D6 to D8.
4. Unit tests of the new parts at their own size: the placer (free tile, taken tile, none), the cast (each kind), the ledger (bytes there and back, a failed save comes again).

## Constraints

- Behaviour stays the same, the order of random and of network ids included. No wire change, no change of the stored format.
- No forwarding member is left behind for old callers. The numbers of `WorldCompositionTests` do not rise; lower them where they fall.
- The tick does not allocate more than before; a cached delegate stays cached.
- Open branches touch `AuthoritativeWorld*.cs` (164 part 2b, 223, 226, 228, 232, 234, 253): change only the lines that build these parts.

## Definition of done

- All decisions hold; the recording of task 1 is unchanged.
- No class of the two is above about 200 lines, no constructor above seven parameters without a reason in the pull request.
- Nothing names the removed members, in code or documents.

## Verification

`tools/ci/verify.sh --merge-master`; the Host suite with the trader, settlement, wanderer, season and save tests; `ServerFeatureCostTests` and the tick allocation tests before and after.

## Out of scope

- What traders sell and pay. How villages are built (`VillageMaterializer`). The market of the players and the auction house. The look of the villagers.
