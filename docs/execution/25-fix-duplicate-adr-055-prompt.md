# Prompt #25 — Fix master CI: duplicate ADR-055 number

## Findings & Evidence
- Master `c06bdcc` CI fails `Carbon.Contracts.Tests.AdrNumberingGuardTests.AdrFiles_Numbers_AreUniqueAndWellFormed`.
- Cause: PR #277 added `docs/adr/ADR-055-armour-fx-replication.md` and PR #284 added `docs/adr/ADR-055-leveling-vs-gear-grind-targets.md` (merged minutes apart).

> Scope: `docs/adr/`, any file referencing the balance ADR (`grep -rn "ADR-055" .`), nothing else.

=== PROMPT START ===
# ROLE
Docs maintainer.
# GOAL
Unique ADR numbers; master CI green.
# TASKS
1. Rename `docs/adr/ADR-055-leveling-vs-gear-grind-targets.md` → `docs/adr/ADR-056-leveling-vs-gear-grind-targets.md`, update its title/heading number.
2. Update every reference to the balance ADR (docs/balance, docs/*.md, code comments, tests) from ADR-055 to ADR-056; leave references to the armour-fx ADR-055 untouched (check context of each hit).
3. Run `dotnet test tests/Carbon.Contracts.Tests.slnx -c Release` and the Engine slnx.
# CONSTRAINTS
Docs/comments only. Never ask; never use send_message/send_later.
# DEFINITION OF DONE (DOD)
- [ ] `AdrFiles_Numbers_AreUniqueAndWellFormed` passes; full Contracts + Engine Release tests green.
- [ ] Commit `[exec/25]`; draft PR `fix/duplicate-adr-055`.
=== PROMPT END ===
