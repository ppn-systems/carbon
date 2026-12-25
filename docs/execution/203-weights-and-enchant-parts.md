# 203 — One weighted pick, and enchanting apart in lookup, pool and price

> **Type:** refactor
> **Scope:** engine, server, tools, desktop
> **Depends on:** 157, 173, 193. The server lines touch no wiring: they land before the second pull request of 164 starts, or after 168.
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `engine/Carbon.Primitives/Random/**`
> - `engine/Carbon.Economy/**`
> - `engine/Carbon.Items/**`
> - `engine/Carbon.Combat/Attacks/**`
> - `server/Carbon.Application/World/Storage/VillageChestLootRoller.cs`
> - `server/Carbon.Application/World/Caverns/CavernChestLootRoller.cs`
> - `server/Carbon.Application/World/Combat/EnchantStrikeHooks.cs`
> - `server/Carbon.Application/World/Actions/PlayerActionService.cs`
> - `server/Carbon.Application/World/Props/PropHarvestCommandService.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/EnchantLineText.cs`
> - `desktop/Carbon.Desktop.Networking/Crafting/AnvilSession.cs`
> - `tools/balance-sim/**`
> - `tests/**`
> - `docs/balance/README.md`

## Context

To pick one entry by its weight, the code walks through a list with one random number. This walk is written nine times: `TraderStockRoller`, `FishingTable`, `LootRoller`, `LuckyWheelOddsTable`, `TreasureTable`, `EnchantmentCatalog.TryRollLine`, `EnchantmentCatalog.RollRank`, and on the server `VillageChestLootRoller` and `CavernChestLootRoller`. `engine/Carbon.Items/Enchanting/EnchantmentCatalog.cs` (795 lines) reads `enchantments.json`, compiles it, finds enchantments, draws them and prices them. The balance tool has copies of fight rules, because the originals stand in the server or in private methods. These are the three pairs of a bane and its monster family (`EnchantStrikeHooks`, `EnchantmentCatalog.GetBaneFamily`, `CombatModel` in `tools/balance-sim`), the health share of an execute (0.25, twice) and the time between two swings (`PlayerActionService.GetAttackCooldownTicks` and `BalanceProfile.BaseSwingSeconds`). The test class `BalanceSimMirrorTests` only checks that the copies still look alike.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Record first with the old code: 200 results from fixed seeds for each of the nine rollers, and the balance report.
- `WeightedPick` in `engine/Carbon.Primitives/Random` draws exactly one `NextInt(0, total)` per pick and walks through the weights. It builds no table and allocates nothing. The nine places call it. What differs stays with the caller: the mask of used entries in `TraderStockRoller`, the weight for nothing and the level filter in `LootRoller`, the clamped roll in `LuckyWheelOddsTable`. `EnhancementTable` works with chances per thousand and stays as it is.
- `EnchantmentCatalog` keeps finding an enchantment, `FitsItem`, `CanAdd` and `GetUsedBudget`.
- Three new types stand beside it in `engine/Carbon.Items/Enchanting`. `EnchantmentCompiler` reads and checks the file (`LoadFromJson`, `Compile`, `CompileEnchant`, `CompileWeights`, `ResolveItem`, `IsLowerSnake`, `Fail`, `ScrollEntry`). `EnchantPool` draws lines and ranks (`TryRollLine`, `PoolWeight`, `RollRank`). `EnchantCost` gives prices (`GetEnchantGold`, `GetServiceGold`).
- The pairs of a bane and its monster family stand once, behind `EnchantmentCatalog.GetBaneFamily`. `EnchantStrikeHooks` and `CombatModel` ask it.
- `WeaponEnchantDamage` and `SwingInterval` in `engine/Carbon.Combat/Attacks` hold what enchantments add to a blow (with the health share of an execute) and the ticks between two swings: the larger of 10 and half of the tick rate, divided by the speed of the weapon, never below 5, with today's rounding. Both take plain numbers, so no project gets a new reference. Server and balance tool call them. `BalanceProfile.BaseSwingSeconds` and `BalanceSimMirrorTests` go.
- `RomanRank` is text. It moves to the client, where `EnchantLineText` and `AnvilSession` use it.
- `EnchantmentCatalog.Empty`, `LuckyWheelTable.Empty`, `ItemSetCatalog.Empty`, `GemCatalog.Empty` and the optional arguments of the `ItemRules` constructor go. The program always hands in all of them. A test that needs less gets a small builder in `tests/shared`.
- The weights of village and cavern chests stay on the server: drop rates never reach a client (core rule 8).
- The balance report and the 200 results of each roller are equal before and after.

## Tasks

1. Write the records of the first decision as tests and keep the balance report as a file of the pull request.
2. `WeightedPick` and its nine callers, one commit for the engine and one for the two rollers on the server.
3. Split `EnchantmentCatalog`; move `RomanRank`; delete the empty catalogs.
4. `WeaponEnchantDamage`, `SwingInterval` and the families; change server and balance tool; delete `BalanceSimMirrorTests`.
5. Correct `docs/balance/README.md` where it names a member that is gone.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `EnchanterTests`, `ForgeBalanceTests`, `LuckyWheelWorldTests`, `VillageChestLootTests`, `CryptChestRefillTests`, the tests of `tests/engine/Carbon.Items.Tests`, `Carbon.Economy.Tests` and `Carbon.Combat.Tests`, and `tests/tools/Carbon.BalanceSim.Tests`. `BalanceSimMirrorTests` holds the copies until both sides call the same rule. Written first: the 200 results of each roller, and a table of `SwingInterval` at several speeds and tick rates.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Every number in `resources/config`, packets, `EnhancementTable`, the wiring of the world.
- Beside this prompt may run: one-store-per-feature, guild-one-writer, grid-and-collision, account-doors, menu-flow-in-parts, structure-bakers, cavern-pocket-parts. Not beside progression-rules-one-home, actions-in-parts or 177. Beside pull request 1 of storage-in-parts only when that one leaves `VillageChestLootRoller` alone.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests/Carbon.BalanceSim.Tests.csproj -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
