# 237 — One word for one thing

> **Type:** fix
> **Scope:** desktop
> **Depends on:** 176, 177, 178, 231
> **ADR:** none (`docs/art/look.md` and `docs/quests.md` get the rule)
> **Declared paths:**
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `desktop/Carbon.Desktop.Hud/Crafting/**` (station names and sources only)
> - `desktop/Carbon.Desktop.Hud/Codex/CodexCompendiumPage.cs` (the station name only)
> - `desktop/Carbon.Desktop.Abstractions/World/Sources/**`
> - `desktop/Carbon.Desktop.Networking/Session/**` (the arguments of one notice)
> - `server/Carbon.Application/World/Commerce/WanderingTraderService.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/server/Carbon.Host.Tests/**`
> - `docs/economy.md`, `docs/quests.md`

## Context

Read in master at 2cc58615 and confirmed by a second reader. Line numbers have moved since. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **A quest sends the player the wrong way.** `mastery_gem` (26 of 55, cannot be skipped) says "set it in a tier 2 weapon or armour piece"; the first socket comes at tier 3 (`gems.json`, ADR-093 D1). It also names the key `U` by hand. The Vietnamese goal of the second quest says "open the bag to craft", and the bag has no crafting.
- **The crafting window calls the alchemy station "Shrine".** 88 of the 220 recipes use it. The real rule is a built Alchemy Bench or the Shrine Keeper in reach, and since ADR-126 the world has ancient shrines where nobody can craft.
- **26 materials never say where they come from.** `ItemSources` has no entry for amber_sap, arcane_dust, ash_essence, beast_pelt, boar_hide, boar_tusk, bone_dust, bone_shard, chitin_plate, demon_ember, ectoplasm, ember_shard, heartwood, leather, lurker_hide, mana_crystal, moth_dust, rough_gem, salamander_scale, scorpion_venom, silk_thread, slime_core, stone_core, swamp_toxin, wolf_fang and wolf_pelt. All of them drop from monsters. The test counts only items that no recipe makes, and many of these can be exchanged from a rarer one.
- **The wandering trader always leaves "in 5 minutes",** also with 20 seconds left, and whoever comes late hears "has arrived" and "is leaving" in one moment (ADR-089 D3 wants one notice).
- **Vietnamese quest texts and hints use names that exist nowhere else** (heo gai, dơi máu, bình mana, bụi phép, bàn chế tạo, Rừng Cổ, khe nứt, báo bóng, Cuộn Cường Hóa, Cuộn đổi dòng) for things that the item list, the codex and the map call otherwise. The boss bounty reads "Hạ Thủ Lĩnh Thủ Lĩnh Gnoll". The town in the sky has three Vietnamese names, the lower world three.
- **Leather Boots** promise health that they do not give. Three English lines keep the Vietnamese short form "BXH".

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **D1 — The name in the catalogue is the name.** Quest texts, goals, hints, notices and tips use the words of the item, monster, structure, biome and world sections, in both languages. Skyhaven is "Vân Thành" and the Overworld "Hạ Giới" in every Vietnamese line.
2. **D2 — A test keeps it so.** For every quest with a target (item, monster, structure, place, station) the goal contains the target's name in both languages, singular or plural. Every line whose English text names Skyhaven or the Overworld uses the one Vietnamese name. No text names a key by hand where a `{key_…}` placeholder exists. The test finds the lines by itself; exceptions are a short list with a reason beside each.
3. **D3 — Tier 3, the crafting window, the real station.** The three misleading texts are corrected. The station has one name, "Alchemy Bench or Shrine Keeper" / "Bàn Giả Kim hoặc Người Giữ Điện", which the crafting window, the tracker and the codex take from one shared place.
4. **D4 — Every material says where it is found.** `ItemSources` names one to three species for each of the 26. The test asks for every material that a monster drops, and that each species named really drops it (the test may read `loot.json`, the client may not).
5. **D5 — The trader tells the minutes that are left,** as the world boss does, and "less than a minute" below one. Whoever comes in the last five minutes hears only that he is leaving.
6. **D6 — Small ones:** "Hạ {target}", no health on the Leather Boots, "Ranking" and "Rank" instead of "BXH".

## Tasks

1. Tests first, each red on the old data: D2, D4, the trader's notices at 299, 61, 59 and 20 seconds.
2. The corrections. Read every changed Vietnamese sentence once more as a player would: short, natural, no word-for-word translation.
3. `docs/economy.md` and `docs/quests.md` where they describe the rule.

## Constraints

- Both files hold the same keys and the same placeholders in each line.
- Text must fit: the test of 236 measures notices, the windows have their widths.
- Domain-driven design, SOLID, one responsibility per class (ADR-111).
- No wire change: the notice already carries arguments.
- Beside this prompt may run 236, 238, 240: keep your edits in shared files small.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old data, listed in the pull request with its fix.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~Trader"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New names for monsters, items or places other than the two worlds.
- What quests ask and pay.
