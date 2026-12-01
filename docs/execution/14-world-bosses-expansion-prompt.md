# Prompt #14 — Three new land world bosses with lairs and signature drops

## Findings & Evidence
- Verified: only 3 bosses exist — `abyss_leviathan` (water, `spawning.json` `bossLairs`), `crimson_overlord` and `glacial_titan` (`spawning.json` `landBossLairs`, e.g. crimson_overlord in VolcanicAshland/RedMesa). Forest, swamp/jungle, desert-savanna and SkyAbyss/alpine regions have no boss.
- Verified: bosses use `MonsterRank.Boss = 5` (`contracts/Carbon.Contracts.Entities/MonsterRank.cs:27`), `BossLairSystem` (`docs/monsters.md` §1), economy boss multipliers (`economy.json` gold `bossMultiplier` 12, diamond 40).
- Verified: existing attack kinds `Melee`, `Projectile`, `Spell` (Circle/Cone), `Leap` with `requiredRank`, `procEffectKey`, `visualVfxId` (`monsters.json` attacks).
- Depends on prompts #12 (biome monsters/materials) and #13 (gear tiers) for themed drops — run after both merge.

> Scope: `resources/config/` (monsters, spawning, loot, items), `resources/art/monsters/`, `resources/art/items/`, `resources/art/catalog.cvg.json`, `resources/localization/`, `docs/monsters.md`, `tests/`.

=== PROMPT START ===

# ROLE
Encounter Designer + Technical Artist.

# GOAL
Three ORIGINAL land world bosses (archetypeId 126–128), each owning a region, with a readable 3–4 attack kit built from existing attack kinds, a lair, and unique drops that feed the tier 5–6 gear from prompt #13.

# TASKS
1. Bosses (tune vs. existing bosses: HP 2400–3200, L-range 1–100 like peers):
   - `elder_rootwarden` (126) — AncientForest, BlossomWoods: giant walking tree. Kit: root eruption Circle Spell ring around itself, thorn volley Projectile fan, stomp Leap, summons none (no new mechanics). Drops: `rootwarden_heart` (unique), heartwood, amber_sap.
   - `mire_matriarch` (127) — MistySwamp, TropicalJungle: colossal swamp toad-like beast. Kit: tongue lash long Melee, toxic Cone Spell (poisoned), belly-flop Leap with large area. Drops: `matriarch_gland`, swamp_toxin, lurker_hide.
   - `tempest_roc` (128) — AlpinePeaks, SkyAbyss: storm bird. Kit: lightning Circle Spells at range, feather barrage Projectile, diving Leap. Drops: `tempest_plume`, storm_feather, harpy_talon.
2. Add each to `landBossLairs` (biomes, lairChance ~0.35–0.4, respawn/idle/grace like peers). SkyAbyss: if the lair system requires land tiles and SkyAbyss has none, restrict to AlpinePeaks and note it.
3. Unique boss items (ids next free after #13) as high-tier crafting catalysts: each is required by at least one tier 6 recipe from #13 (add recipes if needed) and sellable at a high price.
4. Rigs (≥ 45 shapes, boss-scale `worldHeight` like peers, clips `idle`, `walk`, `attack` + per-kit), crisp pixel-art style; catalog entries; en/vi localization; telegraph-friendly attack timings (windup ≥ 18 ticks for big hits).
5. Docs: add the bosses to `docs/monsters.md` with kit tables.
6. Tests: `BossLairs_EveryNewBoss_HasLairAndLoot`, `BossLoot_UniqueItem_UsedInRecipe`, `BossAttacks_BigHits_HaveReadableWindup` (windup ≥ 18 for damageMultiplier ≥ 2). Regenerate the boss filmstrip/showcase (`docs/screenshots/boss_attack_phases.png`) and look at it.

# CONSTRAINTS
- Based on master after #12 and #13 merged (verify `boar_tusk` and a tier 6 armour exist; else stop and open an issue).
- No new attack kinds, status effects or wire changes. Original designs only.
- Follow `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings. Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] 3 bosses, lairs, loot, unique items, rigs, localization present.
- [ ] 3 named tests pass; existing tests pass.
- [ ] `dotnet build`/`dotnet test` `tests/Carbon.Engine.Tests.slnx` + `tests/Carbon.Desktop.Tests.slnx` (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/14]`; draft PR to `master` with kit tables and boss screenshot.

=== PROMPT END ===
