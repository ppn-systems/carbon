# 38 — Add fishing by water tier, biome and hour

> **Type:** feat
> **Scope:** `items`, `server/world`, `desktop`
> **Depends on:** ADR-083 (carbon#327) and 33 (carbon#329), both merged
> **Declared paths:**
> - `contracts/Carbon.Contracts.Items/**`
> - `engine/Carbon.Primitives/Random/GameplayDomain.cs`
> - `engine/Carbon.Items/**`, `engine/Carbon.Economy/**`
> - `server/Carbon.Abstractions/World/**`, `server/Carbon.Application/World/**`, `server/Carbon.Handlers/Items/**`, `server/Carbon.Host/**`
> - `desktop/**`
> - `resources/config/**`, `resources/art/**`, `resources/localization/*.ini`
> - `docs/economy.md`, `docs/balance/**`, `docs/README.md`, `docs/fishing.md`
> - `tests/**`

## Context

ADR-083 decides the feature; read it first. This prompt assigns what the ADR leaves open:

- Items `371–373` are the wood, iron and crystal rod, `374–381` the eight fish, `382–383` the two dishes. `384` stays free.
- Recipes `193–200` are cooking. Recipes `201–203` craft the three rods.
- `GameplayDomain.Fishing` is the ASCII tag `"GK_FISHN"`, encoded like its neighbours.
- `WorldCommandKind` values `70` and `71` are free for cast and reel.
- Opcodes: `FishingCast` `0x40F8`, `FishingReel` `0x40F9`, `FishingStatus` `0x40FC`.

## Findings

- Verified: `WaterDepth.TierOf` gives the tier of a tile, `WorldEnvironmentState.ComputeTimeOfDayHours` the hour, and `CombatService.HasLineOfSight` the line of sight. `Program.ServerOnlyDocuments` lists the documents that are never synced.
- Verified: `LuckyWheelOddsTable` and `LuckyWheelRoller` in `Carbon.Economy` are a server-only weight table with a keyed roll, and are never referenced by the desktop client.
- Verified: `ToolCapabilities` has one free purpose bit after `Build = 1 << 5`.
- Verified: `GearEconomyTests.Loot_EveryDroppedResource_HasTwoRecipeUses` and `ItemReachabilityTests` check sources, sinks and recipe uses of items. They read loot tables, traders and recipes, so they do not know about `fishing.json` yet.
- Verified: food freshness and spoiling come from `resources/config/food.json` (`raw_meat` is the model).
- Suspected: a balance simulation run changes when recipes are added, because the simulated player cooks. Check, and regenerate `docs/balance` with the tool if so.

## Tasks

1. Fishing works end to end as ADR-083 D1 to D8 describe: cast, wait, bite, reel, and the fish in the bag or on the ground with the fisher's claim.
2. `fishing.json` holds the fish table (tier, biome, hours, weight, minimum rod) and the timings. Loading rejects unknown items, empty tiers and values out of range. Every tier a player can reach from the shore has a fish at every hour.
3. Rods, fish, dishes and recipes exist with art and names in every locale. Better rods wait less and open rare fish.
4. The client casts with the rod in hand at the pointed water tile, shows the line and float, signals the bite in picture and sound (use an existing clip), and reels with the same action. It uses no explanatory text beyond the item tooltip and refusal notices.
5. Tests that prove:
   - each cancel cause of D1 ends the cast without a fish, and so does a reel before the bite or after the window;
   - a client cannot fish out of range, without line of sight, on land, without a rod, dead or during a trade;
   - no packet sent before a successful reel depends on the species or the bite time, except the bite signal itself;
   - a second cast replaces nothing and grants nothing twice;
   - gold per hour from selling fish stays at or under half of monster gold per hour at the same level, for every rod (ADR-083 D6), read from the shipped config and `docs/balance/gold-bands.csv`;
   - an idle world with waiting fishers does not allocate per tick.

## Constraints

- ADR-083 wins over this prompt. A conflict between them is a blocker issue.
- Rolls use the secret gameplay key, never the world seed or client input. The species may be rolled at the bite or the reel, but the client learns it only on success.
- Wrong result to avoid: a client timer that decides success. The server measures the 1.5 s window in ticks from the moment it signals the bite.
- Wrong result to avoid: `fishing.json` or a weight reaching a client through config sync, a packet or a shared assembly the desktop loads.
- Extend the guard tests so they see the new fish source. Do not add fish to an exemption list.
- No protocol version bump and no migration.
- Prompt 40 (performance) runs in parallel and owns the existing files in `desktop/Carbon.Desktop.Rendering`, `desktop/Carbon.Desktop.VectorArt` and `server/Carbon.Application/World/Replication`. There, put fishing code in new files and limit edits to existing files to the lines that hook it in. Do this part last, and merge `master` before you start it.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 5 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR has a table of the fish (tier, biome, hours, price, recipes) and one of gold per hour per rod against monster gold.
- [ ] The balance report has 0 critical violations and no new warning.
- [ ] The PR shows a real client screenshot of the float on the water and one of the bite signal.
- [ ] `docs/fishing.md` describes the feature and is linked from `docs/README.md`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A fishing skill or mastery, bait, fishing contests, codex entries for fish, and showing another player's line and float.
