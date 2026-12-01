# Prompt #14 — Three new land world bosses with lairs and signature drops

## Findings & Evidence
- Verified: only 3 bosses exist — `abyss_leviathan` (water, `spawning.json` `bossLairs`), `crimson_overlord` and `glacial_titan` (`spawning.json` `landBossLairs`, e.g. crimson_overlord in VolcanicAshland/RedMesa). Forest, swamp/jungle, desert-savanna and SkyAbyss/alpine regions have no boss.
- Verified: bosses use `MonsterRank.Boss = 5` (`contracts/Carbon.Contracts.Entities/MonsterRank.cs:27`), `BossLairSystem` (`docs/monsters.md` §1), economy boss multipliers (`economy.json` gold `bossMultiplier` 12, diamond 40).
- Verified: existing attack kinds `Melee`, `Projectile`, `Spell` (Circle/Cone), `Leap` with `requiredRank`, `procEffectKey`, `visualVfxId` (`monsters.json` attacks).
- Depends on #12 (merged). Runs independently of #13.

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
3. Unique boss items (next free item ids at merge time) as rare catalysts (see CONSTRAINTS), each used by at least one existing recipe/upgrade path and sellable at a high price.
4. Rigs (≥ 45 shapes, boss-scale `worldHeight` like peers, clips `idle`, `walk`, `attack` + per-kit), crisp pixel-art style; catalog entries; en/vi localization; telegraph-friendly attack timings (windup ≥ 18 ticks for big hits).
5. Docs: add the bosses to `docs/monsters.md` with kit tables.
6. Tests: `BossLairs_EveryNewBoss_HasLairAndLoot`, `BossLoot_UniqueItem_UsedInRecipe`, `BossAttacks_BigHits_HaveReadableWindup` (windup ≥ 18 for damageMultiplier ≥ 2). Regenerate the boss filmstrip/showcase (`docs/screenshots/boss_attack_phases.png`) and look at it.

# VFX & ANIMATION ASSETS
- Every boss attack needs readable telegraphs + impact VFX (ground rings/cones, projectiles, landing shockwave, enrage aura) and the bosses need proper clips (idle, walk, each attack windup/strike, hurt, death). Use existing `resources/vfx/` sheets first.
- If something is missing you MAY download free pixel-art VFX packs (license must allow free commercial use and bundling, e.g. CC0 / CC-BY / the same vendors already listed in `resources/vfx/ATTRIBUTION.txt`). Read and record the license; append author, pack name, URL and license to `resources/vfx/ATTRIBUTION.txt`; put sources under `resources/thirdparty/<pack>/` and only repacked sheets into `resources/vfx/sheets/` + `vfx.json`. Never use ripped/commercial-only/unclear-license assets. Creature art stays declarative vector rigs (`.cvg.json`); raster is allowed only for VFX sheets, as today.
- Add new status/visual effects only if needed for a readable kit (e.g. a short slow, knock-up, or root using existing status-effect plumbing); document them.

# CONSTRAINTS
- Based on current master (#12 bestiary is merged; #13 tier-6 gear is NOT required). Unique boss items must be useful NOW: make them rare catalysts for high Forge levels (+7..+10) and for crafting Greater/Ancient enchant scrolls (if enchanting has merged by then; else for existing high-tier recipes), and sellable at high prices; add a TODO note in docs that #13 tier-6 recipes will also consume them.
- No new attack kinds, status effects or wire changes. Original designs only.
- Follow `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings. Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] 3 bosses, lairs, loot, unique items, rigs, localization present.
- [ ] 3 named tests pass; existing tests pass.
- [ ] `dotnet build`/`dotnet test` `tests/Carbon.Engine.Tests.slnx` + `tests/Carbon.Desktop.Tests.slnx` (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/14]`; draft PR to `master` with kit tables and boss screenshot.

=== PROMPT END ===
