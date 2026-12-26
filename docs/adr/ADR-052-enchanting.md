# ADR-052: Enchanting — Scroll + Gold, One Random Line per Use, Budget-Capped

- **Date**: 2026-12-01
- **Status**: Accepted
- **Amends**: [ADR-039](ADR-039-no-save-compatibility-before-release.md) (`WireProtocol.Version = 14`)
- **Related**: [ADR-024](ADR-024-forge-enhancement-outcomes.md) (Forge +N), [ADR-026](ADR-026-server-secret-gameplay-entropy.md) (secret roll keys), [ADR-028](ADR-028-material-repair-per-item.md) (repair)
- **Scope**: `contracts/`, `engine/Carbon.Items`, `engine/Carbon.Economy`, `server/`, `desktop/`, `resources/`, `tests/`

## Context

Players asked for per-item enchantments on weapons, armour and tools, but "not OP". Experience is scarce in Carbon,
so an XP-priced table would compete with levelling. The only per-item progression so far is Forge enhancement +0..+10
(ADR-024), a flat stat multiplier. `ItemSlot` had nowhere to store per-item affixes.

## Decision

- **D1 — Price: scroll + gold, no XP.** Each use of the Enchanting panel spends one **Enchanting Scroll** and gold and
  adds **exactly one** random line with a random rank. Scroll grades set the tiers they reach and the rank odds:
  Minor (tier ≤ 3; I 60 / II 30 / III 10), Greater (tier ≤ 5; I 25 / II 40 / III 25 / IV 10), Ancient (any tier;
  II 20 / III 40 / IV 30 / V 10). Rank V only comes from an Ancient scroll. A **Cleansing Scroll** removes one chosen
  line (refunds nothing) and a **Reroll Scroll** re-rolls one chosen line's rank (I 30 / II 35 / III 25 / IV 10).
- **D2 — Gold curve: a long-term grind.** `gold = baseGoldByTier[tier] x 2.8^(enchants ever applied to the item)`,
  the growth capped at x200, over six tiers (tier 6 reserved). A cleanse or reroll pays the item's current grown cost.
  The counter never goes down (a cleanse keeps it), so cleanse-and-retry loops keep getting dearer: a steady gold sink
  alongside the forge (`CurrencyReason.Enchanting`). Bases are derived from the real faucet (expected gold per normal
  kill at each tier's required level x 120 kills/h) so the first enchant costs about 1–2 h of farming at that tier, a
  full item 20–40 h (17 h for tier 1, which leaves no base fitting both bounds) and perfecting one 100+ h
  (`Enchant_CostCurve_MeetsGrindTargets`; table in `docs/gameplay/enchanting.md`). Greater scrolls come only from bosses and
  level-30 alchemy with rare materials; Ancient only from bosses and level-50 alchemy; neither is ever sold, and the
  Scroll Merchant stocks Minor and Cleansing scrolls one at a time.
- **D3 — Data, fail-fast.** `resources/config/enchantments.json` holds the line caps (3, or 4 from item tier 4;
  data-only so a patch can raise them), the per-item category budgets (offense 15, defense 15, utility 25 percent
  points), the scrolls, the cost curve, the monster families of the bane enchants and the pool. Every enchant has an
  original lower_snake id, a stable `numericId` (1..255, never reused), a category, the item kinds and slots it fits, a
  `minItemTier`, 1–5 rising per-rank values, a `budgetScale` (budget points per unit of value) and symmetric
  `incompatibleWith` links. `EnchantmentCatalog` rejects anything inconsistent at load; the server also checks the
  family monster ids and that `bleeding` exists.
- **D4 — Roll (server only, ADR-026).** `Enchanter.TryApply` checks the item kind, the scroll against the item tier,
  the line cap, a non-empty pool, the scroll in the bag and the gold **before** spending anything; then it takes the
  gold and the scroll once and rolls on `GameplayDomain.Enchant`. The pool holds the enchants that fit the item, are
  not on it, conflict with no line and whose rank I fits the category's remaining budget; one is drawn by weight and
  its rolled rank is lowered to its max rank and to the highest rank the budget still allows. A refusal spends nothing.
- **D5 — Balance.** Budgets bound the enchant axis: every budget-legal line set, counting every conditional line as
  active at once, stays under +25% offense (worst case Beast Bane V + Executioner V = x1.24; best sustained x1.13) and
  keeps tier N below an unenchanted +0 tier N+2 weapon. Percent effects are small by design (lifesteal <= 3%, reflect
  <= 5%, move speed <= 4%, extra drop <= 15%, durability loss -40% at most); summed over every worn piece, wards cap at
  -60% duration and Second Wind at +30% regen. Level-scaled lines (Hale Heart, Arcane Lining) carry a `budgetScale`
  that prices their real value. Gear has no level requirement (docs/progression.md), so every worn piece gives its bonus (amended 2026-12-25, prompt
  #175). This bounds
  only the enchant axis; Forge +10 (x2.2) is the main power curve.
- **D6 — A separate axis from Forge +N.** Enchant lines never multiply the forge multiplier into a bigger flat number:
  only Keen Edge touches damage directly (+2..6%); every other line is utility or a conditional effect. Forge +N stays
  the main power curve.
- **D7 — Effects only through existing systems.** The summed lines of what a player wields and wears are an unmanaged
  `EnchantProfile`, recomputed with the derived stats. Hooks: weapon damage and harvest power
  (`ToolUsagePolicy`), crit / attack speed / move speed / armor / health / mana (`CharacterStatCalculator`), durability
  loss (`DurabilityWear`), bane / executioner / lifesteal / mana on hit / bleed proc on basic weapon hits
  (`CombatService` → `EnchantStrikeHooks`), reflect (player damage path; never kills), status ward durations
  (`StatusEffectService.OnMonsterHit`), stamina regen and swing cost (`StaminaService`), extra drop and Arcane Dust find
  (`PropHarvestService`), and a once-a-minute self repair. The owner's examples `featherstep` (no jump stamina exists)
  and `steadfast` (players are never knocked back) and a splash `cleave` (melee already hits an arc) had no system to
  hook and were left out. The client stat preview calls the same engine code.

## Wire & Persistence

- **D8 — Storage.** `ItemSlot.Enchantments` is an unmanaged `ItemEnchantments(ulong PackedLines, byte AppliedCount)`:
  up to 4 × (enchant id, rank) and the enchant counter, 9 bytes, no heap. An enchanted item never stacks.
- **D9 — Wire (`WireProtocol.Version = 14`).** `InventorySlotItem` and `InventorySlotChanged` add `EnchantLines`
  (`ulong`) and `EnchantCount`; `EntitySpawn` and `EntityEquipmentChanged` add `WeaponEnchantLines` (line count of the
  held weapon or dropped item, for the glint). New `EnchantItemRequest` (`0x40B8`, C2S: slot, expected item, action,
  scroll, line) and `EnchantItemResult` (`0x40B9`, S2C: status, `EnchantError`, slot, action, line, enchant id, rank).
  The request carries no price and never chooses an outcome. The handler queues `WorldCommandKind.EnchantItem` (ADR-017).
- **D10 — Persistence.** The inventory blob moves to format v4 (36-byte entries: the v3 entry plus the 9 enchant
  bytes). v3 blobs still load (no lines), so pre-enchanting saves keep their bags; the SQLite schema is unchanged.

## Client

- **D11 — Enchant tab of the forge window**, not a new Enchanting Table placeable: it reuses the forge reach check, the
  gear list, the art and the input routing, so no new structure, recipe, art or placement rule. The tab is visual, with
  no explanatory sentences in the panel or the HUD: item slot, scroll slot (icon + count), the item's lines (name and
  rank), line pips (filled / empty / locked), the gold cost as a coin + number, a scroll picker (icon + count), a confirm
  button, a pixel rune result effect with the new line's name floating up, and a shake with red sparks on a refusal.
  Each line shows its effect beside its name, and why the button is off stands above the button (amended by prompt
  177: a tip nobody opens explained neither). Tier, budgets, how many enchants can still roll and the cleanse/reroll
  price appear in hover tips.
  Tooltips list lines as `Keen Edge III (+6% damage)`; enchanted items get a crisp pixel glint in slots, on loot drops
  and at the held weapon's tip (corner ticks at Low quality, twinkling stars from Medium, a sheen at High).

## Alternatives Rejected

- **XP-cost enchanting table** — competes with scarce levelling XP and favours grinders.
- **Choose-your-enchant** — removes the roll that makes scrolls a repeatable sink and invites a single best build.
- **Uncapped stacking** — four damage lines on a +10 weapon would dwarf the next tier; budgets cap it in data.

## Consequences

- Wire 14: clients and servers before ADR-052 refuse each other at login (ADR-039). The smelting furnace
  ([ADR-053](ADR-053-smelting-furnace.md)) merged first and took wire 13, so enchanting takes 14. Opcodes
  `0x40B8–0x40BF`, item ids 259–264 and recipe ids 85–90 sit after the furnace's `0x40B0–0x40B7`, 247–258 and 77–84.
- New items: `arcane_dust` (259), `enchant_scroll_minor` (260), `enchant_scroll_greater` (261),
  `enchant_scroll_ancient` (262), `cleansing_scroll` (263), `reroll_scroll` (264), with alchemy recipes, elite and boss
  drops and limited Scroll Merchant stock.
- Tuning lives in `enchantments.json`; `EnchanterTests` pins the caps, rank odds, budgets, cost curve and the
  tier N vs N+2 bound. See [`docs/gameplay/enchanting.md`](../gameplay/enchanting.md).
