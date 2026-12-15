# Carbon Documentation Archive

Historical records, completed audit snapshots, and an index of superseded Architecture Decision Records (ADRs).

> **Do not implement against archived material.** Active specifications live in [`docs/`](../README.md) and active decisions in [`docs/adr/`](../adr/).

## Archived Audit Snapshots

- [2026-11-audits.md](2026-11-audits.md) — Consolidated November 2026 codebase, inventory, naming, allocation/DDD, dead-code, test-quality, and wire-protocol audit summaries. Live audit tools remain in [`tools/audit/`](../../tools/audit/README.md).

## Superseded & Retired ADR Decisions

Sequential ADR files remain in [`docs/adr/`](../adr/) to preserve stable cross-references across git history and tests:

| ADR | Original Topic | Current Replacement |
| :--- | :--- | :--- |
| [ADR-004](../adr/ADR-004-dual-transport-tcp-udp-and-online-auth-flow.md) (D5) | Online-only `LoginScene` → `CharacterSelectScene` client boot | [ADR-064](../adr/ADR-064-offline-singleplayer-and-multiplayer-server-browser.md), [ADR-074](../adr/ADR-074-profile-first-skin-and-direct-world-entry.md), [ADR-075](../adr/ADR-075-direct-server-entry-and-in-world-profile-auth.md) |
| [ADR-006](../adr/ADR-006-rpg-progression-equipment-ground-loot-and-skills.md) (§1, §4, §5) | 40-slot bag, `byte AppearancePreset`, Level/XP & 3 fixed skills | [ADR-020](../adr/ADR-020-inventory-commands-and-accessory-slots.md) (42 slots), [ADR-042](../adr/ADR-042-data-driven-races-body-types-and-character-looks.md), [ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md) |
| [ADR-008](../adr/ADR-008-standardized-nine-slice-ui-ranged-combat-and-station-forging.md) (§2) | `CharacterCreate.StartingClass` class selection | [ADR-030](../adr/ADR-030-classless-empty-handed-start.md) |
| [ADR-021](../adr/ADR-021-data-driven-character-progression.md) (D1–D2, D6) | Level 1–100 XP curve, 6 level-allocated stats, gold reset | [ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md) (D3–D5 mitigation/evasion/crit formulas remain active) |
| [ADR-034](../adr/ADR-034-retire-gold-attribute-reset.md) | Retiring `PointAllocationKind.ResetAttributes` on `0x1204` | [ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md) (`CharacterAllocateAttribute` `0x2006`) |
| [ADR-037](../adr/ADR-037-login-flow-and-remember-me-tokens.md) (D5) | External `LoginScene` / `RegisterScene` menu screens | [ADR-074](../adr/ADR-074-profile-first-skin-and-direct-world-entry.md), [ADR-075](../adr/ADR-075-direct-server-entry-and-in-world-profile-auth.md) (D1–D4 remember-me tokens remain active) |
| [ADR-045](../adr/ADR-045-prewarm-road-sites-off-the-tick.md) (D1–D6, D8) | Inter-POI road site prewarming | Retired in #251 (inter-POI roads removed; village streets in [ADR-027](../adr/ADR-027-organic-village-layout-and-generated-buildings.md)) |
| [ADR-056](../adr/ADR-056-leveling-vs-gear-grind-targets.md) | Level 1–100 XP curve vs. Tier 1–6 `requiredLevel` grind conflict | [ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md) (uncapped SM/TN + zero player level locks) |
