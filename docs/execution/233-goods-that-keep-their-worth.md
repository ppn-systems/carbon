# 233 — Goods that keep their worth

> **Type:** fix
> **Scope:** engine
> **Depends on:** 220 (landed)
> **ADR:** none (ADR-123 D4 has the rule for plain goods, ADR-033 the costs of a swing, ADR-020 D4 the accessories)
> **Declared paths:**
> - `engine/Carbon.Items/**`
> - `engine/Carbon.Economy/Vendor/**`
> - `engine/Carbon.Maps/Building/Storage/StoredItemSlot.cs`
> - `server/Carbon.Application/World/Storage/NearbyChests.cs`
> - `desktop/Carbon.Desktop.Networking/Player/InventorySession.cs`
> - `resources/config/items.json`, `resources/config/stamina.json`, `resources/config/enchantments.json`
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `tests/engine/**`, `tests/server/Carbon.Host.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**`, `tests/tools/Carbon.BalanceSim.Tests/**`
> - `docs/economy.md`, `docs/enchanting.md`, `docs/balance/**`

## Context

Read in master at 2cc58615 and confirmed by a second reader. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **A craft can eat an enchanted piece.** Recipe 161 (soul lantern) takes an iron lantern, the only ingredient of any recipe that is gear. `InventoryDraft.Count` and `Remove`, `PlayerInventoryLayout.CountItem` and `InventorySession` leave out pieces with a forge level only. An enchanted or socketed lantern that lies first in the bag is used up although a plain one lies behind it. For chests ADR-123 D4 already says that only plain goods are taken, and `NearbyChests.IsPlain` checks it. The same rule stands in four places and differs in one.
- **Two accessories do nothing.** `blood_amulet` (184, tier 4) and `slime_ring` (185, tier 2) have a price, a recipe and a place in village chests, but no defence, health, mana or light. Every other accessory has at least one.
- **About one roll in six on an accessory is dead.** `tempered_frame` (less durability loss) and `renewal_weave` (repairs itself) fit "any" item, and `EnchantmentCatalog.FitsItem` does not look at durability. All 19 accessories have `maxDurability` 0, so the wear code and the self repair code stop at once. From tier 2 on that is 110 of a weight of 640.
- **The strongest gear is the cheapest to swing.** `itemSwingCosts` in `stamina.json` rises with the strength up to `ember_blade` 9, `crystal_pickaxe` 7 and `crystal_bow` 5. Eleven later pieces are missing and fall back to 5 (melee, tool) or 4 (bow): a legendary greatsword costs what a copper sword costs.
- **An achievement counts something else than it says.** `counter.harvested` reads "Harvests" / "Lần thu hoạch", but the counter rises for trees, rocks and bushes and never for crops, while the quest kind with the same name counts only crops.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **D1 — Plain goods are one rule.** A slot is plain when it has no forge level, no enchantment, no gem and no identity of its own. The rule is a property of the slot types in the engine, and every place that counts or takes ingredients, fees or goods "by item" asks it: the draft, the counting for the client, the split between bag and storage, the chests. The chests keep their further condition for things that wear. The order of the slots no longer matters: plain pieces are used, others never.
2. **D2 — The two accessories get values.** `slime_ring`: `armorDefense` 2, `bonusHealth` 14. `blood_amulet`: `bonusHealth` 44. By the measure of `docs/economy.md` (defence × 2 + health ÷ 2 + mana ÷ 2) that is 11 of 12 and 22 of 24 of the best crafted piece of their tier. Prices and recipes stay.
3. **D3 — No accessory without an effect.** A test over the shipped `items.json` asks that every accessory has a value that somebody feels (defence, health, mana or light).
4. **D4 — An enchantment only where it can work.** `FitsItem` refuses the two durability effects on an item without durability; that is one place, so the roll, the reroll, the enchanting window and the balance tool agree. The words "any item" in the texts and in `docs/enchanting.md` become "anything that wears out" for these two. A test walks every enchantment and every item it fits and asks that the effect can do something on that item; write it so that a new effect kind cannot be forgotten (an exhaustive switch).
5. **D5 — Costs rise with the strength.** `chitin_war_axe`, `warden_grave_axe`, `emberite_saber` 10; `tempest_cleaver`, `overlord_bloodblade`, `starfall_greatsword` 11; `silverthorn_pickaxe` 8, `emberite_pickaxe` 8.5; `heartwood_longbow` 5.5; `stormcaller_bow`, `roc_galeforce_bow` 6. A test over the shipped config asks that within one kind (melee, axe, pickaxe, bow) no item of a higher tier costs less than one of a lower tier, defaults included, so new gear cannot be forgotten.
6. **D6 — The counter says what it counts:** "Trees, rocks and plants gathered: {count}/{goal}" / "Cây, đá và bụi đã khai thác: {count}/{goal}". What is counted stays.
7. **D7 — The balance report is written anew** with the shipped config. It must stay without a critical violation; if a value of D2 or D5 breaks a target, change the value by the smallest step that keeps D3 and D5 and say so.

## Tasks

1. Tests first, each red on the old code: a craft with an enchanted, a socketed and a plain lantern in the bag (each order), the same for the counting on the client and for bag plus chests; D3, D4 and D5 over the shipped config.
2. The changes above.
3. `docs/economy.md` (accessory table and the text around it), `docs/enchanting.md`, `docs/balance/**` from the tool.

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111). The rule for plain goods lives in the engine beside the slot types; the server and the client ask it.
- Nothing allocates on the tick; `Count` and `Remove` stay loops over the slots.
- No wire change, no schema change, no compatibility with old saves: a dead line on an old accessory stays as it is.
- Beside this prompt may run 164 part 2 (server fields and forwards), 175 (`EnchantmentCatalog.GetMaxItemTier` in the same file), 226 to 232: keep your edits in shared files small.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, listed in the pull request with its fix.
- `git grep -n "UpgradeLevel == 0\|UpgradeLevel != 0" -- engine server desktop` shows the rule only in the slot types and where a forge level itself is meant.
- The balance report is regenerated and has no critical violation; its changes are named in the pull request.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/engine/Carbon.Items.Tests -c Release
dotnet test tests/engine/Carbon.Economy.Tests -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The repair near a town, claims on loot, the recall scroll (prompt 238).
- Other texts and names (prompt 237).
- New accessories, new enchantments, new costs for staffs, hammers and rods.
