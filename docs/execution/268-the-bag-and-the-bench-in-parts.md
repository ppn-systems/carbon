# 268 — The bag and the bench, in parts

> **Type:** refactor
> **Scope:** desktop/hud
> **Depends on:** none (other branches edit `HudOverlayRenderer.cs`, `Scenes/WorldModalInputRouter.cs` and several desktop tests)
> **ADR:** none (ADR-111, ADR-078, ADR-020 and ADR-123 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Inventory/InventoryModalWidget.cs`, `Inventory/InventoryModalLayout.cs`, `Inventory/CreativeCatalog*.cs`, new files in `Inventory/`
> - `desktop/Carbon.Desktop.Hud/Crafting/CraftingModalWidget.cs`, `Crafting/CraftingModalLayout.cs`, `Crafting/CraftList.cs`, new files in `Crafting/`
> - `desktop/Carbon.Desktop.Hud/ItemCells/**` (new files and what the card of a bare item needs)
> - `desktop/Carbon.Desktop.Hud/Windows/InventoryTab.cs`, `Windows/CraftingTab.cs`
> - `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs` (caller edit only)
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/ServerAuthorityTests.cs` (one allowlist entry moves)

## Context

Three windows each work out in every pass what the pass before already knew.

`InventoryModalWidget` (588 lines) has seven hit tests, a skin, geometry, text, two overlay passes and the card. Nearly each computes the layout, asks "is this the bag or a catalogue page" and copies the slots again (the text pass copies twice). The question is asked from two sources: the hit tests read `HudUiState.IsCreativeMode`, the drawing reads `IWorldReadModel.IsLocalPlayerCreative` (the overlay's update copies the one into the other). The four action buttons are written out four times (hit test, skin, text, and `InventoryTab.CollectFocus`). It also holds the figure with its shadow and worn gear, and the outlines of the empty worn slots.

`CreativeCatalogPanel` (484 lines) is the tabs with their icons, the search line, the item grid with its scroll bar, the destroy slot, the carried stack and two kinds of card. "First item = scroll row × columns, stop at the end of the filtered list" stands in the hit test, the skin and the geometry pass; `HoveredRect` repeats the hit tests that have just run. `InventoryTab` computes the creative layout six more times to ask it.

`CraftingModalWidget` (563 lines) is the filters, the order of the list and the chosen recipe (no drawing needed for any of it), the drawing of the rows, the clicks, the focus and the card. The loop over the shown rows stands five times. "A furnace recipe is not made here" (ADR-053) is written in `RankOf`, `CraftableTotal` and `SelectRecipeOf`.

Test hooks and leftovers: three `...RectForTesting` members (one is also called by `HudOverlayRenderer.GetInventorySlotCenter`); members that only pass on another object (`Dialog`, `CarriedSlot`, `Marks`, `SelectedRecipeId`); unused parameters (`searchFont`, `fonts` and `softShadows` of the overlay geometry, layouts computed and not read); the count `CreativeCatalogPanel.DrawGeometry` returns and nobody reads. The card of an item that lies in no slot (full durability) is built the same way in the catalogue and at the bench.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one answer for "what is on the screen".** For the bag, one small value says for a viewport and a state: the layout, whether the bag page or a catalogue page shows, and how many slots that page has. Every hit test, pass, card and focus list reads it; the question has one source. The catalogue's grid likewise says once which entry sits in which cell. The bench's shown rows (index, rect, recipe) are walked in one place.
- **D2, the buttons of the bag are described once**: which exist on a page, where, their words, lit or not, enabled or not. Hit tests, skin, text and focus read that.
- **D3, the parts of the bag**: its cells (state, hover, favourite, outlines of empty worn slots, used count), the figure, the buttons, and in the catalogue the tabs, the grid and the destroy slot; the tip and card at the pointer. Each a class with a name of its subject that draws and hit-tests its own rectangles. The widget keeps the order of the passes. `InventoryQuestion`, `InventoryHeroCard`, `BagGrid` and the two layout classes are already right.
- **D4, the bench is what it lists and how it shows it**: a class without drawing holds tab, ready filter, search, order, chosen recipe and "scroll to it", and answers the jump from an ingredient to its recipe; the category of a tab is a named value, not 1 to 5. Rows and their card are drawn by a second; `CraftRecipePane` stays as it is. The rule for furnace recipes stands once.
- **D5, parts take what they use** (`CreativeCatalogState`, `CharacterMarks`, whether the pointer is held), not `HudUiState` where they need one field, and at most seven constructor parameters. Tests and callers ask the part that knows: the `ForTesting` members, the pass-on members and the unused parameters go.
- **D6, the card of an item in no slot is made in one place**, used by the catalogue and the bench.
- **D7, the keyboard rings the buttons that are drawn, and all of them.** Today `InventoryTab.CollectFocus` adds the potentials, skills and sort buttons on a catalogue page too, where none is drawn: Enter on the potentials target picks up a catalogue item under it, on the sort target it lands in the search box (check both on the old code). And quick stack is drawn on the bag page but never gets focus. With D2: a catalogue page offers the close cross only, the bag page potentials, skills, sort, quick stack, close.
- **D8, nothing else changes**: pixels, draw order within a pass, clicks, wheel, drag, cards, packets sent and stored settings stay as they are.

## Tasks

1. Before the split, on the old code, record both windows and commit it first. Pictures: a hash over the vertices and queued sprites of every pass (`Fakes/BatchContents`, as `StructureQuadRecordTests` records) for two viewport sizes, a survival hero, a creative one on every tab, a scrolled and a searched catalogue, a carried stack of each kind, hover over each kind of thing, an open dialog, and the bench with each tab, the ready filter, a search, no result, each block reason and a pinned recipe. Cards: their content and bounds. Clicks: for a raster of pointer positions, the answer of every hit test, and for the bench what a click sends and leaves chosen. At the end its recorded values are the same; only the calls that reach a part may follow a changed signature.
2. A test for D7 that fails on the old code.
3. D4 with tests of the list without a window (order, filters, stand-in when the chosen recipe is filtered out, scroll to it, jump from an ingredient), each old assertion kept.
4. D1, D2, D3 part by part, then D5 and D6, each commit deleting what it replaces. D7 is a commit of its own after D2; no other commit changes behaviour.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No allocation in an open window's steady frame; `WindowAllocationTests` for these windows stay at zero.
- Words and numbers stay in separate runs where they are today: each font is its own texture.
- `DesktopArchitectureTests` reads `Crafting/CraftingModalWidget.cs` by path: the file stays. The `ItemEnhancementPolicy` entry of `ServerAuthorityTests` follows the call to its new file; no entry is added beside it.
- Do not edit `InventoryHeroCard`, the forge files or `HudUiState`; other branches do.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No class in a file this prompt creates, and neither widget nor the catalogue panel, has more than 250 lines.
- [ ] `git grep -nE "RectForTesting|searchFont" -- desktop/Carbon.Desktop.Hud/Inventory desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs` finds nothing.
- [ ] `git grep -n "CraftingStation.Furnace" -- desktop/Carbon.Desktop.Hud/Crafting` shows the listing rule once; the station's name in `CraftingStationNames` and the source line of `CraftRecipePane` stay.
- [ ] No recorded value of task 1 changed.
- [ ] The test of task 2 passes and fails on the old code.
- [ ] The pull request shows types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The input router's handling of the creative cursor and of dialog answers, `CraftRecipePane`, `CraftPlanner`, the other windows that build the card of a bare item, keyboard focus for catalogue cells and tabs. Faults you find: list them in the pull request, do not repair them.
