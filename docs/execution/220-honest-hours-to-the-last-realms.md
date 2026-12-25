# 220 — Honest hours to the last realms, and a balance analysis with one class per question

> **Type:** fix
> **Scope:** tools, engine
> **Depends on:** 174
> **ADR:** none (follows ADR-080 and ADR-111)
> **Declared paths:**
> - `tools/balance-sim/**`
> - `tests/tools/Carbon.BalanceSim.Tests/**`
> - `engine/Carbon.Creatures/Spawning/LandBossLairSource.cs`
> - `tests/engine/Carbon.Creatures.Tests/**`
> - `docs/balance/**`

## Context

`tools/balance-sim` plays a character kill by kill to stage 155. For the realms above that, `BalanceAnalysis.EstimateEndgameHours` estimates the hours: it takes a normal monster by day and an elite one by night and pays each with `ComputeRankedKillReward`. The multiplier it hands over is 1.35 by day and 1.85 by night. Those are the **health** multipliers of a veteran and an elite (`spawning.json`, `MonsterRanksConfig`). The experience multipliers are 1.0 for a normal monster and 2.2 for an elite. The kill-by-kill half of the tool asks `MonsterRankPolicy.GetExperienceMultiplier` (`Spoils.cs`), as the server does. So the hours of tiers 9–12 in `docs/balance/balance-report.md` (1,110.8 to 72,530.8 h) count 35 % too much power by day and 16 % too little by night.

`MinLairLevel` repeats the rule of `LandBossLairSource`, `max(1800, activationRadius × 1.4)`, with a comment that names the file it was copied from.

`BalanceAnalysis.cs` has 607 lines: the composition, six measurements, nine checks and seven record types. Newer questions already have one class each with `Measure` and `Check` (`TowerRewardModel`, `RiftRewardModel`, `SignatureItemModel`, `SeasonShopModel`, `LuckyWheelRewardModel`, `WorldBossRewardModel`). `PendingOwnerDecision` is a dictionary that has been empty since ADR-081; the report, the exit code and a test still go through it.

The plan was made by reading master; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- The estimate asks `MonsterRankPolicy.GetExperienceMultiplier` for the rank it fights, and scales by the stage difference as `Spoils` does. One place turns a kill into power: `Spoils` and the estimate call the same method.
- The nearest distance of a lair is a public member of `LandBossLairSource` (or of `BossLairConfig`, whichever reads better) that its constructor uses too. The tool asks it.
- One class per question, after the pattern that stands there: `Measure` gives rows, `Check` adds violations. Candidates: power realms with their estimate (`PowerRealmModel`, `EndgamePace`), the tier ladder, combat per band, outliers, use of materials, gear timing, gold inflation, pacing, builds against bosses, the hours of forge and enchanter (`UpgradeCostModel` gets its `Check`). `BalanceAnalysis` composes them and sorts the violations. Every row type stands in its own file.
- `PendingOwnerDecision`, `Unresolved`, the column "Pending", its sentence and its test go. The tool exits with 1 on a critical violation.
- Every other number of the report stays as it is, byte for byte.
- No number in `resources/config` changes. When a rule turns critical through the honest hours, that is a finding for the pull request, not a reason to tune.

## Tasks

1. Tests first: the experience of one kill in the estimate equals what the server pays for that monster and rank (red today); a lair's nearest distance is the one the source uses.
2. The fix, the regenerated report, and a table in the pull request: hours of tiers 9–12 before and after.
3. The split, with a report that is identical to the one of task 2 apart from the removed column and sentence.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback.
- The report stays deterministic: the same configuration and key give the same bytes.
- Zero warnings, no suppression, no new package, no new project.
- Keep out: `EnhancementTable`, `RepairTable`, `EnchantmentCatalog`, `ProgressionConfig` (prompts 198 and 203), monster AI and attacks (211, 215), every number in `resources/config`.
- Beside this prompt may run: every other prompt but 198 and 203.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The test of task 1 was red on the old code; the pull request shows its message.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] `git grep -nE "1\.35f|1\.85f|1800f" -- tools/balance-sim` shows nothing.
- [ ] No file of the tool holds more than one top-level type; `BalanceAnalysis.cs` holds only composition.
- [ ] `docs/balance` says what the honest hours are and how the estimate is made.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/tools/Carbon.BalanceSim.Tests/Carbon.BalanceSim.Tests.csproj -c Release
dotnet test tests/engine/Carbon.Creatures.Tests/Carbon.Creatures.Tests.csproj -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
git status --short docs/balance
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Tuning. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
