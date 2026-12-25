# 267 — A press in the world, in parts

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** nothing that is not on master
> **ADR:** none (ADR-111 and ADR-040 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop/Gameplay/Input/**`
> - `desktop/Carbon.Desktop/Gameplay/Interaction/InteractionController.cs`, new files in `Interaction/`
> - `desktop/Carbon.Desktop/Gameplay/Trade/TradeInteraction.cs` (only the click on a trader)
> - `desktop/Carbon.Desktop.Abstractions/World/**` (only a new way to read the held item, if it lives there)
> - `desktop/Carbon.Desktop.Rendering/World/Structures/BlueprintInHand.cs`
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs` (caller edit only)
> - `tests/desktop/Carbon.Desktop.Tests/**` (in `PartyPingClientTests.cs`, `WorldGameplaySceneInputTests.cs` and `.Death.cs` caller edits only)

## Context

`WorldInteractionInput` (613 lines; `Handle` about 360) decides what every button and key means in the world. The order is nowhere written down; it is the nesting of the code:

- **every frame:** rotate (which also eats the skill key of this frame), then end a build drag on release, then the wheel over the palette;
- **left press, first taker wins:** navigation banner, minimap, build palette, status strip, hotbar, skill bar; ping key held; blueprint in place mode (place or begin a drag); an order tool; the trader under the cursor (`TradeInteraction.TryClick`); one pass over the remote entities in list order (NPC windows: auction, lucky wheel, quest, festival, rift, tower, forge; a player becomes the target unless it is the duel opponent; a monster is locked); hammer opens the palette; a held kit is placed; the attack strikes;
- **no left press:** else a held attack strikes again (`PressOwner`), else a right press on the hotbar moves the slot;
- **then, each by itself:** an attack bound away from the left button; skill key; interact key and its hold; harvest; door; demolish key or right press (drop the tool, open the palette with the hammer, or demolish); radar ping, ping button, creative pick.

Three things are easy to lose. A locked monster does **not** end the chain: the same press goes on to the hammer, the kit or the strike. A forge or auction that does not open does not end it either, but it ends the pass over the entities. The pass takes the first matching entity of the list, whatever its kind; one pass per kind would change which one wins.

Rules that stand more than once:

- the held item is read out of a copy of the whole bag three times here (kit, hammer, may a held press repeat) and once more in `BlueprintInHand`;
- what window an NPC opens is written for the click and again as seven lambdas for `InteractionController.TryInteract` (nine delegate parameters, new on each E press), and the order of precedence differs from its `Classify` (in `npcs.json` only traders have a second service: forge artisan or skill master);
- "the pointer is on the HUD" is asked for four widgets by the held attack and for the hotbar alone by the right press.

Faults found while reading:

1. **The creative pick of a tree, rock or mushroom does nothing.** `ResolveCreativePickCode` names `oak_log`, `stone` and `glow_mushroom`; `items.json` has none of them. What a prop yields stands in the `harvest` table of `props.json` (`PropHarvestTable`, `engine/Carbon.Maps`): `wood_log`, `stone_chunk`, `wild_mushroom`. That table holds the drop chances too; it is a server-only document and no client code reads it (ADR-040, note of prompt 229).
2. **A right press on the HUD pulls down what is behind it.** Over the open palette, the skill bar, the status strip or the minimap, with no tool armed, it sends `TryDemolishStructure` for the tile under the widget.
3. **A click on a talk goal opens the shop.** The master blacksmith is a trader and the goal of the quest `meet_smith`. E opens the talk; a click opens the trade, because the trader is asked first.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, the order is a list.** For each mouse button there is one list of handlers, written in one place and readable top to bottom. Each handler is a class of one meaning and answers whether the press was its own; the first that says yes ends the list, so one press does one thing. A step that only marks something (locking a monster) says no, and its place in the list says why. Keys that have one meaning are not handlers and stay plain calls of their subject. The frame's facts (input, the cursor in world and tile, window size, whether the HUD is drawn) reach the handlers as one value, without allocation.
- **D2, striking is one class**: the press, the held repeat, the refusal notice and `PressOwner`. Building (drag, place, order tools, hammer, kit, demolish) and the creative pick are their own subjects. What is left of `WorldInteractionInput` runs the frame in order.
- **D3, the camera leaves the input.** There is one cursor in the world per frame, the one the scene already computes.
- **D4, one opener of windows.** A class opens the window for an `InteractionKind`; the click and `TryInteract` both use it, and `TryInteract` takes it instead of the nine delegates. Which service an NPC offers stands once; the click keeps its two differences (a trader is asked first, a forge artisan needs the forge station in reach) and gets no window it has not today.
- **D5, the held item is read one way**, by this input and `BlueprintInHand`.
- **D6, the pick gives the harvest item** (fault 1), not the bonus. The client does not load the harvest table (ADR-040): the item codes stand in one list of the client's own, as `ItemSources` does it, and a test holds every entry against `PropHarvestTable`. `ResolveCreativePickCode` is deleted; a prop without a harvest entry gives nothing. Bushes, cactus, grass, bones, webs, traps and vents, which give nothing today, now give their harvest item.
- **D7, what is drawn takes the press** (fault 2). One question "is the pointer on the HUD" for palette, status strip, hotbar, skill bar and minimap. On the HUD a held attack does not strike, a right press neither demolishes nor opens the palette, and a middle press picks nothing. Dropping an armed tool, the demolish key, the press of an attack bound to a key, the quick move and the radar ping stay as they are.
- **D8, the talk goal wins on a click too** (fault 3), over the trade and over every other service of that NPC, at the reach of the other NPC clicks (`StationReach.NpcPx`); from farther away the click does what it does today. A talk goal that is no trader keeps its place in the pass over the entities.
- **D9, nothing else changes.** Which request is sent, with which tile, aim and rotation, stays as recorded. If two buttons act in one frame (also a right press while the attack is held) each may now have its own taker; say so where it differs from today.

## Tasks

1. Before any change, on the old code: a table over whole scene frames in a new test file, state × button → what was asked of the session and the HUD. States: each HUD widget, ping held, each tool mode, hammer, kit (turned, not turned, creative), rod, consumable, hidden HUD, window of each NPC kind (opening and refusing), player, duel opponent, monster, two entities in both list orders, open ground. Buttons: left, held, right, middle, attack on a key. Green before and after.
2. Red tests for faults 1 to 3; the pull request shows their messages.
3. D3 to D5, each its own commit; then D1 and D2 handler by handler, each commit deleting the old code.
4. D6 to D8, each its own commit.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; partial files are not a split.
- At most seven parameters per constructor. No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No allocation per frame in steady state. No wire, stored-form or server change; no new package or project.
- Zero warnings, no suppression.
- Other branches edit `WorldGameplayScene` and some scene and client tests: keep your edits there to the call sites.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The table of task 1 passes on the old and the new code; only rows of faults 1 to 3, D7 and the two buttons of D9 changed, each listed.
- [ ] The order of each button's handlers is readable in one place, and a test fails when two neighbours whose order matters are swapped (say which you tried).
- [ ] No type you touched in `Gameplay/Input` has more than 150 lines.
- [ ] `git grep -n "ResolveCreativePickCode\|_camera" -- desktop/Carbon.Desktop/Gameplay/Input` finds nothing.
- [ ] A test proves that every breakable prop is picked as the item its harvest entry names and that the catalog knows it.
- [ ] An allocation test over frames with no input and with the attack held reports zero for this input.
- [ ] The pull request shows types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Key bindings and what may be bound to which mouse button, `GameplayHotkeyRouter`, `InventoryInputController`, the trade window.
- What the server does with a strike, a rod, a sapling or a demolish; the reach rules. Faults you find: list them in the pull request, do not repair them.
