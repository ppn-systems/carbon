# 88 — Say why an action was refused and announce only real gains

> **Type:** fix
> **Scope:** `desktop/networking`, `desktop`
> **Depends on:** none; 83 deletes dead client code, and 89, 90 and 92 edit other parts of the same windows in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/Player/**` (not consumables and skills in `ActionSession`, which are prompt 92)
> - `desktop/Carbon.Desktop.Networking/{Session,World,Storage,Commerce}/**`
> - `desktop/Carbon.Desktop/Gameplay/{Interaction,Storage,Smelting}/**`, `desktop/Carbon.Desktop.Hud/{Smelting,Inventory,Windows}/**`, `desktop/Carbon.Desktop.Hud/ToastFeedWidget.cs`, `desktop/Carbon.Desktop.Hud/Targeting/InteractionPromptWidget.cs`
> - `desktop/Carbon.Desktop.Abstractions/**`
> - `resources/localization/*.ini`, `docs/smelting.md`, `docs/building.md`
> - `tests/desktop/**`, `tools/screenshots/**`, `docs/screenshots/**`

## Context

An audit walked through every existing feature as a player, and a second reader tried to refute each finding. These were left standing. Paths and members are from `master` at `6a1dc9de`.

## Findings

- Verified: `InventorySlotApplier.Apply` announces the whole stack of any slot whose item id changed. Dragging, equipping, splitting and swapping all show "+N item", and spoiled food shows as a gain.
- Verified: craft, move, split, drop, loot pickup, chest open, trader open, demolish, door, repair, uninstall and portal requests are sent and forgotten. The server answers with `MutationResult`; nobody listens, so a refusal shows nothing.
- Verified: loot that does not fit stays on the ground with its prompt and without a word.
- Verified: `InventorySession.TrySortInventory` works end to end and no button calls it.
- Verified: right-click or Shift+click on an accessory moves it to the hotbar; `PlayerInventoryLayout.GetQuickEquipSlotIndex` exists for it.
- Verified: the furnace is silent when another item is loaded, the slot is full or the bag has no room, and does not say why it stopped.

## Tasks

1. Announce only a net increase of what the player carries, keyed by item and forge level, over a short quiet window. Spoiled food says which food spoiled, as a warning. The forge line appears only for a real forge result.
2. Show one line for each refusal above, through one shared path from `MutationResult` status and opcode to a text. Repeats are held back. An automatic pickup warns at most once in a while.
3. The prompt of loot that cannot fit says the bag is full.
4. A sort button in the inventory. Ship it after task 1.
5. Accessories equip on right-click and Shift+click. The slot chosen is the free one first.
6. The furnace says what it accepts, why it refused and why it stopped.

## Constraints

- The server decides; the client checks first only to explain. Balance numbers, prices, odds and rewards stay as they are.
- Every text in `vi.ini` and `en.ini`, short, stating a fact. New controls look like their siblings, work with mouse and keyboard, and take part in `CollectFocus`.
- No per-frame allocation: no capturing lambda and no string built each frame.
- Look up a feature's ADR before changing how it works. A finding that turns out wrong is reported and not "fixed".
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR lists each request with every status the server can return and the text shown.
- [ ] Tests cover each task, and the PR says which were seen failing without the change.
- [ ] The PR shows real client captures in Vietnamese of what changed on screen, at 1280x720.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Any server change or new packet.
- Crafting, trade and chest layouts (prompts 89 and 90).
