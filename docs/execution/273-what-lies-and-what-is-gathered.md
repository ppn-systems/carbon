# 273 — What lies on the ground, and what is gathered

> **Type:** refactor
> **Scope:** server, engine (one caller in desktop)
> **Depends on:** 164 part 3, 238, 239, 272
> **ADR:** none (ADR-019, ADR-040, ADR-111 and ADR-130 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/Loot/**`
> - `server/Carbon.Application/World/Props/**` (`PropHarvestCommandService.cs` and `SaplingPlanting.cs`: caller edits only)
> - `server/Carbon.Application/World/Replication/SpawnIdentityLookup.cs` and one new file beside it, `server/Carbon.Application/World/Hosting/WorldTables.cs`, `server/Carbon.Application/World/Pets/PetFetch.cs`
> - `engine/Carbon.Economy/Loot/**`
> - `engine/Carbon.Items/Harvesting/**` (new), `engine/Carbon.Items/Catalog/Tools/**`, `engine/Carbon.Items/Components/LootDropComponent.cs`
> - `engine/Carbon.Maps/Props/**`
> - `tests/server/Carbon.Host.Tests/**`, `tests/engine/Carbon.Economy.Tests/**`, `tests/engine/Carbon.Items.Tests/**`, `tests/engine/Carbon.Maps.Tests/**`
> - Caller edits only: `server/Carbon.Application/World/AuthoritativeWorld*.cs`, the files under `World/` that drop or read loot, strike props (`Actions/PlayerActionService.cs`) or read the sapling code, `desktop/Carbon.Desktop.Networking/World/MapMutationApplier.cs`, `tests/architecture/Carbon.Architecture.Tests/WorldCompositionTests.cs` (only to lower a number), `tests/architecture/Carbon.Architecture.Tests/ServerAuthorityTests.cs` (the list of balance types and its allowlist); `docs/architecture.md`, `docs/enchanting.md`, `docs/smelting.md` (only names and paths that moved)

## Context

`GroundLootService` (492 lines) and `PropHarvestService` (508 lines, 17 constructor parameters) each hold rules and the server's work around them.

**A thing on the ground**
- The service holds the book of stacks; four ways to drop one (merged, claimed, thrown out, coins); merging; which stacks a walker collects and when the dropper's own drop is armed again; what a pet may fetch; whether a door tile is covered; the replicated identity of a stack; expiry.
- "The stacks near a point" is written four times. Three fall back to the whole book when the fixed buffer (32 or 64) is full. `CollectOwnedWithin` does not: with 32 or more stacks around, a pet may never see its owner's thing.
- The rules of a stack (protection, who may take it, merging, grace, re-arming, lifetime) live in server types (`GroundLootEntry`, `LootClaim`) and private methods. Without economy rules the lifetime falls back to `new GroundLootConfig()`, written again in `EconomyService`, `InventoryService` and `AuthoritativeWorld.Features.cs`.
- `LootDropComponent` carries a copy of the item and an owner id beside the despawn tick. In production only the tick is read.
- `GroundLootPickupService` takes ten parameters, four of them optional delegates; a world that forgets one behaves differently and says nothing.

**A gathered prop**
- One class chooses the target of a swing, evaluates the tool, damages the prop, decides what falls (tree by stage, everything else by the harvest table), rolls yield lines and blessings, grants experience and fills the packet.
- The tiles a swing tries (the aim, then three ahead) are written twice, in `HasStrikeTarget` and `SwingAtWorld`. "Category to tool target" stands in the service and twice in `MapMutationApplier`.
- `OutboundPropChange` is filled by hand in the harvest service, the harvest command and `PropRegrowthService` (twice).
- `Harvested` and `YieldMultiplier` are settable after construction with silent defaults. `PropRegrowDelayTicksLocked` ignores both tile arguments. `replicateToolWear` with `out toolWear` is one answer given two ways. `ToolWearHandler` has one implementation.

**Rolls.** All use the secret key, each domain keyed by tick and tile (enchant yield and blessing also by player). The order of the spawns decides network ids and merging: a felled tree drops wood, sapling, enchant extras, then the bonus (from the sapling's generator, drawn after the sapling); another prop drops the harvest, enchant extras, then the vein bonus.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request. Prompt 238 decides who owns a drop and where a kill's claim is made, 239 also edits the pickup: build on what they left and do not reopen it.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a stack keeps its own rules.** The stack and its claim move to `engine/Carbon.Economy/Loot` and answer by themselves: protected, may this character take it, may it take another stack in (and how much is left over), is it past its grace, is the drop of its thrower armed again, may a pet of this character fetch it. Time, distance and the stack size come in as arguments. The radii and the grace stand there. Claims that callers build by hand ("this character, as long as it lies") become a named way to make a claim. The ground loot rules, with their default for a world without economy, are read from one property of `WorldTables`.
- **D2, the server keeps the book and the entities.** Apart: the book of what lies (with one query "stacks near a point", which every reader uses and which is complete when the buffer is full; the order stays: the grid's, or the book's once the buffer is full, since it decides merging and pickup); dropping; what a walker collects; the replicated identity (with `SpawnIdentityLookup` in Replication). The type the rest of the world drops through keeps today's calls, and may keep its name, so that busy callers do not change.
- **D3, the fetching pet sees every stack in reach.** This is the one change of behaviour; D2's query brings it. Test it with more than 32 stacks, the owner's farthest from the point asked for: a full overlap query keeps the nearest.
- **D4, the component is a clock.** `LootDropComponent` holds the despawn tick only; the book is the one place that knows what a stack is.
- **D5, taking.** The bag and the wallet are two pieces of work with their own classes, behind the one call that exists. No optional delegate: what the pickup needs is required, as a class or a required argument.
- **D6, what gathering yields is an engine rule.** In `engine/Carbon.Items/Harvesting`: which evaluation a prop gets (category, tree stage, creative), and what a break gives (stacks in their order, with offsets, and experience), with yield lines and blessing as inputs. The caller hands in the secret key of the tick (`GameplayKey`, as for `LootRoller`); domains, their inputs and the order of draws stay, and a generator that is not made today is not made. The factor of mastery stays with the strike, because `Carbon.Progression` depends on `Carbon.Items`. The item codes `sapling` and `arcane_dust` live there. `MapMutationApplier` asks the same rule for the tool target; that rule is a type without yields, and `ServerAuthorityTests` lists each type that holds yields beside, or in place of, `PropHarvestDropResolver`, so the client cannot read them. The tiles a swing tries are one function beside `ToolReach`.
- **D7, the server's parts of a harvest**: the strike on one prop (wear, damage, the chunk marked); the swing of the tick (target, the answer of a prop that resists, a structure behind it); putting the yield on the ground; what breaking brings the harvester (experience, saving, achievement), which takes over `OnPropHarvestedLocked`; telling a prop's change, used by all four places above. `Strike` returns the worn slot and the caller replicates it; the order of the slot changes stays.
- **D8, a young tree is no field.** A sapling that is cut before it has grown gives the sapling back and nothing else: no experience, no harvest counted. Today planting and cutting one sapling can be repeated for ever for both. A test, red before.
- **D9, nothing else a player sees changes**, and no wire or stored form.

## Tasks

1. **Record first, on the old code**, and keep it as a test: with a fixed seed, every prop kind of the harvest table and every tree stage, broken by the tick swing and by the harvest key, with and without yield lines, a blessing, mastery and creative; then merging, a thrown stack walked away from and back to, a full bag, a partial pickup, a gold pile in a party, a pet. Written down after each step: network ids, items, positions, claims and despawn ticks, experience, wear, the packets in their order. It must pass before and after, except the row D8 changes.
2. D1 with table tests in the engine; D6 with tests in the engine, the roll order among them.
3. D2, D4, D5, D7, one part per commit, each deleting what it replaces. D3 with its test, red before.
4. Move tests that now test an engine rule to the engine; no assertion gets weaker, apart from those on removed members (the item and owner of `LootDropComponent`).

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation.
- No allocation on the tick or a swing in steady state.
- The world's lock is held where it is held today.
- At most seven constructor parameters for every class you create or split; none takes `AuthoritativeWorldDependencies` or the world.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The recorded run of task 1 did not change but for D8.
- [ ] No class under `World/Loot` or `engine/Carbon.Economy/Loot` that you touched, and none that replaced `PropHarvestService`, has more than 250 lines; `PropHarvestService` is gone or does one thing.
- [ ] `git grep -n "new OutboundPropChange" server` finds one place.
- [ ] `git grep -n -E "ToToolTargetKind|ToolWearHandler|replicateToolWear|YieldMultiplier \{|Harvested \{" server` finds nothing.
- [ ] `git grep -n "new GroundLootConfig()" server` finds one place.
- [ ] One method under `World/Loot` asks the simulation for the loot around a point.
- [ ] The pet test of D3 passes and was red on the old code.
- [ ] `WorldCompositionTests` numbers are equal or lower.
- [ ] The pull request shows types and lines before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Loot tables, kill, defence and death drops in `EconomyService` beyond their calls.
- The harvest command's own parameters, and the split of regrowth from sapling planting.
- New drops, odds, radii or times. Faults you find: list them in the pull request, do not repair them.
