# ADR-021: Data-Driven Character Progression, Combat Stats and Attribute Reset

- **Date**: 2026-11-27
- **Status**: Superseded in part by [ADR-080](ADR-080-power-potential-progression-and-timed-skill-mastery.md) (Level 1–100 XP curve, 6 level-allocated attributes, and `0x1204` point allocation replaced by uncapped `SM`/`TN`, 9 direct attributes, and 12 Power Realms; D3–D5 mitigation, evasion, and deterministic `CombatRoll` formulas remain active in `engine/Carbon.Progression`)
- **Scope**: `resources/config/progression.json`, `engine/Carbon.Progression`, `contracts/Carbon.Contracts.Entities`, `server/Carbon.Application/World`, `desktop/`, `tests/`
- **Design**: [`docs/gameplay/progression.md`](../gameplay/progression.md)

## Context

Hardcoded linear XP (`100 + 75 * (level - 1)`) reached level 99 in ~2.6 hours, and compiled progression tables lacked magic resist, evasion, attack speed, crit scaling, and client sync. Progression balance must move into one validated config document shared by server and client.

## Decision

- **D1 — Synced Config (`resources/config/progression.json`):** Defines XP anchors, kill XP formula, attribute point brackets/milestones, base/per-level/per-attribute stat blocks, caps, mitigation curves, and respec pricing. Validated fail-fast by `ProgressionConfig.LoadFromJson` and hot-reloadable (ADR-014 D7/D12).
- **D2 — Five Attributes:** `PrimaryAttributeId` appends `Dexterity = 4` alongside `Vitality = 0`, `Wisdom = 1`, `Power = 2`, `Agility = 3` (persisted by ID in `CharacterProgressionBinaryCodec`, append-only).
- **D3 — Derived Stats & Mitigation:** `DerivedCharacterStats` appends magic resist, crit chance, crit damage, attack speed, evasion rating, and HP/MP regen; defense, magic resist, and evasion follow `min(cap, rating / (rating + K + perAttackerLevel * attackerLevel))`.
- **D4 — Damage Kinds:** Monsters with any `Spell` attack deal magical damage on `Spell`/`Projectile`; `MagicFocus` scales with spell power.
- **D5 — Deterministic Rolls:** Crits and dodges use `CombatRoll.Roll(chance, nonce, salt)` over per-character `CombatRollNonce`.
- **D6 / D7 / D8 — Reset, Budget Safety & Persistence:** Added `PointAllocationKind.ResetAttributes = 2` on `EntityAllocatePoint` (`0x1204`, later retired by [ADR-034](ADR-034-retire-gold-attribute-reset.md)). Over-budget loads refund free; no DB migration required.

## Amendment (2026-12-24): no unused settings and no defaults in code

`progression.json` no longer has the attribute point brackets and milestones, the fallback `attributeCost`, the `respec` price or `experience.kill.eliteMultiplier` of D1: nothing paid them out. All nine curves of `attributeCosts` and the realm list of `powerRealms` must be in the file; no table in code fills a missing one. A file or mod that still has a removed key is refused as an unknown member.
