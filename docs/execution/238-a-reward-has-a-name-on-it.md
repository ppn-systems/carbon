# 238 — A reward has a name on it

> **Type:** fix
> **Scope:** server
> **Depends on:** 164 part 2, 232, 233
> **ADR:** none (ADR-019 D3, ADR-028 D1 and D6, ADR-101 D5 and ADR-126 D9 already say it)
> **Declared paths:**
> - `server/Carbon.Application/World/AuthoritativeWorld.TickAndAoi.cs`
> - `server/Carbon.Application/World/Actors/NpcReach.cs`
> - `server/Carbon.Application/World/Inventory/InventoryService.cs`
> - `server/Carbon.Application/World/Enchanting/EnchantingService.cs`
> - `server/Carbon.Application/World/Combat/**`
> - `server/Carbon.Application/World/Commerce/EconomyService.cs`
> - `server/Carbon.Application/World/Loot/**`
> - `server/Carbon.Application/World/Seasons/SeasonService.cs`
> - `server/Carbon.Application/World/Treasure/TreasureService.cs`
> - `server/Carbon.Application/World/Persistence/HeldCharacterSettlement.cs`
> - `server/Carbon.Application/World/Actions/PlayerActionService.cs`
> - `server/Carbon.Application/World/FastTravel/**`
> - `server/Carbon.Application/World/AuthoritativeWorld.cs` and its hosts (removed forwards only)
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `tests/server/Carbon.Host.Tests/**`
> - `docs/economy.md`, `docs/pets.md`, `docs/travel-and-shrines.md`, `docs/adr/ADR-028-*.md`

## Context

Read in master at 2cc58615 and confirmed by a second reader. 164 part 2 has moved some of these lines since. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **Repair is free beside every guard.** Every two seconds the tick looks for a guard, a shrine keeper or a master blacksmith within 110 pixels of each player, and `InventoryService.MendNearbyEquipment` gives 12 durability to every worn item in all 42 slots. A legendary cloak is new after 80 seconds, while the same blacksmith asks up to 29,000 gold and materials for it. Boats and mounts mend too, and the watering can fills itself, because its durability is its water. ADR-028 knows two ways to repair (material at a station, or the blacksmith and his fee), and `docs/economy.md` counts repair as the place where gold leaves the game. The line came with a change of the HUD.
- **It also breaks trades.** `PlayerTradeExchange.StillHolds` wants the same durability as offered. A worn item in a trade beside such an NPC ends the trade with "the offer has changed". `EnchantingService.MendSlotLocked` (Renewal Weave) does the same once a minute.
- **The gear a monster drops after a solo kill belongs to nobody.** In a party `MonsterRewardService` uses `SpawnOwnedDrop`; alone it calls `IKillSpoils.DropOnGround`, which spawns without a claim: it lives 120 seconds instead of 180, and anybody who walks past has it. ADR-019 D3 reserves all drops of a kill for the killer. The same is missing for the rest of a bought, claimed or withdrawn stack that no longer fits (`HeldCharacterSettlement.Give`).
- **A fetching pet leaves its owner's things lying.** The slime takes only entries with `IsKillLoot`. That flag is set for the killer's own claim in `TryRollLoot` and nowhere else: not for the shares of a party, the gear drop, the season token or the treasure map. `docs/pets.md` promises all of them.
- **The home recall scroll is used up when the journey is refused.** `QueueHomeRecallLocked` asks only whether the player is dead. The journey starts after the tick and can still be refused (a vault, auction or mail commit holds the character, another world still owes its save, a war or a duel bars it, the player died). `InvokeHomeRecallSafeAsync` throws the answer away: the scroll is gone, the player stays, and nobody says why.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **D1 — ADR-028 is the only way to repair.** The call leaves the tick, with `MendNearbyEquipment`, its test and `NpcReach.HasFriendlyNpcNear` when nothing else asks for it. ADR-028 and `docs/economy.md` say in one sentence that nothing mends by itself except a Renewal Weave line.
2. **D2 — A frozen bag stays as it is.** Renewal Weave skips a player whose bag is frozen by a trade or held by a commit; it mends at the next minute.
3. **D3 — Every drop of a kill has an owner.** The gear drop always goes through the claim of a kill: for the next member of the party, or for the killer alone. `IKillSpoils.DropOnGround` goes when nobody uses it. `HeldCharacterSettlement` gives the rest of a stack the claim that a bounty ticket without room has.
4. **D4 — The flag is set where the claim is made.** The one place that makes a claim for a kill marks it as kill loot, so shares, gear, tokens, maps and defence rewards all carry it; no caller adds it by hand. Fish and dropped goods stay without it.
5. **D5 — The scroll pays for a journey, not for a try.** Before the scroll is taken, the same question is asked that the journey itself asks (held, owed elsewhere, barred, no destination), with the notice that other refused actions give. If the journey still fails after the tick, the player is told, and the scroll comes back into the bag, or to the player's feet with a claim when the bag is full. The answer of the journey is never thrown away.

## Tasks

1. Tests first, each red on the old code: worn gear beside a guard stays worn; a trade with a worn item beside a blacksmith and with a Renewal Weave line completes; the gear drop of a solo kill is claimed; a pet fetches a party share, a season token and a map; a recall while held leaves the scroll and tells why; a journey that fails after the tick gives it back.
2. The changes above.
3. The documents.

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111). Whether a player may travel is one rule in one place; the recall and the waystone both ask it.
- Everything on the tick stays free of allocation.
- No wire change; a new notice uses an existing refusal where one fits.
- Beside this prompt may run 165 (tick order), 228 (fights), 227 (building ground).
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, listed in the pull request with its fix.
- `git grep -n "IsKillLoot = true"` shows one place.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Prices and fees of repairs.
- Plain goods, stats and swing costs (prompt 233).
- The order of the tick's steps (prompt 165).
