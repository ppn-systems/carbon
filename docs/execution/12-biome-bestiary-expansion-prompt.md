# Prompt #12 — Biome bestiary expansion: 8 new signature monsters (data + rigs + loot + materials)

## Findings & Evidence
- Verified (`resources/config/monsters.json`, 17 monsters): biomes share the same few monsters. `wild_slime` and `death_knight` appear in 13 of 14 land biomes; `SkyAbyss` has **0** monsters; `BlossomWoods` has 3 (incl. an off-theme `ash_wraith`); `AncientForest`, `LushPlains`, `BeachSand` have identical rosters (slime, slime_king, skeleton_archer, death_knight); `DuneDesert`/`RedMesa` and `MistySwamp`/`TropicalJungle`/`Savanna` also share rosters.
- Verified: only `crimson_demon` (L45–100) plus 3 bosses cover levels 50+, while `spawning.json` level bands go to L80 at 5000 tiles and max 100 (`docs/monsters.md` §4).
- Verified pipeline: a monster = entry in `resources/config/monsters.json` (fields: id, min/maxLevel, archetypeId, displayName, visualArchetype, lootTableId, eliteVariant, radius, stats, ranges, behavior, preferredBiomes, attacks), loot table in `resources/config/loot.json`, rig `resources/art/monsters/<id>.cvg.json` + entry in `resources/art/catalog.cvg.json` `monsters[]`, localization in `resources/localization/en.ini` and `vi.ini`. Attack kinds: `Melee`, `Projectile`, `Spell` (Circle/Cone), `Leap` (`docs/monsters.md` §3). Catalog validation fails fast on unknown fields and biome/habitat mismatches (`tests/engine/Carbon.Creatures.Tests/MonsterCatalogTests.cs`).
- Verified: highest archetypeId 117; highest item id 230 (`resources/config/items.json`).

> Scope: `resources/config/`, `resources/art/monsters/`, `resources/art/items/`, `resources/art/catalog.cvg.json`, `resources/localization/`, `docs/monsters.md`, `tests/`. No new attack kinds, no C# engine changes unless a validator must accept new data.

=== PROMPT START ===

# ROLE
Game Designer + Technical Artist (data-driven creatures, declarative vector rigs).

# GOAL
Each land biome gets a recognisable signature monster, SkyAbyss gets its first monster, levels 35–90 get more variety, and every new monster drops a themed material. All monsters are ORIGINAL designs (no names, looks or lore copied from existing games).

# TASKS
1. Add these 8 monsters (archetypeId 118–125). Tune stats relative to existing monsters at the same level; use only existing attack kinds and existing `procEffectKey`s in `status_effects.json`:

   | id | Biomes | Lv | Role | Kit idea | Drops (new material + existing) |
   |---|---|---|---|---|---|
   | `thornback_boar` (118) | LushPlains, Savanna, AncientForest | 3–22 | Melee | short charge Leap + gore | `boar_tusk`, `boar_hide`, raw_meat |
   | `moss_treant` (119) | AncientForest, BlossomWoods | 14–42 | Melee (slow, tanky) | root-slam Circle Spell + branch swipe | `heartwood`, `amber_sap` |
   | `bog_lurker` (120) | MistySwamp | 16–46 | Melee ambush | Leap from long range + bite (poisoned) | `lurker_hide`, `swamp_toxin` |
   | `dune_scorpion` (121) | DuneDesert, RedMesa | 12–44 | Ranged | venom Projectile + sting Melee | `chitin_plate`, `scorpion_venom` |
   | `shade_panther` (122) | TropicalJungle | 22–58 | Melee skirmisher | pounce Leap + double claw, flees at low HP | `shade_pelt`, `panther_claw` |
   | `bloom_moth` (123) | BlossomWoods, TropicalJungle | 8–32 | Caster | spore Cone Spell (slow) + dust bolt | `moth_dust`, `silk_thread` |
   | `cinder_salamander` (124) | VolcanicAshland, RedMesa | 42–85 | Caster/Melee | flame Cone Spell (burning) + tail whip | `salamander_scale`, ember_shard |
   | `storm_harpy` (125) | AlpinePeaks, SkyAbyss | 36–80 | Ranged kiter | feather volley Projectile + dive Leap | `storm_feather`, `harpy_talon` |

   Each gets an `eliteVariant` pointing to itself or `null` per existing conventions, sensible behavior/pack settings, `nightWeight` entries in `spawning.json` if tables use them.
2. Reduce roster overlap: remove `death_knight` from `BeachSand`, `LushPlains`, `BlossomWoods` and `ash_wraith` from `BlossomWoods`; keep every biome ≥ 3 land monsters. Update spawn weights so the signature monster is the most common in its home biome.
3. Add the 16 new materials to `items.json` (ids 231–246, `category: resource`, tier matching monster level, stack sizes like existing materials), with item icons `resources/art/items/<id>.cvg.json` (≥ 4 shapes, follow the style section in `resources/art/README.md`) and catalog entries.
4. Add loot tables in `loot.json` (guaranteed + weighted entries, `goldBase`/`diamondBasePpm` scaled like peers).
5. Create 8 rigs `resources/art/monsters/<id>.cvg.json` with `idle`, `walk`, `attack` + per-kit clips (`attack_leap`, `attack_spell`, `attack_bow` etc. as used by peers), ≥ 30 shapes each, convex polygons 3–12 verts, readable crisp pixel-art style matching `docs/screenshots/monsters_showcase.png` (bold silhouette, clear face, 2–3 value steps). Register them in `catalog.cvg.json` (title/subtitle/accent).
6. Localization: names (and any description keys peers have) in `en.ini` and `vi.ini`.
7. Docs: update the archetype table in `docs/monsters.md` §2 and add a "Biome rosters" table.
8. Tests:
   - extend catalog tests: `MonsterCatalog_EveryLandBiome_HasAtLeastThreeMonsters`, `MonsterCatalog_SkyAbyss_HasMonsters`, `MonsterCatalog_EveryMonster_HasRigAndLootTable`, `LootTables_NewMaterials_AreDroppedBySomeMonster`.
   - regenerate `docs/screenshots/monsters_showcase.png` (add the new monsters; extend the capture layout if needed) and look at it.

# CONSTRAINTS
- No wire-protocol change (archetype ids are data). No new attack kinds or status effects.
- Do not change existing monsters' stats or ids (only biome lists/weights in task 2).
- Follow `carbon-repo-navigation`, `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings.
- Never ask questions; never use send_message/send_later; open a GitHub issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] 8 monsters, 8 rigs, 8 loot tables, 16 materials + icons, localization en/vi present.
- [ ] 4 named tests pass; all existing Creatures/Items/Desktop art tests pass.
- [ ] `dotnet build`/`dotnet test` for `tests/Carbon.Engine.Tests.slnx` and `tests/Carbon.Desktop.Tests.slnx` (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/12]`; draft PR to `master` with biome roster before/after table and showcase image.

=== PROMPT END ===
