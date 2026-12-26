# 102 — Stop windows and HUD cards from hiding numbers, overlapping or acting on the wrong item

> **Type:** fix
> **Scope:** `client/hud`
> **Depends on:** 89, 90 and 93
> **Declared paths:**
> - `desktop/**`, `tests/desktop/**`
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `docs/art/hud-ui.md`, `docs/screenshots/**`, `tools/screenshots/**`

## Context

An audit measured texts with the shipped fonts and compared the rectangles of HUD cards; a second reader confirmed each finding. Widths are in canvas units. Prompts 97 (toasts, right column), 98 (item cards, confirmations) and 101 (menus, reconnect) edit `desktop/` at the same time: keep edits narrow in files they own.

## Findings

1. Verified: the price of an Agility or Critical upgrade is cut off, in the row of `CharacterSheetModalWidget` and on the buttons of `AttributeUpgradePopupWidget`, in both languages. One click pays: the largest button spends 10,645,000 potential without showing the number.
2. Verified: in Vietnamese the time left in `AuctionModalWidget` ("47 giờ 59 phút") is printed over prices from 50.000 up. The listing fee leaves the window from 1.000 up, in English at larger fees.
3. Verified: in `CodexAchievementsPage` the progress line of an earned achievement runs under the title button.
4. Verified: `GuildWarWidget`, `MonsterTargetWidget` and `BossHealthBarWidget` are all drawn at the top centre and cover each other for minutes. `PetFrameWidget` lies on `PartyFrameWidget` when three players are targeted. The navigation banner lies on the mail envelope when the minimap is off, and on the end of the boss bar at 1280x720.
5. Verified: the achievement, level-up and world event banners run out, and the queue empties, while a window hides them.
6. Verified: when the chosen item leaves its slot, `ForgeAnvilModalWidget` picks the first worn piece. The same button then takes a gem out of it for gold, or upgrades it, which can destroy it.
7. Verified: `PlayerTradeInteraction` builds each new offer from the last answer of the server, so a second quick click drops the first item.
8. Verified: `FestivalShopWidget` shows the answer of the last exchange each time it opens.
9. Verified: `tool.blade_on_stone` and `tool.sword_on_wood` name the keys [1] and [2], which need not hold those tools.

Added by the coordinator while the prompt ran:

10. `ForgeAnvilModalWidget.ResolveProtection` returns 0 when the picked protection scroll has run out, so the next press of Forge goes out unprotected and can destroy the item.
11. The outcome bar, the four chances and the risk line come from the unprotected `EnhancementStep`, also when a scroll is picked.
12. `CraftingModalWidget` shows the fee and the ingredient needs of one craft, while a batch takes them once per craft.
13. `EnchantingPanel._selectedLine` survives a change of the selected item, so a cleanse or reroll hits a line of an item the player never picked.
14. For mounts, boats, fishing rods and the watering can the forge prints a stat gain that no code applies; only the maximum durability grows.

## Tasks

1. A price, fee, amount or time is never cut or printed over, in either language, at the largest value the game allows. Where space is short, the words give way, not the number.
2. A test measures with the shipped fonts every line that shows a price or fee and has a fixed width, in both languages. Fix what else it finds.
3. No two HUD cards overlap in any combination that can appear together, at 1280x720 and larger. One test holds the combinations.
4. A banner waits behind an open window and has its full time afterwards.
5. The forge acts only on an item the player picked and that is still in its slot. After it is gone nothing is chosen until the player picks again; a fresh opening may still suggest one.
6. Quick clicks in a player trade add up.
7. Fix findings 8 and 9.
8. Fix findings 10 to 14, each with a test that fails without its change:
   - While the picked scroll applies and none is carried, the choice stays, the Forge button is off and says why (`forge.no_scroll`), and nothing is sent until the player picks "no scroll" or gets one.
   - With a picked scroll that applies and is carried, the bar, chances and risk line show what the server will roll, by the same rule as `EnhancementTable.Roll`, from one shared home. A small public member in `engine/Carbon.Items` or `engine/Carbon.Economy` and its test are approved.
   - Crafting fee and ingredient needs are multiplied by the quantity and coloured by what the player has.
   - No enchantment line is chosen after the gear slot, the item in it or the window changes.
   - For the durability-only items show maximum durability now -> next. They stay in the forge.

## Constraints

- No wire, server or config change, and no new look: move and measure, do not restyle.
- The frame allocates nothing new in steady state.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each task has a test that fails without its change; the PR lists them.
- [ ] Captures in Vietnamese, before and after: the attribute popup, the auction list, and the war card with a target and a boss.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Toasts and the cards of the right column: prompt 97.
- Asking before an upgrade is bought.
