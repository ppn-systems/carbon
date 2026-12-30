# 356 — Stations that say what they do

> **Type:** feat
> **Scope:** desktop, resources
> **Depends on:** nothing. Neighbours at work: 353 part 2 renames packets everywhere, 357 changes the placement rule of floors.
> **ADR:** none, unless you change one that says otherwise; then ADR-193
> **Declared paths:**
> - `desktop/**`, `resources/localization/{vi,en}.ini`, `resources/art/**` (icons)
> - `resources/config/structures.json` (only `market_stall`)
> - `engine/Carbon.Economy/Vendor/CraftingVenueRule.cs`, `engine/Carbon.Maps/Building/**` (only what `market_stall` needs)
> - `tests/**`, `tools/screenshots/**`, `tools/ci/test-seconds.json`
> - `docs/{gameplay,world}/**` (lines about stations, repair and the palette)

## Context

The owner played and wrote: many stations seem to do nothing, one does not know what they are built for; the anvil only enhances and does not repair; a button beside the X of the window could switch to repair.

What the code does today (check each statement before you act on it; where the code differs, keep the intent and say so in the pull request):

- The interact key works at the anvil, the furnace, chests and a few world pieces (`InteractionController`). At a workbench, a stove, a campfire, a cooking pot and an alchemy bench it does nothing and no prompt shows: these pieces only unlock recipes in the crafting window (`CraftingVenueRule`), which the player has to open with its own key.
- At the anvil the key opens the forge window (enhance, enchant, gems). Repair is a window of its own on a key nobody is told about (`RepairWindow`, `GameAction.Repair`), and it always asks for `RepairVenue.Station`: beside a master blacksmith it says that no station is near. A workbench repairs too and nothing says so.
- The build palette shows a hint only for a few pieces (`structure.<id>.hint`).
- `market_stall` stands under the stations and has no use at all.

## Decisions

- **D1, the key works at every station.** Within the reach the server uses (`InteractionReach.Station`), the interact key at a workbench, stove, campfire, cooking pot or alchemy bench opens the crafting window on what this station makes: its recipes only, with a visible way back to all of them. The prompt names the act: craft, cook, brew. Which structure serves which station comes from `CraftingVenueRule.StationOf`, not from a second list.
- **D2, one switch between the windows of a station.** Left of the X, in the header of the crafting, forge and repair windows, stand small icon buttons in the game's own pixel art, one for each window the place the player stands at serves, the current one pressed in: anvil and master blacksmith: craft, enhance, repair; workbench: craft, repair. Each has a tooltip with its name and key, is reached by the keyboard and gamepad focus like the X, and keeps the selected item where both windows can show it. One part draws and hit-tests it for all three windows. A place that serves one window shows no switch. It must not cover a title in either language, nor crowd the X (a miss must not close the window).
- **D3, repair finds its place.** The repair key and the switch open repair at the best place in reach: an anvil or workbench in reach that can repair is free of gold and comes first; else a master blacksmith in reach. With both in reach the window lets the player change between them, because only the blacksmith mends the highest gear. With none in reach the window says where one can repair (workbench, anvil, master blacksmith), not only that nothing is near.
- **D4, the palette says what a piece is for.** Every buildable piece that is more than a wall, door or floor has a hint of one short line in both languages: what it makes or does, and for a station what room it makes (workshop, kitchen: read the bonus from the code, do not promise what is not there). A decoration's line comes from its `cosiness`, not from a text for each. A test fails for a buildable station without a hint. The hint shows without scrolling at the smallest supported window and largest text size.
- **D5, the market stall is furniture.** It leaves the stations' tab for the furniture's and counts as a decoration (cosiness 2). Villages keep theirs as they are drawn now. If its category is stored or read by rules in a way that makes this more than small, keep the category and only move it in the palette; say which.
- **D6, no change of rules.** What a station makes, mends and costs stays. No new packet.

## Tasks

1. Show each point of Context in a test or a capture on master.
2. D1 to D5, each with its tests. Guard D1 so that a new crafting station without an interaction fails.
3. Captures of all three windows with the switch, in Vietnamese and English, at the smallest and a usual window size, of the prompt at each station, and of the palette's hint.

## Constraints

- ADR-111: one responsibility per class, at most seven constructor parameters, a partial file is not a split. `InteractionController` and the windows must not grow into more than one job.
- No allocation in a drawn frame. Text through `GameText`, keys through the bindings' placeholders.

## Definition of done

- A new player who builds a workbench, presses the interact key beside it and sees its recipes needs no other key. From an anvil one click leads to repair, and one back.
- Guards and captures of Tasks are there; documents say what is true.

## Verification

- Desktop suite, `tests/Carbon.Architecture.Tests.slnx`, the engine suite if you touch it, the captures looked at, `tools/ci/verify.sh --merge-master` once at the end.

## Out of scope

- New recipes or stations, a shop for players, prices, what a floor may lie under (357).
