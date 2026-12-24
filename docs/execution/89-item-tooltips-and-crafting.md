# 89 — Explain items and recipes before the player pays

> **Type:** feat
> **Scope:** `desktop/hud`, `resources/config`
> **Depends on:** ADR-115, in this branch; 88, 90 and 92 edit neighbouring files in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/{Crafting,Tooltips}/**`, `desktop/Carbon.Desktop.Hud/Inventory/ItemTooltipBuilder.cs` and the files that show its tooltip in the inventory and character windows
> - `desktop/Carbon.Desktop.Networking/{Configuration,Crafting}/**`, `desktop/Carbon.Desktop.Abstractions/**`, `desktop/Carbon.Desktop/Gameplay/Input/**`
> - `engine/Carbon.Economy/{Config,Vendor}/**`, `engine/Carbon.Maps/Building/StationReach.cs` and new files beside it
> - `server/Carbon.Application/World/Inventory/CraftingVenueQuery.cs`, and where the server loads and lists synced config
> - `resources/config/economy.json`, `resources/config/crafting_fees.json`, `resources/config/README.md`
> - `docs/adr/ADR-115-synced-crafting-fees.md`, `docs/economy.md`, `docs/README.md`
> - `resources/localization/*.ini`
> - `tests/**`, `tools/screenshots/**`, `docs/screenshots/**`

## Context

An audit walked through every existing feature as a player, and a second reader tried to refute each finding. These were left standing. Paths and members are from `master` at `6a1dc9de`. Read ADR-014, ADR-080 and ADR-115 first.

## Findings

- Verified: `CraftingText.Requirement` shows a level that ADR-080 retired; the server ignores it.
- Verified: the window checks ingredients only. Away from the station, or short of the gold fee, the button is lit and the server refuses. The fee is never shown, though it reaches about 14,600 gold.
- Verified: `CraftingText.DetailedStats` says only "max stack" for potions, food and accessories, and the window draws no item tooltip.
- Verified: `ItemTooltipBuilder` prints no stats for accessories, though `items.json` gives them defence, health and mana that `CharacterStatCalculator` applies.
- Verified: 201 recipes sit in a list of 7 rows without a search, and only x1 and x5 can be made.
- Verified: no tooltip compares a piece of gear with the one worn.

## Tasks

1. Remove the level text. Show the station and whether it is in reach, with one rule in `engine/` that the server uses too.
2. ADR-115 holds. Show the fee beside the ingredients and grey the buttons with the reason.
3. The selected recipe and a hovered row show what the item does, from the shared tooltip.
4. Accessory tooltips show their real stats, with the forge multiplier.
5. Gear tooltips show the signed difference to the piece worn, line by line. The cache key covers the compared piece.
6. A name search that treats Vietnamese with and without accents the same, and a quantity up to what materials, room and gold allow, at most 64. The search captures typing as other text fields do.

## Constraints

- The server decides; the client checks first only to explain. Balance numbers, prices, odds and rewards stay as they are.
- Every text in `vi.ini` and `en.ini`, short, stating a fact. New controls look like their siblings, work with mouse and keyboard, and take part in `CollectFocus`.
- No per-frame allocation: no capturing lambda and no string built each frame.
- Look up a feature's ADR before changing how it works. A finding that turns out wrong is reported and not "fixed".
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR shows that every fee is the same number before and after, for all recipes.
- [ ] Tests cover each task, and the PR says which were seen failing without the change.
- [ ] The PR shows real client captures in Vietnamese of what changed on screen, at 1280x720.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Trader, chest and vault windows (prompt 90).
- Recipes, prices and stats.
