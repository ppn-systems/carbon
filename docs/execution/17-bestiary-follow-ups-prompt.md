# Prompt #17 — Bestiary follow-ups from PR #267 review (SkyAbyss, RedMesa, BeachSand, naming, elite docs)

## Findings & Evidence
- Verified: `SkyAbyss` is the solid sky-void around the Skyhaven citadel — `BiomeProperties.cs:60-61` (`IsSolid: true, MoveSpeedMultiplier: 0`), used only by `HandCraftedMapTemplate.cs:18`, `HandCraftedMapCatalog.cs:91`, `SkyhavenLayout.cs:84,96`. Skyhaven is a `TownHub` safe zone (ADR-050, enforced by PR #254). Monsters can never spawn there, so `storm_harpy` listing `SkyAbyss` (`resources/config/monsters.json`) is dead data, and `docs/monsters.md:60` admits it.
- Coordinator decision: SkyAbyss stays monster-free by design (safe sky around a town hub). Remove it from rosters and invert the test.
- Verified (review of PR #267): RedMesa weights — `rock_golem` 50 > `dune_scorpion` 35 > `cinder_salamander` 20, so the new signature monsters are rarer than the old golem.
- Verified: `thornback_boar` has `BeachSand` in `preferredBiomes` (not in prompt #12's design).
- Naming: `moss_treant` uses a term strongly associated with existing fantasy IP; rename to an original name.
- Docs gap: new monsters have `eliteVariant: null` because the catalog only accepts an `isElite` target; not documented.

> Scope: `resources/config/monsters.json`, `resources/config/spawning.json`, `resources/config/loot.json` (only if ids referenced), `resources/art/monsters/`, `resources/art/catalog.cvg.json`, `resources/localization/`, `docs/monsters.md`, `tests/`.

=== PROMPT START ===

# ROLE
Game Designer (creature data) — small, surgical follow-up.

# GOAL
Close the five review follow-ups from PR #267 with data/doc/test changes only.

# TASKS
1. **SkyAbyss**: remove `SkyAbyss` from every monster's `preferredBiomes` and spawn tables. Replace the test `MonsterCatalog_SkyAbyss_HasMonsters` with `MonsterCatalog_SkyAbyss_IsMonsterFree` (asserts no monster lists SkyAbyss and explains why in a comment). Give `storm_harpy` `AlpinePeaks` + `FrozenTundra` (high altitude) instead; keep FrozenTundra ≥ 3 monsters. Update `docs/monsters.md` roster table and the note on line ~60: "SkyAbyss is the void around the Skyhaven TownHub safe zone; intentionally no monsters."
2. **RedMesa**: rebalance weights so the biome's signature monsters dominate: `dune_scorpion` 45, `cinder_salamander` 30 (only at its level band), `rock_golem` 25; keep other entries. Note it as a shared desert/volcanic biome in docs.
3. **BeachSand**: remove `thornback_boar` from BeachSand. Keep BeachSand ≥ 3 land monsters by giving `shore_crab` (already a shore monster) a BeachSand land entry ONLY if its habitat allows land; otherwise keep the boar and document the reason in `docs/monsters.md`. Do not add new monsters.
4. **Rename** `moss_treant` → `moss_warden` (id string, `visualArchetype`, rig file name, catalog entry, loot table id if named after it, localization keys/text en+vi "Moss Warden"/"Hộ Vệ Rêu", docs, tests, screenshot labels). Keep archetypeId 119 unchanged (no save/wire impact).
5. **Elite docs**: add a short section in `docs/monsters.md` explaining `eliteVariant` (must reference a monster with `isElite: true`), that biome signature monsters use night/day elite *rank* overlays instead of a separate elite archetype for now, and how to add one later.
6. Tests: keep `MonsterCatalog_EveryLandBiome_HasAtLeastThreeMonsters` green; add `SpawnWeights_RedMesa_SignatureMonstersOutweighGolem`.

# CONSTRAINTS
- Data/docs/tests only; no engine code unless a test helper needs it. No wire change.
- Follow `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings. Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] No monster references SkyAbyss; new SkyAbyss test passes; storm_harpy spawns in AlpinePeaks/FrozenTundra.
- [ ] RedMesa weights 45/30/25 + new test passes.
- [ ] `moss_warden` rename complete (grep for `moss_treant` returns nothing outside git history).
- [ ] Elite section in docs.
- [ ] `dotnet build`/`dotnet test` `tests/Carbon.Engine.Tests.slnx` + `tests/Carbon.Desktop.Tests.slnx` (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/17]`; draft PR to `master`.

=== PROMPT END ===
