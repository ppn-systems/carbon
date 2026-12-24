# 111 — Nothing is kept for older versions

> **Type:** refactor
> **Scope:** `server/persistence`, `server/world`, `engine`, `client`
> **Depends on:** none. Prompts 99 (saves) and 110 (monster spawner) run at the same time: leave the files of their branches for last, and merge master once they are in
> **ADR:** [ADR-119](../adr/ADR-119-no-readers-for-old-data.md), accepted
> **Declared paths:**
> - `server/**`, `engine/**`, `desktop/**`, `contracts/**` (comments and members nothing uses, no value of the wire)
> - `tests/**`
> - `resources/config/**` (fields nothing reads)
> - `resources/localization/en.ini`, `resources/localization/vi.ini` (the message of task 2)
> - `docs/**` except `docs/adr/**` and `docs/execution/**`, `.claude/skills/**`

## Context

The owner wants no compatibility with older versions: old paths go, they are not kept beside the new ones. A search by words found the places below; each is a suspicion until you have read who still writes the old form.

- Verified: `PostgresSchemaMigrator` (639 lines) and `SqliteSchemaMigrator` (669 lines) build today's schema through 45 migrations.
- Verified: `WorldBountyCoordinator` counts `legacyTurns` for rows without a meta row.
- Verified: `ChunkDelta.MigrateTo` rewrites deltas of another generator version.
- Suspected: skills read from the old unlocked mask (`CharacterPersistenceService`), trees felled before growth stages (`PropRegrowthService`), structures without a record "legacy" (`PlacementValidator`), food stacks without a stamp (`FoodSpoilage`), the skill's `Legacy archetype class gate` and `HeroArchetypeClass`, the caller's fallback to "legacy drops" (`EconomyService`), the "legacy" scroll columns (`SettingsModState`), `SkillBarWidget`'s "preserved compatibility property", `AttackHitList`'s and `CraftContext`'s helpers, the `status_effects` v1 text and `needs_poison_seconds` (ADR-039 D5).

## Tasks

1. One schema statement and one version number per database engine (D1). A test compares tables, columns, keys and indexes with what the 45 migrations gave: record that result before you delete them.
2. A database of another version stops the server with a message that names it and says what to do (D2). The client shows a player of a local world a message of its own. Nothing is deleted or changed in that database.
3. Remove every reader, fallback, field and fix-up that only old data needs (D4), with its tests. A delta of another generator version is skipped with one warning per start and the chunk grows from the seed; reword the comment that calls something "legacy" but is in use.
4. Search again by reading: branches on a version or a missing field, defaults for absent JSON members the server always writes, columns nothing writes, config fields nothing reads. List in the PR what you removed and what you kept with the reason.
5. Documents and skills that describe migrations or old formats say what is true now.

## Constraints

- Behaviour with data written by today's version does not change. The numbers of retired opcodes and enum values stay reserved (D5).
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The schema test of task 1 passes for SQLite, and for PostgreSQL where one can run; say which ran.
- [ ] A test starts the server on a database of another version, sees it stop with the message, and finds the file unchanged.
- [ ] A character, a chunk and a guild saved by today's master load unchanged.
- [ ] The PR gives the lines removed and added.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A way to upgrade data of a released version.
