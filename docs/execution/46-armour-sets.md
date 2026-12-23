# 46 — Add armour set bonuses

> **Type:** feat
> **Scope:** `items`, `progression`, `desktop`
> **Depends on:** ADR-087 (carbon#331), merged
> **Declared paths:**
> - `engine/Carbon.Items/**`, `engine/Carbon.Progression/**`, `engine/Carbon.Economy/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/**`, `resources/localization/*.ini`
> - `tools/balance-sim/**`, `docs/balance/**`, `docs/progression.md`
> - `tests/**`

## Context

ADR-087 decides the feature; read it first. Members, by item code: `leather_{cap,tunic,greaves,boots}`, `iron_{helmet,chestplate,leggings,boots}`, `crystal_{crown,robe,leggings,treads}`, `wildhide_{hood,jerkin,leggings,boots}`, `chitin_{warhelm,cuirass,greaves,sabatons}`, `stormscale_{circlet,mantle,legguards,striders}`.

## Findings

- Verified: `CharacterStatCalculator.SumGear` sums gear and enchant stats for server, client preview (`CharacterStatsPreview`) and `tools/balance-sim` (`CharacterLoadout`, `CombatModel`).
- Verified: `enchantments.json` is a synced item document (`SyncedItemCatalog`, `ItemRules.ReadShippedDocument`) and the model for `item_sets.json`.
- Suspected: thorns, damage percent and stamina regeneration from enchants are applied outside the calculator (`EnchantStrikeHooks`, the stamina and enchant totals of `PlayerState`). A set bonus must reach each of them.

## Tasks

1. All six sets and both thresholds of ADR-087 D2 take effect on the server and in the client's preview, by the rules of D3 and D6.
2. `item_sets.json` loads, syncs and rejects the bad documents of D5.
3. The tooltip shows the set as D7 says, and the comparison with a worn item counts a bonus gained or lost.
4. The balance simulation wears sets with their bonus.
5. Tests that prove: each bonus reaches the number it names; two and four pieces, and three pieces give only the first; a piece at 0 durability, or worn below its level requirement, does not count where its own stats do not; enhancement does not raise a bonus; D4's armour ceiling for every set, from the shipped config; server and client compute the same stats.

## Constraints

- ADR-087 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a bonus shown in the tooltip that some damage or regeneration path does not apply.
- Wrong result to avoid: allocating or parsing sets when stats are recomputed.
- No packet and no migration.
- Other prompts run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, item and locale files) to the lines that hook it in, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 5 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows, per tier, kill speed and survivability of the simulation before and after, all within 5 %.
- [ ] The balance report has 0 critical violations and no new warning.
- [ ] The PR shows a real client capture of a set tooltip in Vietnamese.
- [ ] `docs/progression.md` describes the feature.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New items, sets for weapons or accessories, and boss-only sets.
