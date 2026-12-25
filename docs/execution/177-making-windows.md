# 177 — Crafting, forge, enchanting, gems, repair, character, skills and the build palette from the shared parts

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 175 (first push), 173
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Crafting/CraftBlock.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/CraftPlan.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/CraftStock.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/CraftingModalLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/CraftingModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/CraftingStationProbe.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/CraftingText.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/EnchantGlint.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/EnchantLineText.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/EnchantRequest.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/EnchantingLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/EnchantingPanel.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/ForgeAnvilLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/ForgeAnvilModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/ForgeOutcomeStyle.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/RecipeSearch.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/SearchFold.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/SocketLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/SocketPanel.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/SocketRequest.cs`
> - `desktop/Carbon.Desktop.Hud/Repair/**`
> - `desktop/Carbon.Desktop/Gameplay/Repair/**`
> - `desktop/Carbon.Desktop.Hud/Character/AttributeUpgradePopupWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Character/CharacterSheetModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Character/CharacterStatsPreview.cs`
> - `desktop/Carbon.Desktop.Hud/Character/ClassSkillsLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Character/ClassSkillsModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Character/PlayerModalLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Character/PlayerModalTab.cs`
> - `desktop/Carbon.Desktop.Hud/Character/PlayerModalTabs.cs`
> - `desktop/Carbon.Desktop.Hud/Character/RespecConfirmPopupWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Character/SkillMasterModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Character/SkillTooltipBuilder.cs`
> - `desktop/Carbon.Desktop.Hud/Character/TrainingConfirmPopupWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Build/**`
> - `desktop/Carbon.Desktop.Hud/Windows/CraftingTab.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/ForgeWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/RepairWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/CharacterTab.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/SkillsTab.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/SkillMasterWindow.cs`

## Context

The windows in which the player makes and improves things tell too little where it matters and too much elsewhere. Seen in the captures and the code: crafting has its tabs cut into the header and in capitals, a red cross on nearly every row, a bare "192/201" and typed arrows; enchanting gives the price twice, lists lines without their effect although `EnchantLineText.Effect` exists, answers a success with a red outline, and its disabled button gives no reason. In the forge the heading repeats the tab, "No scroll" is the brightest thing and "Need Forge" stands far away in the header. Repair has wear limits of its own (25 and 75 %) and ignores the wheel. The character sheet shows six red crosses and no headings; the skill windows say a requirement twice; the build palette writes a cut "Hammer .." over four pictures.

The prompt `window-parts` has pushed the shared parts: `ItemCell` (Small 36u, Medium 44u, Large 56u), `UiRow`, `ItemRow` (44u, compact 24u), `MoneyText`, `ScrollRange`, `UiRowList`, `UiScrollBar`, `UiPager`, `UiGauge`, `UiTabStrip`, `UiChip`, `UiCheckBox`, `UiTextField`, `UiStepper`, `UiConfirmDialog`, `UiKeyCap`, `TextTip`, `TwoLineText`, `UiPixelGlyphs` and the item card. Start from that push. If a part lacks something, add it in the part in one small commit and say so in the PR. Files of `window-parts` (`HudOverlayRenderer`, `HudUiState`, `WorldGameplayScene`, `OpenWindowInput`) and HUD parts of prompt 140 use types of these windows, for example `CraftStock` and `CraftingText` in the pinned tracker, `BuildPaletteWidget` in `BuildPaletteElement` and `SkillTooltipBuilder` in the skill bar: the members they call keep their signatures. New tests go into files of their own, so that packages that run at the same time do not meet in one file.

Units: u is one unit of the 1280x720 canvas that all layout code uses. One u is 1 px at 1280x720 and 1.25 px at 1600x900, so 44u is 55 px there; px in this prompt always means 1600x900. Colours are #RRGGBB with alpha from 0 to 255 (a20).

What must stay: the ready filter, pinned recipe, station, fee, batch and reasons of crafting, materials taken from near chests (prompt 123), a click on an ingredient opens its recipe, opening crafting at a recipe scrolls to it; the chosen piece in the forge stays chosen after a try; the forge effects and their timing; the odds the client knows from the synced config; Enter never spends unless that button has the focus.

Found by looking at captures and by reading the code of master and of the open branches. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

Notes on the paths:

- `desktop/Carbon.Desktop.Hud/Crafting/CraftStock.cs`: comes with prompt 123

## The look

Ten rules every prompt of this round follows. They stand in `docs/art/look.md` as well.

NAME: "Warm lantern, night glass". A crisp pixel world under one upper-left light; calm dark glass with one ember accent over it. It extends `docs/art/hud-ui.md` (night glass) and keeps ADR-051 (pixel grid) and ADR-068 (night darkness).

1. TWO LAYERS, NEVER MIXED. World = square art pixels on one grid (one art pixel = GeometryBatch.MinLineThickness, about 1.5 world units at 900p): figures, items, plants, tiles, shadows on the ground, hit effects. Smooth = panels, text, light map, fog, vignette. No smooth circle or thin vector line on a figure or on the ground; build it from cells, or from an ellipse with a hard edge.
2. LIGHT COMES FROM THE UPPER LEFT. Highlight on top and left, shade on bottom and right, also when a figure is mirrored. The ground shadow is blue-violet #121628, never pure black.
3. SHADE BY HUE. Light bands turn to warm yellow, dark bands to blue-violet. Every material has at most 3 values plus outline.
4. OUTLINE. Figures, items and props have a one-pixel near-black outline (#0F172A or #141824). Rarity, forge and element colour never replace it; they sit outside it or in the highlights.
5. PALETTE. UI: glass #0B0F18, hairline white alpha 30, ember #D67A3E (the action or the active thing), text #ECF0F5, muted #98A3B4, brass #E0CA98, good #60A880, warning #BE9C62, bad #BC4C52. World: saturated focus (fire #FF9A3C, waystone #6FC8FF) on calm ground. Rarity: #5CB868, #4C92E6, #B068E2, #EEA034.
6. SILHOUETTE FIRST. Species, armour piece, icon and skill are told apart in solid black at game size. Colour alone never carries meaning.
7. EMPTY SPACE IS CALM, DETAIL COMES IN CLUSTERS. No evenly scattered marks: groups with bare ground between them. One focal point per screen; the HUD never outshines it.
8. MOTION HAS WEIGHT. Anticipate, strike, settle. UI enters in 160-220 ms (ease-out-back, s = 1.4) and leaves in 110-150 ms (ease-in). Positions snap to whole pixels. ReduceMotion stops slides, scaling, bounce and kicks and leaves fades; nature's sway of up to 2 art pixels stays. ReduceFlashes scales white flashes to 35 % and turns pulses into a steady state.
9. SHAPE OF THE UI. One plate, one text scale set (UiMetrics), 8 px grid, right edges at vw-16. Meaning is a 3 px bar on the left or under a cell, never a coloured full outline. No ornament.
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new full-screen pass, no new draw call per frame, at most +0.3 ms CPU p50 per prompt on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change. Edit only your own paths; scenarios.txt, the localization files, catalog.cvg.json and docs/art get only your own appended lines. WorldSceneRenderer.cs belongs to prompt 146; others may change only the one call line their prompt names. Start from a master that already holds the branches your prompt names. English and Vietnamese at 1280x720 must fit.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the pull request.

- Build these windows only from the shared parts and delete the rows, tabs, chips, scroll code, gauges and tips they replace. All use the measures of `UiMetrics` (16u at the sides and the bottom, content from 46u, 8u between cards, 12u inside a card); crafting, forge and repair are 720u (900 px) wide with the list on the left (300u) and the work on the right (380u).
- Crafting is 720x560u (900x700 px): the `UiTabStrip` under the header, one 28u line with the check box "Ready", the search field and the count with a word ("192 of 201 recipes"), then nine `ItemRow`s. The second line of a row says how many can be made or names what is missing, without a cross; what can be made stands first, and the order changes only when the window opens or a filter changes, never under the pointer.
- The recipe pane shows a Large cell with name, amount owned, station and use in at most two wrapped lines, then up to ten ingredients as compact `ItemRow`s with have and need, where only a missing one has the pixel cross and #F05252. At its foot stand the `UiStepper` with Max, the fee as `MoneyText` and one ember button Craft, with the reason beside it when it is disabled.
- The forge is 720x520u (900x650 px): the tabs Enhance, Enchant and Gems under the header, no heading that repeats them, seven gear rows on the left, and a stage of 160x140u (200x175 px) instead of 120x112u. The step reads +8, pixel arrow, +9, and every name with its level follows the text `inventory.enhanced_name`.
- The odds are one 8u bar with a part for each outcome and under it each outcome's word and percent in 12u text; materials are compact rows with have and need. Protection scrolls are `UiChip`s, "No scroll" like any other, and the reason why the forge cannot start ("Need a forge") stands beside the one ember button.
- An enchantment line shows name and rank on the left and its effect from `EnchantLineText.Effect` on the right, on two lines when both are wider than 356u (amend ADR-052 D11, which leaves the effect and the reason of a disabled button to hover tips); the price stands once, on the button, with that reason beside it. A success lights the changed line in violet #B068E2 a90 that fades in 400 ms with `UiMotion.EaseInCubic` instead of a red outline, a fade that stays with Reduce Motion and starts at 35 % of its alpha with Reduce Flashes.
- Sockets and loose gems are Medium cells with the item card, and an empty socket is an empty cell with a word beside it. The effect the chosen gem will have in this piece stands under it in full before the player pays, up to 326u in 14u text.
- Repair shows seven `ItemRow`s, each with a 4u wear gauge whose colour comes only from `DurabilityBarStyle` (`RepairModalWidget.DurabilityColor` goes), prices as `MoneyText` and the wheel scrolls the list. Repair is the ember button, Repair all is secondary.
- The character sheet has the size of the inventory, 568x516u (710x645 px), so that nothing jumps when the player changes between them; its numbers stand in three groups with a caption, as 20u rows that give each value once, beside a grey `UiScrollBar`. A plus button that cannot be used is a disabled button without a cross, and only the missing price is red.
- `RespecConfirmPopupWidget`, `TrainingConfirmPopupWidget` and `AttributeUpgradePopupWidget` are replaced by `UiConfirmDialog`, the last one with its stepper and Max. Tab reaches Cancel first, and Enter spends only while the action button has the focus.
- In the skill windows each skill gives its requirement once, its text keeps to two lines inside its row and the card has the rest, the instruction sentence in the header goes, and card titles use the UI font. Units are written out and amounts have a correct plural ("1 scroll", "2 scrolls").
- The build palette stays at the bottom of the screen with cards 96u (120 px) high: nothing is written over the picture, the name stands below it, the needed hammer tier is one small number, a piece that cannot be built has its picture at alpha 90, and the strip with name, cost and hint of the chosen piece stays. Categories are a `UiTabStrip`, the brushes `UiChip`s, the turn key a `UiKeyCap`, and a `UiPager` and the wheel go both ways.
- Every item in these windows has the item card, also the gear, materials and scrolls of the forge, the gems and the repair rows, which have none today. A steady frame allocates nothing, also with an item hovered: the captured lambda and the cut strings in `EnchantingPanel` and the cut string in `ClassSkillsModalWidget` go, and `WindowAllocationTests` covers each window.
- When prompt 198 is on master, the skill and attribute windows call `AttributeSteps` and `SkillRankRequirement` of the engine; when it is not, leave the client's copies where they are and list them in the pull request.

## Tasks

1. Take the captures named below before you change anything.
2. Build the decisions in an order that keeps each commit green; the old copy goes in the commit that replaces it.
3. Take the captures again from the same scenarios, both languages at 1280x720 and English at 1600x900, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/making-windows/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update the documents that describe the changed look, and both languages for each new text.

Captures:

- craft_fee, craft_blocked, craft_hover, forge_charge, forge_success, forge_nochange, forge_downgrade, forge_destroyed, enchant_panel, enchant_hover, repair_smith, repair_work, repair_done, repair_station, stats_panel, stats_panel_hover, attr_upgrade, skills_modal, skill_tooltip, build_palette: English and Vietnamese at 1280x720, and craft_hover, forge_success and enchant_panel once more at 1600x900
- New scenarios (windows opened with the values that `window-parts` adds to `CaptureModalOpener`): gems_tab, skill_master, craft_ten (the recipe with ten ingredients); give craft_hover a pointer that hits a row at 1600x900 too

Tests:

- Crafting: what can be made stands first when the window opens; the order stays while materials change; a new filter starts at the top; opening at a recipe shows its row; ready, pin, batch, fee and reasons as before (`CraftingExplainTests`).
- A recipe with ten ingredients and the longest use text in both languages fits the pane at 1280x720.
- Every enchantment, gem and skill text of both languages stays inside its row or wraps; none is cut without a card.
- Forge: the odds bar adds up to its full width, the chosen piece stays chosen, a disabled button has a reason.
- Repair rows, cells and hotbar give one wear colour for one share; the wheel scrolls in both directions (`RepairWindowStateTests` stays green).
- Dialogs: Tab reaches Cancel first, Enter without focus spends nothing, a double click on the opener spends nothing (`ConfirmationTests`).
- Enchant success with Reduce Motion and Reduce Flashes: no movement, first alpha at 35 %.
- Build palette: paging and wheel reach every piece of the longest category in both directions.
- Each window with a hovered item allocates nothing in a steady frame, and the guard list in `DesktopArchitectureTests` has no file of this package left.
- Change on purpose: `CraftingModalLayoutTests`, `HudModalLayoutCharacterizationTests`, `SkillTooltipTests` where a title changes, and the source check of `CraftingModalWidget.cs` in `DesktopArchitectureTests`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a part knows how it looks and where it is hit, a window knows what it shows, and no part knows a game rule or the session. Compose parts; do not add a base class with switches. Split a large type into types with names of their own, not into more partial files.
- A rule or number stands in one place. No forwarding member, no fallback and no setting for an older version.
- No allocation per frame, no new package, no new project, no picture painted by hand, no wire or server change.
- The keyboard and the mouse can do everything they could before; the focus ring is visible on every part.
- Reduced motion and reduced flashes are respected. The Low preset costs no more than before.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows how many lines of private copies went and which private copies stay, with the reason.
- [ ] Frame figures before and after (`CARBON_FRAME_STATS=360`) are in the pull request.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Recipes, costs, odds, stats, skills and anything on the server.
- Skill icons and gear art (prompt 145), the skill bar (prompt 139) and the pinned recipe tracker in the HUD (prompt 140).
- New forge effects; the existing ones only move to the larger stage.
- Changes to the shared parts beyond small additions that a window here needs.
