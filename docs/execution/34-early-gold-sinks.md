# 34 — Close the early-game gold sink gap and review the other balance warnings

> **Type:** fix
> **Scope:** `resources/config`, `docs/balance`
> **Depends on:** none (runs in parallel with 32, 35 and 36)
> **Declared paths:**
> - `resources/config/*.json`
> - `docs/balance/**`
> - `docs/economy.md`
> - `tests/engine/Carbon.Economy.Tests/**`
> - `tests/tools/Carbon.BalanceSim.Tests/**`

## Context

`docs/balance/balance-report.md` has 0 critical violations and 4 warnings. The owner wants them handled and leaves the proposal of numbers to you. The owner reviews the numbers in the PR and merges it.

## Findings

- Verified in `gold-bands.csv`: at stages 8–19 sinks take 28.9 % of income. `designTargets.sinkShare` asks for at least 35 % from level 10. The band earns 1,077 gold from monsters and 114 from sales in 1.49 h, and spends 43 on fees, 177 at vendors, 20 on repairs and 104 at the forge. About 73 more gold spent, or less earned, closes the gap.
- Verified: the later bands already sink 92 to 99 % of income, above the 60 % maximum of the same target. A lever that acts on all levels makes them worse.
- Verified: the other warnings are `dead-material` for `copper_ore` (4.9 % used, limit 5 %), and `pacing` at stage 11 (0.04 h after 0.13 h) and stage 26 (0.49 h after 0.12 h).
- Suspected: the two `pacing` warnings come from single lucky or unlucky kills of the default run key. Check with other values of `--key`.

## Tasks

1. Bring the sink share of stages 8–19 to at least 35 % with the smallest change that acts on that band.
2. Bring `copper_ore` to at least 5 % use if a small recipe or material change does it.
3. Run the simulation with at least five keys before and after. For each `pacing` warning, say whether it persists across keys. Fix it only if it does and a local change is enough; otherwise leave it and explain.
4. Regenerate `docs/balance` with the tool and correct `docs/economy.md` where a number changed.

## Constraints

- Do not change `designTargets`, the rules or thresholds of `tools/balance-sim`, or the player model. Moving the target is not a fix.
- Wrong result to avoid: a result that holds only for the default key. The band must reach 35 % on average over your keys, and on the default key.
- No new critical violation or warning on the default key, and no later band's sink share rises by more than one percentage point.
- No arbitrage: buying, crafting and selling back never gains gold.
- Server-only data stays server-only.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The regenerated `docs/balance/balance-report.md` has no `gold-sinks` warning for stages 8–19 and 0 critical violations.
- [ ] The PR has a table of every changed number (old, new, reason) and one of the sink share per band before and after, per key.
- [ ] The PR states the outcome for `copper_ore` and for each `pacing` warning.
- [ ] A second run of the simulation leaves `git status` clean.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The high sink share of the bands from stage 20 on. Report what you notice; do not tune it.
