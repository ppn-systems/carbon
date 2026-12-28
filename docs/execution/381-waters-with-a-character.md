# 381 — Waters with a character

> **Type:** feat
> **Scope:** fishing: weight, bait, rubbish and fish of each land
> **Depends on:** 380 merged
> **ADR:** 208, amends ADR-083, ADR-196 and ADR-207. The owner approved these decisions on 2026-12-28, so its status is Accepted
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `tests/**`
> - `tools/balance-sim/**`
> - `tools/screenshots/**`
> - `tools/worldgen-preview/**`
> - `tools/ci/test-seconds.json`
> - `docs/adr/**`
> - `docs/world/**`
> - `docs/gameplay/**`
> - `docs/technical/**`
> - `docs/balance/**`
> - `docs/art/**`
> - `docs/screenshots/**`
> - `docs/README.md`
> - `docs/archive/**`
> - `docs/execution/**`

## Context

After 380 a fish fights. This gives each catch a weight in kilograms, each land fish of its own, rubbish on the hook, and bait. The owner's rule: the heavier the fish, the dearer and the harder.

## Findings

- Verified: `FishSpec` filters by depth tier, hour, biome under the fisher and rod. Of 17 species only `sun_bass` and `gilded_koi` belong to certain lands.
- Verified: `FishingTable.Compile` demands that every tier has something for the worst rod at every hour in every biome.
- Verified: fish stack to 99. A weight on the item would end stacking and touch every bag, chest, trade and mail.
- Verified: the codex already saves discoveries per character (`PlayerCodexState`, `CodexBinaryCodec`, `SqlCodexStore`).
- Verified: no fishing bait exists. `taming_bait` (426) is for pets and must never go on a hook.
- Verified: every new item needs art, a name, a source, and for food an entry in `food.json`; tests hold this.

## Decisions

- **D1, weight.** Each species has a least and a greatest weight in `fishing.json`. The server rolls it at the strike; light ones are common, giants rare. It travels in grams and is shown as kilograms with one decimal (grams below 1 kg).
- **D2, it is not on the item.** The weight says how many pieces the catch gives: small and common 1, large 2, giant 3. So a heavy fish is worth more, fish still stack, and no save of a bag changes.
- **D3, heavier is harder.** Weight adds to the difficulty of ADR-207, strongly for a giant.
- **D4, the plate.** The catch plate shows name, weight, class, "perfect" and "new record". Onlookers see the fish held up larger for a large one. A perfect contest raises the class by one, at most to giant.
- **D5, records.** The heaviest of each species is kept per character with the codex and shown on the fish's codex entry.
- **D6, fish of the lands.** Twelve new species, items 533 to 544: `reef_snapper` (beach), `meadow_carp` (plains), `petal_loach` (blossom woods), `mossback_trout` (ancient forest), `mire_catfish` (swamp), `canopy_arowana` (jungle), `oasis_tilapia` (desert), `clay_sturgeon` (mesa), `golden_mudskipper` (savanna), `ice_smelt` (tundra), `snow_char` (peaks), `ash_lungfish` (ashland). Each bites only in its land, in a tier a fisher on foot there reaches, spread over rods and hours. `frost_salmon` belongs to tundra and peaks, `magma_bream` to ashland, if the gold tests still hold; otherwise say so in the ADR and leave them.
- **D7, rubbish.** Five items, 545 to 549: `old_boot`, `sodden_branch`, `broken_bottle`, `rusty_can`, `torn_net`. More common near the shore and with a poor rod (about 18 %), rare in the deep (about 3 %). Rubbish does not fight, gives no fishing deed, no map and no record, and wears the rod as usual. Each is worth next to nothing, and the workbench turns it into a little of a plain material.
- **D8, bait.** Four items, 550 to 553, made in batches: `worm_bait` (wait about a third shorter), `shrimp_bait` (rare fish likelier, wait a little shorter), `heavy_bait` (heavier fish), `steady_bait` (larger zone). Fishing without bait works as before. One is used up by each bite, none by a cancelled cast. The rod takes the first bait in the bag, hotbar first, and the client shows beside the float which one is on and how many are left.
- **D9, gold.** Weight, rubbish, bait and its cost all enter `FishingRewardModel`. The limits of 18 % and 50 % stay, with the best bait and in rain.
- **Recipes** 274 to 290 are reserved. New fish get dishes by the rule of ADR-083 D5.

## Constraints

- By the owner's word of 2026-12-28: no compatibility with earlier builds, saves, databases or configs, and no version number rises (`WireProtocol.Version`, `GeneratorVersion`, the chunk delta format, the schema version, a config's `version`). Write no reader, migration or fallback for old data. If a test demands a higher number, that is a blocker issue, not a reason to raise it.
- Name no other game anywhere: code, comments, documents, ADR, commits, PR, issues. The owner asked for this.
- Declared paths are wide because the feature crosses every layer. Touch only what the decisions need.
- Texts in `en.ini` and `vi.ini`, both natural to a player.
- Odds, weights and the bait's numbers are server-only and reach no client.
- Wrong result 1: bait taken at the cast. A player who is hit loses it for nothing.
- Wrong result 2: rubbish counted as a fish by quest, achievement or treasure map.
- Wrong result 3: the weight known to the client before the landing.
- Wrong result 4: a full bag that takes one piece of a giant and loses two. All pieces go to the bag or the feet.

## Definition of done

- [ ] ADR-208 is written and linked; `docs/world/fishing.md` tells weight, bait, rubbish and the lands.
- [ ] A test shows that each of the twelve lands has a fish of its own that a fisher there can catch.
- [ ] Tests for the pieces of each class, the perfect step, a full bag with a giant, a record beaten, not beaten and kept after a restart.
- [ ] Tests for bait: used by a bite, kept by a cancelled cast, the first of the bag, none left, pet bait refused.
- [ ] Tests that rubbish starts no contest and counts nowhere.
- [ ] `FishingTableTests` and the balance report hold; `docs/balance/` regenerated.
- [ ] Captures of the plate for a small, a giant and a record fish, of the bait sign, and of every new item's art.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Rod attachments, a fishing level, contests between players, a server-wide record list.
- Who sells bait: the angler of 382.
