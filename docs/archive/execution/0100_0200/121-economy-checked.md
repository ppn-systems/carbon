# 121 — Trader prices, the Mythril bounty and a wider economy check

> **Type:** fix
> **Scope:** `server`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `engine/Carbon.Economy/**`
> - `resources/config/**`
> - `tools/balance-sim/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Two income rules do not follow the documents, and the balance simulation does not see most income sources.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Findings

- **Traders charge every player the base price for food and potions; the level price bands never apply.** Verified by reading: TradeService.cs and :421 pass ushort.MaxValue. The bands end at 95-100 (economy.json), so EconomyConfig.cs returns 100, and PriceBook.cs applies only that to consumables. Commit 708d5687 replaced state.Level with the sentinel. docs/economy.md still lists the bands as a sink. ADR-080 removes equip and craft level locks and says nothing about vendor bands, so whether flat prices were intended is an owner decision.
  Fix to start from: Pass Math.Clamp(GetEquivalentStage(state.Power), 1, 100) in both places, so that the quote and the buy match. If flat prices are wanted, delete the bands and retune the simulator and docs instead.
- **The Mythril bounty can ask for 1 to 3 kills of a common Storm Harpy and pay boss-tier rewards.** Verified by reading: BountyBoardPolicy.cs adds non-cavern monsters with minLevel >= 35 to the Mythril pool. In the shipped data only storm_harpy qualifies (the other level 35+ monsters prefer Cavern), and it is neither elite nor boss. It spawns at weight 110 (spawning.json). BountyTierCatalog gives Mythril KillBossOrElite, 1-3 kills, 1400-2300 gold, and the HUD shows the boss objective text. The code adds it on purpose, but that contradicts the contract kind.
  Fix to start from: Delete the minLevel >= 35 branch. Note that Mythril then targets slime_king (level 5) or orc_warlord, which is easier than a harpy. Either use the existing bosses-and-elites pool for Mythril, or have the owner choose the elite flags, in the same change.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

- Price bands apply by the stage of the power of the player, in the quote and in the purchase, as the simulation and docs/economy.md assume.
- A Mythril bounty names one boss of level 35 or more that has a lair a player can reach on the surface, one kill. If no boss qualifies, elites of that level.

Part 1, balance simulation first.
- Add models in the style of TowerRewardModel and SeasonShopModel: quest chain, treasure maps, lucky wheel (expected value against stake), fishing sales, bounties.
- Report gold per hour and the share of hunting income at the same stage.
- A violation is raised when one repeatable source beats 1.5x hunting at its stage, or when the wheel's expected value is above its stake.
- Regenerate docs/balance. If shipped numbers already break a limit, fix the config in the same PR and say so.

## Tasks

1. Fix every finding at its cause. If one turns out wrong, prove it in the PR with path and line instead.
2. Build every part of the decisions, in their order.
3. Update the documents that describe the changed behaviour, and both languages for each new text.

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each finding has a test that fails without its fix, or a proof that it cannot happen.
- [ ] Each rule and limit in the decisions has a test that fails when it is broken; what no test can show (look, sound) is described with captures or figures.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New quests (prompt 129).
