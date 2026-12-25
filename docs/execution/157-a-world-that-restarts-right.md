# 157 — A world that comes back as it was, and eight server rules that did not hold

> **Type:** fix
> **Scope:** `engine`, `server`, `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `engine/Carbon.Maps/Streaming/**`
> - `engine/Carbon.Maps/Networking/**`
> - `engine/Carbon.Maps/Building/**`
> - `engine/Carbon.AI/**`
> - `server/Carbon.Application/World/**`
> - `server/Carbon.Application/Social/GuildVaultCommands.cs`
> - `desktop/Carbon.Desktop.Networking/**`
> - `tests/**`
> - `docs/**`

## Context

Eight readers went through the large types of master `8519abc0` and found these faults by reading. The first four and the seventh were checked again in the code; none was reproduced yet.

1. `ChunkDeltaCodec.WriteStructures` does not store `StructureTile.Passability`, and `ReadStructures` builds the tile with the default `Impassable`. After a restart of the server every passable piece of furniture that players built is solid on the server: fences, spike traps, torches, rugs, chairs, farm plots, 26 kinds in all. The client builds the tile from the catalog and walks through, so players are pulled back, monsters cannot step on traps and nobody crosses a field.
2. `ChunkDeltaPacketMapper.FromPacket` and `BuildingGrid.ForcePlaceStructure` read the embedded structure catalog, not the `structures.json` the server sent. On a server with its own file, passability, hit points, speed and roof differ between client and server. `ForcePlaceStructure` also stores an empty tile for a kind it does not know and still raises the count and the revision.
3. `PlayerDamageService.DropAggro` clears the whole threat table of every monster within 480 px when one player goes down. In a party the monster turns for home and heals although the others still fight it.
4. `PlayerActionService`: a staff shot refused for lack of mana has already paid its stamina and started its cooldown, against the comment above it. The client (`ActionSession`) compares the mana with the full cost, while the server charges the cost times `RangedMasteryBonus.ManaCostMultiplier` (down to 0.70), so a trained player cannot shoot although the server would allow it.
5. `MonsterSpawnService` heals an ally at a rally without `MarkDirty(ally, Health)`, so clients see the heal only when the ally moves or is hit. `AttackSystem` marks its own heal.
6. `MonsterRewardService`: a bonus loot roll uses `monsterNetworkId + r + 1` as its key, which is the key of the next spawned monster's own roll. Two pack members killed in one tick can repeat drops.
7. `MonsterRewardService.ResolveMonsterId` answers with the loot table id, so the event `MonsterKilled` for mods says `wolf` for `frost_wolf`; 15 of the 45 shipped monsters never match a script condition on `monsterId`.
8. `GuildVaultCommands.PublishAsync` counts the withdrawals of the other viewers outside its `try`. When that read fails, the acting member gets "nothing moved" after the change was saved and `Ok` was sent, and the remaining viewers get nothing.
9. `FurnaceService`: a furnace that is put back with `IsSmelting` (after a base defence battle, and at a start of the world) never lights its tile until the running ingot is done.
10. `WorldCodexCoordinator` and `CodexTransferCache`: after a change of world the old world writes its older snapshot of the codex last, behind four other saves. When the new world saved in between, the older row replaces the newer one, and what was found there is lost at the next start. The cache also keeps one record for every character seen since the server started, and `DuelService._sent` one entry for every character who ever sent a challenge.

## Decisions

The owner's coordinator decided the following. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

- **A stored structure holds what can change, the catalog holds what it is.** The chunk stores kind, current durability, destroyed, door state, connectivity and the owner's flags. Material, category, passability, roof, speed, maximum durability and harvest tier come from the `StructureCatalog` of that world when the chunk is read and when a packet is read. `ChunkDelta` and the packet mapper take the catalog as an argument; the two uses of the embedded catalog in `BuildingGrid` and the mapper go away. A kind the catalog does not know is left out and counted in one log line per chunk load. Current durability above the new maximum is lowered to it. Raise the format number; no reader for the old format. PR 471 (prompt 135) raises the number of the same codec to 3 and adds names: merge it first when it is on master, else take 4 and leave a line in the PR.
- The rule that decides walking stays the one property `StructureTile.IsSolid`.
- A player who is down leaves the threat table of the monsters around with `ThreatTable.Remove`, their taunt with it. A monster that chased them takes the next in its table and goes home only when none is left. The two callers (death, rift) keep one method.
- A staff shot is decided in this order: weapon, mana, stamina, then both are paid and the cooldown starts. A refused shot costs nothing. The client asks the same engine rule with the mastery it was told, so that button and server agree.
- Bonus rolls get a slot of their own in the random key, not a neighbour's network id. The first roll of a kill keeps its numbers.
- The event for mods carries the id of the monster. Say so in `docs/modding/README.md` if it is not clear there.
- The vault tells every viewer on its own: one failure is logged and the next viewer still gets the state. After `Ok` no failure goes to the acting member.
- A furnace lights whenever it becomes active and `IsSmelting` holds. One method does it, for the restore after a battle, for the start of a world and for the tick.
- The codex of a character has one writer: each snapshot gets a number from the shared cache, and a write whose number is lower than the last one written for that character is dropped. A record leaves the cache when the character is in no world and the store holds its newest state. A duel challenge leaves its table when it ends or expires. Look at how `BountyProgressBook.Flushes` solves the first part and use one way for both if that is simple.
- Marching actors ignore the speed of the ground on purpose (a battle keeps its time); say it in the comment and do not change it.
- False comments that go in the same commit as their neighbour: `CharacterStatCalculator.cs:48-55` (gear above the level counts since ADR-080), `EnchantProfile.Sum` and `EnchantmentCatalog.cs:423` (six tiers, not five), `AttributeEffectsConfig` (+24 health, +3 %).

## Tasks

1. Fault 1 and 2 first, with a test that places one structure of every kind of the shipped catalog, stores and loads the chunk, and compares the whole tile; and one with an edited catalog on the client side. Then the others, one commit each.
2. For each fault a test that fails before the fix. Where two worlds or a failing store are needed, use the doubles that exist.
3. Take care of the other branches: PR 471 edits `ChunkDeltaCodec` and `MonsterRewardService`, PR 452 `AiStateMachine` and `MonsterSpawnService`, PR 479 `ActionSession`, PR 464 `DuelService`. Keep your edits small there.
4. Update the documents that describe the stored format.

## Constraints

- One responsibility per class; domain rules live in `engine/`, not in a service of the server; no new partial file of a large type. A rule or number stands in one place.
- No path, field, fallback or setting stays for an older version. Old chunk data does not load; the owner knows that this round needs new worlds.
- No change of a packet's fields and no new package.
- No allocation on the tick or while a client reads chunks that it did not have before.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every fault has a test that fails when its fix is taken back.
- [ ] A world with all 26 passable kinds is walkable in the same places before and after a restart.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Splitting the large types these faults live in: the refactor round does that after this fix.
- Faults in the windows of the client, which get a prompt of their own.
