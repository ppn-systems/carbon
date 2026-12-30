# 366 — More gems

> **Type:** `feat`
> **Scope:** gem kinds, their effects, art, the gem tab, cutting
> **Depends on:** #830 (353 part 3) on master. Runs beside part 1 of prompt 365, which works on the enhance tab; part 2 of 365 (drilled sockets) comes after this one.
> **ADR:** 198; it amends D2 and D3 of ADR-093 and builds on ADR-100
> **Parts:** one pull request, branch `feat/366-more-gems`
> **Declared paths:** `engine/`, `server/`, `desktop/`, `resources/`, `tools/`, `tests/`, `docs/`, `contracts/Carbon.Contracts.Items/`

## Context

There are five gems with three levels each. The owner wants many more, among them one that raises the power (SM) and one that raises the potential (TN) a player earns, and says that a change of colour is enough for the art.

A gem is a code (`Gem`, kind × 3 + level) and the item id is computed from it (`Gem.FirstItemId`, items 388 to 402). New items cannot follow on, since 403 onward are taken.

## Decisions

- **D1, seven more kinds**, twelve in all, three levels each. Values for levels 1 / 2 / 3, in percent, to start from:

| Gem | Colour | In a weapon | In armour |
| :--- | :--- | :--- | :--- |
| Citrine (Hoàng thạch) | orange | power from kills +3 / 4.5 / 6 | power from kills +1 / 1.5 / 2.5 |
| Aquamarine (Hải ngọc) | cyan | potential from kills +4 / 6 / 8 | potential from kills +1.5 / 2.5 / 3.5 |
| Pearl (Trân châu) | white | gold from kills +3 / 4.5 / 6 | gold from kills +1 / 1.5 / 2.5 |
| Garnet (Thạch lựu) | dark red | bleed chance +1 / 1.5 / 2 | burn ward +2 / 3 / 4 |
| Turquoise (Lam lục thạch) | teal | stamina cost −1 / 1.5 / 2 | move speed +0.3 / 0.5 / 0.7 |
| Jade (Cẩm thạch) | pale green | health regeneration +2 / 3 / 4 | poison ward +2 / 3 / 4 |
| Onyx (Mã não đen) | black | wear of the weapon −3 / 4.5 / 6 | frost ward +2 / 3 / 4 |

  The Vietnamese names must not collide with the ones there (Hoàng ngọc, Lam ngọc, Lục ngọc); find better ones if they are too near.
- **D2, power and potential apart.** A kill pays one amount into both today (`KillPower`, `PowerAwardService.Grant`). The gems raise only what their own wearer gets from kills, power and potential each by its own share, in the party too, after the split. Quests, crafting, harvests and admin grants stay as they are. The rule of the sum stands in the engine. Fractions are not lost: carry the rest or round fairly, and say which.
- **D3, no cap on power, potential and gold.** The owner's decision: players make their gear themselves, so what they gather in it counts whole. Nothing is cut; the only bound is the number of sockets a kit has. Say in the ADR what a kit with one kind in every socket gives. The gems that fight are another matter: the 8 % of ADR-093 D5 for kill speed and survival holds with all twelve kinds (`GemBalanceTests` tries every kind), and there the values of D1 give way. The judged hours of the realms (ADR-186) stay those of a kit without these gems; the pull request also shows the hours with citrine in every socket, as information, not as a limit. The gold sinks still outweigh the gold of a kit full of pearls; if not, lower the pearl and say so.
- **D4, items by data.** `gems.json` names the item of each kind and level; the computed item ids go, and `GemCatalog` answers which gem an item is and which item a gem is. A kind is found by its stable number, so the byte in a socket stays what it is. 0 and 255 are never a gem (part 2 of prompt 365 gives 255 a meaning). A kind missing, doubled or without an item is refused at the load with a message that names it.
- **D5, cutting.** A rough gem cut gives one of the twelve kinds at random. So that twelve kinds do not make a wanted one two and a half times as rare, a cut gives two gems, each rolled for itself; the number stands in `gems.json`. The room is checked for the worst case, never by the roll. Both are named in the notice.
- **D6, art.** All kinds share the shapes of the gems there, recoloured by one palette of the kind, from one source instead of 36 copied drawings if the art tools allow it. Each level is told apart by its cut, each kind by its colour, and never by colour alone: each kind has its own small mark or facet, for players who do not tell colours apart. Look at all 36 at slot size on the slot's background; orange beside yellow, teal beside cyan and green, dark red beside red are the hard pairs.
- **D7, the tab.** Twelve kinds do not fit as columns. Show one row or grid of kinds with how many the bag holds, and the three levels of the chosen kind beside its effect in this very piece. Kinds the bag holds come first or are lit. Keyboard and pad reach them all.
- **D8, told.** The character sheet or the stats card shows the bonus to power, potential and gold when there is one. The number that rises after a kill is the raised one.

## Tasks

1. Read `Gem`, `GemCatalog`, `GemWorkshop`, `CharacterStatCalculator`, `KillPower` and every reader of `Gem.FirstItemId`, `Gem.MaxCode`, `Gem.Kinds` first. Use the next free item ids on master.
2. ADR, rule and data with tests, server, art, window, documents (`docs/gameplay/gem-sockets.md`, the config README, both locale files, the codex if it lists items).

## Constraints

- No allocation when a kill is paid or a stat is read; the sums are made when the gear changes.
- No gem gives lifesteal (ADR-100 D2). Every stat is one that the game already applies, but for power, potential and gold.
- The client is told values, never drop chances it is not told today.

## Definition of done

- [ ] Every kind has a test that its effect reaches the place where it counts, in a weapon and in armour.
- [ ] The 8 % of D3 holds in tests, and a test holds that power, potential and gold of a full kit are not cut; the table of the simulation before and after stands in the pull request.
- [ ] A wrong `gems.json` is refused with a clear reason.
- [ ] Captures of the 36 gems and of the tab in both languages.

## Verification

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Drilling sockets and pressing many times (prompt 365), more levels, more sockets, set bonuses of gems, new places where rough gems drop.
