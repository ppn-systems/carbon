# 385 — A client that says things once

> **Type:** `refactor`
> **Scope:** a client that says things once
> **Depends on:** nothing
> **Declared paths:** `desktop/`, `engine/Carbon.Economy/`, `engine/Carbon.Items/`, `tests/`, `tools/screenshots/`

## Context

The owner asks for clean code held to DDD, SOLID and one responsibility per class. The places below were read at master f1ee48c04; check each again, for the tree moves.

## Decisions

- **D0, behaviour stays.** No player sees a difference, no number, packet, save or key changes. The tests that hold the behaviour stay as they are and are green before and after; where none does, write one first.
- Rules live in `engine/`, a class has at most seven constructor parameters, a partial file is no split, no interface with one implementer, no wrapper that only forwards, nothing kept for an older version. A split that makes the code harder to follow is left out, and the pull request says why.

### D1, Two server rules are written again in the HUD (mail postage, enchant scaling by item level)

- **Seen:** desktop/Carbon.Desktop.Hud/Mail/MailLabels.cs repeats engine/Carbon.Economy/Mail/MailRules.cs. desktop/Carbon.Desktop.Hud/Crafting/EnchantLineText.cs (value * (requiredLevel + 4)) repeats engine/Carbon.Progression/Characters/CharacterStatCalculator.cs
- **Why:** The owner asks for rules in engine/. If the server formula changes, the mail window shows the wrong price or the tooltip shows the wrong bonus, and no test ties the copies together.
- **Do:** Add MailRules.Postage(long flat, long perItem, int goldPercent, int items, long gold) in Carbon.Economy. The existing Postage(MailConfig, ...) calls it, and MailLabels calls it with the MailContents terms (Abstractions already references Carbon.Economy). In Carbon.Items.Enchanting add one function, for example EnchantScaling.Value(EnchantEffect, float value, int requiredLevel), that applies the (requiredLevel + 4) factor to HealthPerItemLevel and ManaPerItemLevel. CharacterStatCalculator and EnchantLineText both call it, and the tooltip keeps its rounding. Tests: tests/engine/Carbon.Economy.Tests/MailRulesTests.cs, tests/desktop/Carbon.Desktop.Tests/MakingWindowTextTests.cs and the Progression stat tests.

### D2, InteractionController finds targets, holds the structure-to-act table, lays out the prompt and dispatches the act

- **Seen:** desktop/Carbon.Desktop/Gameplay/Interaction/InteractionController.cs (prompt boxes and screen projection), 157-207 (dispatch and portal destination), 222-319 (collect), 322-340 (OfferedBy); second half of the table in StationAct.cs
- **Why:** It has four reasons to change in one class of about 330 lines. Which act a structure offers is split between StationAct.Of, OfferedBy, a Furnace branch and a chest and guild-vault branch inside the nested collect loop, so adding a structure means knowing all four places.
- **Do:** (1) StructureAct.Of(structure, worldId, x, y): one table that returns the InteractionKind, covering stations, portal, cave, waystone, mailbox, bounty board, furnace, chests and guild vault. It absorbs OfferedBy and StationAct.Of. Keep the current reach test for each branch exactly. (2) InteractionCollector(IWorldSession): Collect and Classify, span-based and with no allocation. (3) PromptFrame: BuildPrompt, ThingBox, PlotBox and OnScreen. (4) InteractionController keeps Current, Refresh, TryInteract, TryToggleNearestDoor and the hold repeat, and forwards BuildPrompt so WorldGameplayScene and WorldPicture (both being edited by others) do not change. Tests: InteractionTargetingTests, HandReachTableTests, ThingReachHintTests, WindowOpenerTests, FarmRepeatTests, WorldInteractionInputAllocationTests.

### D3, Structure bakers pass the same tile data as 12 to 16 loose parameters

- **Seen:** desktop/Carbon.Desktop.Rendering/World/Structures/WallBaker.cs (16), 198 (13), 254 (12); PavingBaker.cs (12); PlankFloorBaker.cs (12); DoorBaker.cs (12); calls in FloorBaker.cs and WallBaker.cs
- **Why:** wtx, wty, x, y, s, u and hasN, hasE, hasS, hasW travel together through five files. All four flags are bools and x, y, s, u are floats, so swapped arguments compile and draw wrong edges.
- **Do:** Add readonly record struct TileCell(int TileX, int TileY, float X, float Y, float Size, float Unit, Neighbours Sides), with Neighbours as a [Flags] byte or a four-bool struct, passed by 'in'. Bake(in StructureSurface t, in TileCell cell, ...) keeps only what differs per baker (world, isDeck, colours). Group the four wall tones into a WallTones struct for the three crown methods. No behaviour change. Tests: StructureBakerTests, StructureQuadRecordTests (compare the recorded quads before and after).

### D4, ItemCardPopup keeps a 17-parameter Render overload only for the two Codex callers

- **Seen:** desktop/Carbon.Desktop.Hud/ItemCells/ItemCardPopup.cs (the frame overload unpacks HudWindowFrame), 88-106 (17 parameters); callers Codex/CreatureDrops.cs and Codex/CodexItemUses.cs
- **Why:** HudWindowFrame and CodexFrame carry the same drawing surface under different shapes, so it is taken apart field by field to be passed on.
- **Do:** Add readonly record struct CardSurface(SpriteBatch, GeometryBatch, NineSliceUiSkin, GameFontSet, IVectorArtLibrary?, Matrix4x4 ScreenProj, IWorldReadModel, viewport size, time, quality), with the batches and world grouped further if the seven-parameter limit is applied to records. HudWindowFrame and CodexFrame each expose it. There is then one Render(in CardSurface, in ItemSlot, in RectangleF anchor, slot, keepClear, actions, favorite), and the long overload is deleted. Tests: WindowAllocationTests and the Codex and window tests.

### D5, Compiled art classes take 14 constructor parameters, and the item one also bends fishing rods

- **Seen:** desktop/Carbon.Desktop.VectorArt/CompiledItemVectorArt.cs (14 parameters), 140-220 (Bent/Bend/Curved rod geometry); CompiledPropArt.cs; Animation/CompiledVectorRig.cs
- **Why:** It breaks the owner's limit of seven constructor parameters. In the item class, adjacent same-typed colour arguments can be swapped silently, and its data and its rod deformation change for unrelated reasons.
- **Do:** Turn the plain assignments into 'required ... { get; init; }' properties, the pattern CompiledItemVectorArt already uses for HeldRest and ArmorStyle. Keep only the inputs that derived values need (shapes and grip for TipPoint) in the constructor. Move BendSteps, Bend, Curved and Moved into BentRod, which builds and caches the bent copies for one item. Call sites are one compiler each, plus WindowRecordStage.cs and AnimationLayeringTests.cs. Tests: RodInHandTests, AnimationLayeringTests and the vector art compile tests.

### D6, The treasure event to localization key table is written twice

- **Seen:** desktop/Carbon.Desktop.Hud/Treasure/TreasureTrackerWidget.cs and desktop/Carbon.Desktop.Networking/Player/TreasureSession.cs
- **Why:** A new TreasureEvent has to be added to both, and the discard arm hides a missing one. The only intended difference is that the card shows nothing for Found, Abandoned and NoSite.
- **Do:** Move the full table to one static TreasureEventText.KeyOf in Carbon.Desktop.Abstractions/World/Treasure (the HUD does not reference Networking). The widget returns null for Found, Abandoned and NoSite before calling it. Tests: the existing treasure session and HUD tests.

### D7, Dead members and one class that only a test uses

- **Seen:** No use in desktop, graphics, engine, server, contracts, tests or tools: SocialTimeFormatter.csFormatLastOnline; MinimapView.csIsInside; MenuListScrollbar.csStepWheel; SettingsModsPage.csCloseStop (named only in a doc comment); UiScaleState.csGetFont; DuelRingPresenter.csIsBreaking; UnsavedWorldDialog.csOkBounds; SyncedItemCatalog.cs (four DocumentName constants). MenuListScrollbar.ComputeGeometry is called only by SingleplayerAndMultiplayerScenesTests.cs
- **Why:** A reader assumes these are live, and the scrollbar test guards geometry that nothing draws.
- **Do:** Delete the listed members. Delete MenuListScrollbar.cs and the ComputeGeometry lines of that test, keeping its DisplaySettings assertions. Point the FormatLastOnline cref at FormatBucket. Do not yet delete BountyTextFormatter.FormatObjective (:46-72), which is also unused: it is the only reference to the bounty.obj.* keys, so removing it needs en.ini and vi.ini, which are being edited (EnglishKeys_AreAllUsed).

### D8, a capture scene that no longer runs

- **Seen:** the scenario `language_list` ends with `IniFormatException: locales.ini: [locale.x1] needs 'group' and 'decimal'`.
- **Do:** let the sample languages of the capture tool be whole, so the scene is captured again.

## Definition of done

- [ ] Each part is its own commit, and the build is green after each.
- [ ] No new allocation on the tick, the packet path or the frame; the allocation tests and budgets hold.
- [ ] Dead code is proven dead (references, reflection, generators, tests, tools, resources) before it goes.
- [ ] The guards of `tests/Carbon.Architecture.Tests.slnx` are green and no allowlist grows.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

`VectorRigRenderer.DrawEntityRig` (382 changes its order of drawing), the presenters of the local and remote actor, anything a player sees. Faults you find: list them in the pull request, do not repair them.
