# 349 — Figures in pixels on the glass, and a bag with a lean head

> **Type:** feat
> **Scope:** desktop, graphics (only what the pixel layer needs), resources/localization, resources/art (glyphs only if they live there), docs/art
> **Depends on:** 317 (merged)
> **ADR:** ADR-188, "Figures and icons of the interface are drawn on the art-pixel grid" (you write it, first commit; it extends ADR-051)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Ui/**`, `desktop/Carbon.Desktop.VectorArt/**` (only the calls a figure or icon goes through), `graphics/**` (only what the layer needs)
> - `desktop/Carbon.Desktop.Hud/{PlayerFrame,Inventory,Character,Pets,Quests,Codex,Targeting,ItemCells,StatusEffects,Minimap,Chat}/**`, `desktop/Carbon.Desktop.Hud/HudFramePainter.cs`, `desktop/Carbon.Desktop.Hud/HudResourceSet.cs`; in other windows only the call that draws a figure or an icon
> - `desktop/Carbon.Desktop/Menu/Backdrop/**`
> - `desktop/Carbon.Desktop.Abstractions/Localization/NumberText.cs`
> - `resources/localization/{en,vi}.ini`, `tests/desktop/**`, `tests/graphics/**`, `tools/screenshots/**`
> - `docs/adr/ADR-188-*.md`, `docs/adr/README.md`, `docs/art/{look,hud-ui,menu-ui}.md`, `docs/screenshots/349-figures-in-pixels/**`

## Context

The owner looked at the hero plate and the bag and said: the portrait and the figure are not pixel art; the power needs no "/ 10K" and is to be written as exactly as the room allows; the bag's buttons Potential and Skills belong in the title row beside Quick stack and Sort, best as own-drawn signs without words; the potential is to stand under the power; and "in [O], [E] and so on, everything must be pixel art".

The world is pixel art because it is drawn into a low-resolution target and scaled up with nearest sampling (ADR-051). The interface is drawn at full resolution, so the same `VectorRigRenderer` and `GearIcon` calls leave smooth slanted edges there. Rule 1 of `docs/art/look.md` already says that figures and items are square art pixels, and the smooth layer is panels and text. These calls break it today:

- rigs: `PlayerFrameWidget`, `HeroFigure`, `SheetHeroCard`, `CreatureFigure` (codex, atlas), `PetFrameWidget`, `PetWindowWidget`, `QuestLetter`, `BossHealthBarWidget`, `MonsterTargetWidget`; in the menus `CharacterStagePreview` and `CampFigures`, `CampScenery`;
- items: `GearIcon.Draw` in `ItemCell`, `ItemRow`, `ItemCardPainter`, `ThingStage`, `DragGhost`, `CatalogTabs`, `PinnedTrackerWidget`, `EnhanceFootView`; `VectorRigRenderer.DrawItemIcon` in `ChatInputBox`, `MinimapIconPainter`, `StatusEffectIconPainter`.

Search for more (structures in the build palette and its cards, props, NPC and trader heads, skill icons, the lucky wheel's prizes) and list all of them in the pull request, each done or with its reason.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

### Pixels

- **D1. One way for all.** One type owns "a figure or icon on the art-pixel grid of the interface". No widget rounds, scales or caches on its own. Preferred: the figure layer of a pass is drawn into a transparent low-resolution target (`RenderTarget2D`, nearest) and laid over the skin before the text, one switch of target a layer. The other way is small cached cells in an atlas, drawn again only when what they show changes. Try the first; choose by looks, frame time and draw calls, and write the reason in ADR-188. An existing frame, gauge or line of a widget is panel, not figure: it stays sharp and out of the target.
- **D2. The size of an art pixel** is a whole number of screen pixels, the same for everything in one window. It follows the world's (`PixelArtPolicy`), so the hero in the bag looks made of the same squares as the hero in the world, but it never becomes so coarse that a face or an item cannot be told: at the smallest places (portrait of 40 units, icons of 18 to 24 units) a finer whole number is right. Find the values by pictures at 1280 x 720, 1920 x 1080 and 2560 x 1440 and at UI scale 1 and 2; write them as one table.
- **D3. Clean edges.** The outline of a figure stays closed and one art pixel wide (`MinLineThickness` of the layer); transparent edges carry no dark or light fringe (premultiplied alpha); a figure stands on the grid and does not swim while it breathes. Auras, sheens and the arrival of a thing on its stage move on the same grid.
- **D4. It follows the setting.** With Pixel Art off in the options, or on the Low preset, the interface draws as it does today. The two layers of the look (pixel world, smooth glass) stay: text, panels and gauges do not become pixels.
- **D5. Cost.** 0 bytes a frame in steady state, `smoke_fight` within its budgets, at most two more draw calls a layer. Measure p50 before and after in the bag, the bestiary of the codex and the hotbar alone.
- **D6. The rule stays kept.** A guard in the architecture or desktop tests fails when a file of the interface draws a rig or an item outside D1's type.

### The hero plate

- **D7. Power without the next realm.** "SM 12.345.678", grouped digits, whole, as long as it fits; the longest exact form that fits, else the compact one ("SM 12,3M"). The room is measured, never guessed: the name keeps at least its first eight letters, the realm its line. One pure rule chooses the text from value, room and font, is built again only when one of them changes, and serves the bag and the sheet too. The gauge stays; how much is missing to the next realm is said on the character sheet and in the tip of the gauge.
- **D8. The portrait** may grow to fill the plate's height if the pixels are better for it. Its realm frame and the red wash stay.

### The bag

- **D9. The title row holds everything one presses.** Four square signs beside the cross, all 28 to 32 units, in this order: Potential, Skills, a thin gap, Quick stack, Sort, a gap, cross. No words. Each sign is drawn in cells as a `UiPixelGlyph` and told apart by its silhouette alone: a flame (Potential, the sign that is there), an open book (Skills), an arrow into a chest (Quick stack), bars of falling length with an arrow (Sort). Show each at double size to yourself; if one is not clear without its name, draw it again.
- **D10. A sign says its name.** Pointer or keyboard focus on it opens a small tip: name, one line on what it does, the key if there is one. Potential to spend and a running training are a small lit dot on the sign plus a line in the tip, not a colour alone. A sign that cannot be used says why. Tab order is the reading order of the row.
- **D11. The card uses the freed room.** From the top: name; "SM" with the power by D7's rule; under it "TN" with the potential by the same rule; gold and diamonds; then six rows: health, attack, armour, magic resistance, critical, dodge, with the words and writers of `SheetValues` and its tips where a row can carry one. TN is lit when there is something to spend. No second list of stats, no number computed twice.
- **D12. The figure** gets the better share of its card: as large as the well allows with weapon and hat inside it.
- **D13. Creative page and small screens.** The row fits the bag at 1280 x 720 in both languages and the creative page as today.

## Tasks

1. Capture before: the hero plate, `inventory` pages, character sheet, codex bestiary and atlas, pets, quest letter, boss bar, target frame, chat input, minimap, build palette, trader, chest, forge, crafting, skills, character creation and title camp. Use the scenarios there are; add one only for what none shows.
2. ADR-188 and the layer (D1 to D4), then every call moves to it, and the guard (D6).
3. The power's rule (D7), hero plate and sheet.
4. The bag (D9 to D13); the old buttons' words, rectangles and tests go.
5. `docs/art/look.md` (rule 1 now true for the interface), `hud-ui.md`, `menu-ui.md`.
6. Capture after; look at every picture at full size and at 200 %. Improve until the figures look drawn, not merely coarse.

## Constraints

- Since #764 the documents are sorted by subject; pictures for the review are committed under `docs/screenshots/349-figures-in-pixels/`, linked by commit in the pull request and deleted in the last commit after the review.
- Domain-driven design, one responsibility a class, constructors of at most seven parameters (ADR-111). `HudFramePainter` does not grow a second duty. No compatibility with older versions.
- Neighbours: 324 part 2 and 3 (forge, crafting, skills windows: touch only the drawing call there), 325 (world effects), 329 (menus), 334 later. Whoever comes second merges.
- Zero warnings; a closure in a method that runs every frame breaks the budget of 10 bytes a frame.
- Push at least every half hour with `[skip ci]`; without it only once at the end.

## Definition of done

- Every figure and item the interface draws goes through one type, the guard proves it, and the pictures show square pixels with closed outlines at the three window sizes.
- Tests: the text rule (exact, exact but tight, compact, changed font or room, both languages), what a sign's tip says in each state, focus order, layer off with Pixel Art off and on Low, 0 bytes a frame.
- Each new test fails without its change.

## Verification

`dotnet test tests/Carbon.Architecture.Tests.slnx -c Release`, the Desktop and Graphics solutions, `python3 -I tools/audit/stale_doc_refs.py --instructions` if an instruction changed, then `tools/ci/verify.sh --merge-master`.

## Out of scope

New art for figures or items, the round frames of the minimap and the clock, text and panels, the five windows of 334 beyond the drawing call, any packet.
