# Prompt #32 — Level cap 999 and a long progression curve (resolves ADR-056, owner chose option B)

## Findings & Evidence
- `docs/balance/README.md` (PR #284) + ADR-056 (Proposed): ~100 h to L99 vs kit grind ≥136 h — every gear kit arrives late/missed; trial ~320 h curve fixed most, full ±30 % rule needs ~700 h.
- Owner decision: option B (long levelling) and raise the level cap to **999**.
- Current caps: `progression.json` `maxLevel: 99`; `economy.json` `maxLevel: 100` + per-band tables up to 100; `spawning.json` level bands up to L80 and `maxLevel 100`; `ItemArchetype.RequiredLevel` documented/validated `1..99` (`engine/Carbon.Items/Definitions/ItemArchetype.cs:38`, `ItemCatalogEntry.cs:114`); tier→level table 1/8/20/35/55/75 (`docs/progression.md`, prompt #15); monster `minLevel/maxLevel` up to 100; stat curves with `maxMultiplier` caps (`spawning.json` statCurves).
- Player level on the wire is `ushort` (e.g. `EntityEquipmentChanged.Level`), so 999 fits; check every `byte` that stores a *character* level (not forge `UpgradeLevel`, which stays 0..10).

> Scope: `resources/config/` (progression, economy, spawning, monsters, items required levels, loot level ranges), engine validation/curves, any `byte`→`ushort` level fields, UI (level display widths, XP bar), `tools/balance-sim` targets, `docs/progression.md`, `docs/balance/`, ADR-056 → Accepted (or new ADR-061), `tests/`.

=== PROMPT START ===
# ROLE
Game Balance Designer + Systems Engineer.
# GOAL
Max level 999 with a smooth, long MMO curve where every gear tier's kit is obtained inside its level band, nothing is OP, and the balance simulator passes with ADR-056's pending decisions removed.
# TASKS
1. ADR-056 → Accepted (or supersede with ADR-061): owner chose long progression + cap 999. Record targets: L1–99 ≈ 100–150 h (early game feel kept), L999 total ≈ 1,500–2,500 h (long endgame), smooth curve (no level > 3× the previous one's time, no flat plateaus).
2. Raise every cap/validator to 999 (progression, economy bands — extend tables smoothly, spawning level bands/distance → level mapping and `levelsPerUnitBeyond`, monster/loot level ranges, RequiredLevel validation 1..999, stat-curve `maxMultiplier`s so L999 monsters stay meaningful). Fix any `byte` holding a character level. Persistence and wire must handle levels > 255 (add a test with level 999).
3. Re-map gear tiers across the new range using the simulator (e.g. tier bands spread over 1–999; keep the 6 existing tiers but you may add tier 7–10 as data placeholders ONLY if needed for the late game — prefer re-spacing; document the final tier→required-level table in `docs/progression.md`). Monster level bands and biome/boss levels must follow.
4. Re-tune XP, gold, drops and sink costs so the sim's standard profile has zero critical violations INCLUDING `gear-missed`, `gear-late`, `tier-skip` (remove them from `PendingOwnerDecision`), plus `forge-grind`/`enchant-grind` (#285) and repair share (#281) within targets; do NOT loosen thresholds or edit owner targets except the levelling targets in task 1.
5. UI: level display up to 3 digits everywhere (HUD, tooltips "Requires Level N", target frame, chat, guild/friend lists, character select) without overflow.
6. Tests: level 999 round-trip (persistence + packets), validators accept 999 and reject 1000, sim standard profile passes with an empty pending list, curve smoothness test.
# CONSTRAINTS
Data-first; engine changes only for caps/validation/types. Follow csharp-style, carbon-packets, testing-style, review-gates, carbon-docs-style. Zero warnings. Merge origin/master on conflicts, no force-push. Never ask; never send_message/send_later; open issues for anything out of scope.
# DEFINITION OF DONE (DOD)
- [ ] Cap 999 end-to-end; ADR accepted; tier table + hours documented.
- [ ] Sim standard profile: 0 critical, pending list empty; before/after report committed.
- [ ] build/test Engine, Server, Host, Contracts, Desktop slnx + balance-sim tests (Release) → 0 warnings.
- [ ] Commit `[exec/32]`; draft PR `feature/level-cap-999`.
=== PROMPT END ===
