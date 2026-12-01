# Prompt #22 — Whole-game progression & balance simulation (L1→99) with a report and data tuning

## Findings & Evidence
- Many systems now set grind targets independently: gear hours per tier (prompt #13, `GearCost_HoursToObtain_MeetsGrindTargets`), forge hours to +10 (#19, `ForgeCost_HoursToPlusTen_MeetsGrindTargets`), enchant hours (#16, `Enchant_CostCurve_MeetsGrindTargets`), smelting fuel/time (#18), required levels 1/8/20/35/55/75 (#15). Each test checks its own formula; nothing checks them TOGETHER against XP curve (`resources/config/progression.json`), gold/drop income (`economy.json`, `loot.json`), monster level bands (`spawning.json`), boss lairs/catalysts (#14) and repair costs (`repair.json`).
- Owner rule: MMORPG long grind, nothing OP, no tier skipping.

> Scope: new tool `tools/balance-sim/` (console app or test project, NOT referenced by server/desktop), `docs/balance/` report, data-only tuning in `resources/config/*.json`, `tests/`.

=== PROMPT START ===

# ROLE
Game Economy / Balance Analyst-Engineer.

# GOAL
A deterministic simulator that plays an average character from L1 to L99 using real config data, reports where pacing breaks (too fast/slow, gold inflation, dead materials, OP combos), and a data-only tuning pass that fixes the worst issues.

# TASKS
1. Build `tools/balance-sim` (reads `resources/config/*.json` via the same catalog loaders the server uses — engine/Configuration — no copies of formulas): simulated player kills level-appropriate monsters (spawning bands, elite/boss rates), earns XP/gold/drops, smelts, crafts the best affordable gear at its required level, forges/enchants when affordable, pays repairs/fuel/fees; parameters: kills per hour, deaths, time split. Seeded and deterministic.
2. Output (markdown + CSV in `docs/balance/`): hours to each level; gold income vs sinks per level band; when each gear tier is obtained vs its required level; time to +10 and to full enchant per tier; damage/EHP vs monster DPS/HP per band (TTK, time-to-die); top 10 strongest legal builds (gear+forge+enchant) vs content; materials that pile up unused.
3. Flag violations: gear tier obtained >30% later/earlier than its level band, gold balance growing unbounded (inflation), any legal build that kills same-level bosses in < 60 s or a tier N+2 player-equivalent, TTK outliers per biome monster.
4. Tune DATA ONLY (no code) to fix the worst violations; re-run; include before/after tables in the PR. Keep owner grind targets.
5. Add a CI-friendly test `BalanceSim_StandardProfile_NoCriticalViolations` (fast profile, < 30 s).

# CONSTRAINTS
- Tool must not be referenced by server/desktop/engine projects. No engine formula forks.
- Follow `testing-style`, `review-gates`, `carbon-docs-style`, `csharp-style`. Zero warnings. Never ask; never use send_message/send_later; open issues for code-level problems you find instead of fixing code.

# DEFINITION OF DONE (DOD)
- [ ] Simulator + report committed; violations list; before/after tuning tables.
- [ ] Test passes; build/test Engine slnx + tool (Release) → 0 warnings.
- [ ] Commit `[exec/22]`; draft PR with the report summary.

=== PROMPT END ===
