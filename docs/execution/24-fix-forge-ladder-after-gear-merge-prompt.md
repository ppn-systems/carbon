# Prompt #24 — Fix master CI: forge ladder/hour tests broken by the #274 + #275 merge

## Findings & Evidence
- Master `a060b79` CI `build-test` FAILED (run 46655694057, job 142671403129) after PR #274 (gear tier 3–6) and PR #275 (forge +35% curve) merged 11 s apart without being tested together.
- `Carbon.Economy.Tests.ForgeBalanceTests`:
  - `ForgeCost_HoursToPlusTen_MeetsGrindTargets`: tier-1 +0→+10 = 23.54 h, target 10–20 h.
  - `ForgeLadder_PlusTenTierN_WeakerThanTierNPlus2`: +10 `crystal_staff` (tier 3) = 59.4 ≥ weakest +0 tier-5 item 56.
  - `ForgeLadder_WithMaxEnchant_StillBelowTierNPlus2Plus10Percent`: +10 `crystal_bow` (tier 3) ×1.24 enchant = 63.6 ≥ 61.6.
- Root cause (suspected, verify): #274 added tier-5 weapons whose base damage is only slightly above tier-3 staff/bow, and changed prices/materials that feed the forge hour model.

> Scope: data only in `resources/config/items.json`, `resources/config/enhancement.json`, `resources/config/recipes.json`/traders if a price feeds the hour model; `docs/economy.md`, `docs/enhancement.md` tables; tests only if a test is objectively wrong (explain).

=== PROMPT START ===

# ROLE
Game Balance Engineer (data fix).

# GOAL
Master CI green again with the ladder rules and grind targets intact (do NOT loosen thresholds to pass).

# TASKS
1. Reproduce: `dotnet test tests/Carbon.Engine.Tests.slnx -c Release --filter FullyQualifiedName~ForgeBalanceTests`.
2. Ladder: raise the weakest tier-5 weapons per family (staff, bow, and any other family flagged) so +0 tier 5 > +10 tier 3 and > +10 tier 3 × best enchant ÷ 1.10, keeping per-family monotonic tier steps (#274's `GearStats_IncreaseMonotonicallyByTier`) and #274's hours/price tests green; or lower tier-3 staff/bow base slightly if that is the cleaner fix — justify with a table.
3. Forge hours tier 1: tune `enhancement.json` tier-1 gold multiplier/material qty (data) so +0→+10 tier 1 lands in 10–20 h without breaking other tiers.
4. Update docs tables; run ALL Engine, Server, Host, Desktop test slnx in Release; nothing else may regress.

# CONSTRAINTS
- Data first; no threshold loosening. Zero warnings. Follow `testing-style`, `review-gates`, `carbon-docs-style`.
- Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] The 3 failing tests pass; full Release test run green.
- [ ] Commit `[exec/24]`; draft PR `fix/forge-ladder-after-gear` with before/after numbers.

=== PROMPT END ===
