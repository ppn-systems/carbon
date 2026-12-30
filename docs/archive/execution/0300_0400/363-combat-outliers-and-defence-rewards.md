# 363 — Align combat TTK outliers, land boss floor and base defence rewards

> **Type:** fix
> **Scope:** resources/config, tools/balance-sim
> **Depends on:** none; active neighbours 358 (`resources/config/{spawning,loot}.json`, `docs/gameplay/monsters.md`) and 359 (`fix/359-faults-the-documents-showed`: `resources/config/{economy,recipes}.json`, `docs/balance/**` if D4 changes a report) — merge `origin/master` when beginning and before the gate
> **Declared paths:**
> - `resources/config/monsters.json`
> - `resources/config/loot.json`
> - `resources/config/progression.json`
> - `tools/balance-sim/Carbon.BalanceSim/**`
> - `tests/tools/Carbon.BalanceSim.Tests/**`
> - `tests/engine/Carbon.Creatures.Tests/**`
> - `tests/engine/Carbon.Economy.Tests/**`
> - `docs/balance/**`
> - `docs/world/base-defence.md`

## Context

`docs/balance/balance-report.md` and `docs/balance/violations.csv` report 6 `ttk-outlier` warnings (`bloom_moth` and `skeleton_archer` at stages `44`, `64` and `87` taking `0.34×–0.40×` of the stage median TTK), a `48 s` fastest legal boss kill in `docs/balance/builds.csv` (`tier 1 +10 enchanted @ L1` against `sun_scarab_pharaoh`, below the `60 s` floor of `BossBuildModel.MinKillSeconds`), and a flat `29`-gold material payout on `defence_reward` that drops a won base defence battle from `1.49×` of 20 minutes of hunting in stages `1–7` down to `0.70×` in `55–74` and `0.60×` in `75–155` against ADR-096 D6. No new ADR is needed: this enforces ADR-080, ADR-081, ADR-096 D6 and ADR-186.

## Findings

- Verified: `OutlierModel.Measure` tests every spawnable land monster at each gear tier band's midpoint and `OutlierModel.Check` flags `ttk-outlier` warnings outside `[1 / OutlierModel.Ratio, OutlierModel.Ratio]` (`[0.40, 2.50]`). `bloom_moth` (`minLevel: 8, maxLevel: 100`, base `hp: 90, armor: 3`) and `skeleton_archer` (`minLevel: 8, maxLevel: 100`, base `hp: 85, armor: 4`) fall below `0.40×` from stage `44` upwards because open-ended `maxLevel: 100` monsters (`MonsterDefinition.OpenEndedLevel`) share those stages with mid- and late-game species of much higher base health and armor.
- Verified: `FarLandsTests` requires every land table in `resources/config/spawning.json` to keep at least three spawnable species from stage `36` upwards and at least one open-ended species at every level, and `resources/config/tower.json` band 2 uses `skeleton_archer` on Floor 10.
- Verified: `LandBossLairSource.NearestLairDistance` places every land boss lair at least `1,800` world units from the world spawn, so no land boss can exist at stage `1`. `BossBuildModel.Check` skips builds below `LowestLairStage`, yet `BuildSearch.Assess` scales every `LandBossLairs` entry down to `hero.Level` (even at stage `1`, producing `47.6 s` and `50.5 s` in `builds.csv` and `48 s (floor 60 s)` in `BalanceReportWriter.Markdown`). In addition, `sun_scarab_pharaoh` (`hp: 3000, armor: 24`, in the `beast` bane family) has lower base durability than peer Tier-4 land bosses (`gnoll_warchief` and `tidecaller_hydra`), making it the fastest-killed boss in every row of `builds.csv`.
- Verified: `DefenceRewardDrop.Drop` rolls `defence_reward` (`resources/config/loot.json`) with `LootContext(sourceLevel, sourceLevel, IsElite: true)`. `DefenceRewardModel.Measure` compares `RewardGold + RewardMaterials` against 20 minutes of hunting, but `defence_reward` has only `minLevel: 1` Tier 0–2 entries (`29` gold sale value at every stage) while `LootTable.GetGoldMean` scales with `level^0.6` clamped at `maxLevel` (`100`), and `DefenceRewardModel` has no `Check` method wired into `BalanceAnalysis.Analyze`. `LootEntry.AllowsLevel` treats `maxLevel == 0` or `>= 100` as open-ended above stage `100` and bounds intermediate bands when `1 <= maxLevel < 100`.
- Suspected: `none`

## Tasks

1. Tune `bloom_moth` and `skeleton_archer` in `resources/config/monsters.json` so all `ttk-outlier` warnings are eliminated across every measured band (`0.40 <= Ratio <= 2.50`) while preserving their ranged/caster glass-cannon profile relative to melee species, keeping `FarLandsTests` green, and keeping Challenge Tower Floor 10 within its `180 s` limit.
2. Extract one shared lair-minimum-stage rule used by both `BuildSearch.Assess` and `BossBuildModel` so `BuildSearch.Assess` evaluates each `BossLairConfig` at `Math.Max(hero.Level, lairMinStage)` (the weakest stage at which that boss lair can legally exist in the world) and `BossBuildModel.Check` enforces `BossBuildModel.MinKillSeconds` (`60 s`) across every `BuildRow`; bring `sun_scarab_pharaoh`'s base `hp` and `armor` in `resources/config/monsters.json` to parity with peer Tier-4 land bosses so every row of `docs/balance/builds.csv` and the report's fastest boss kill summary are at least `60 s`.
3. Re-band `defence_reward` in `resources/config/loot.json` (tuning `goldBase`/rolls and adding stage-banded mid- and high-tier building/smithing materials via `minLevel`/`maxLevel`) so `DefenceRewardRow.Ratio` stays near `1.0×` of 20 minutes of hunting (`[0.80, 1.25]`) across every gold band; add `DefenceRewardModel.Check` wired into `BalanceAnalysis.Analyze` to flag out-of-band `defence-reward` ratios; update `docs/world/base-defence.md` only where wording names the reward items (without copying config numbers, per `LivingDocumentTests`).
4. Regenerate `docs/balance/**` via `tools/balance-sim/Carbon.BalanceSim`. If combat TTK adjustments shift `BestFarStageGrowth` and push any of the five judged keys (`22, 1, 2, 3, 4`) outside ADR-186 `wayUp` realm-hour targets, update `resources/config/progression.json` (`experience.kill.farStages.growthPerStage`) strictly to the tool's printed three-decimal fit.
5. Add unit tests in `tests/tools/Carbon.BalanceSim.Tests/**` proving `BuildSearch.Assess` never evaluates a land boss below its nearest legal lair stage, `BossBuildModel.Check` flags any build under `60 s`, and `DefenceRewardModel.Check` passes within target bounds and flags rows below or above the bounds.

## Constraints

- Preserve ADR-080, ADR-096 D6 and ADR-186 (`0` critical violations across the standard report and across the five judged keys `22, 1, 2, 3, 4` for `pacing`, `realm-hours` and `kit-ore`).
- Plausible wrong result 1: Raising `sun_scarab_pharaoh` HP by 30%+ while leaving `BuildSearch.Assess` evaluating land bosses at stage `1` — `crimson_overlord`, `gnoll_warchief` and `tidecaller_hydra` will simply become the new `< 60 s` stage-1 boss in `builds.csv`, or over-buffing shared bosses will push Challenge Tower / Rift / `SignatureItemModel` checks out of bounds.
- Plausible wrong result 2: Setting `maxLevel: 99` on the highest band of `defence_reward` entries — `DefenceRewardModel.Measure` evaluates the `75–155` band at midpoint stage `115`, where `LootEntry.AllowsLevel(115)` rejects `maxLevel < 100` unless `maxLevel` is `0` (omitted) or `>= 100`.
- Plausible wrong result 3: Capping `bloom_moth` or `skeleton_archer` `maxLevel` below `100` in a way that leaves `BlossomWoods` or `TropicalJungle` short of `FarLandsTests` species minimums, or writing raw config numbers into `docs/world/base-defence.md` that violate `LivingDocumentTests`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release` produces `0` critical violations and `0` `ttk-outlier` and `0` `defence-reward` warnings in `docs/balance/violations.csv`.
- [ ] Every row in `docs/balance/builds.csv` has `boss_ttk_s >= 60.0`, and `docs/balance/balance-report.md` reports a fastest legal boss kill of at least `60 s`.
- [ ] Every row in the Base defence table of `docs/balance/balance-report.md` has `Reward / hunting` within `[0.80, 1.25]`, with `Reward materials (sale value)` scaling above `29` gold in mid and late stage bands.
- [ ] New tests in `Carbon.BalanceSim.Tests` covering boss lair minimum stage in `BuildSearch` and `DefenceRewardModel.Check` pass, and fail when the change is reverted.
- [ ] `FarLandsTests`, `FishingTableTests` and `LivingDocumentTests` pass, and every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests/Carbon.BalanceSim.Tests.csproj -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `dead-material` and `wheel-stake` warnings (handled in prompts 362 and 360), fishing progression (361), new monster species, new items, or wire/persistence changes.
