# 227 — Every frame gets finished

> **Type:** fix
> **Scope:** server
> **Depends on:** 164 part 2, 226
> **ADR:** a dated note in ADR-136 (226's) for D3, no new one
> **Declared paths:**
> - `engine/Carbon.Maps/Building/**`
> - `engine/Carbon.Maps/Streaming/ChunkWorldWaterQueries.cs`, `engine/Carbon.Maps/Streaming/ChunkDeltaCodec*.cs`
> - `engine/Carbon.Items/Catalog/ItemRules.cs`
> - `server/Carbon.Application/World/Construction/**`
> - `server/Carbon.Application/World/Death/PlayerDeathService.cs`, `server/Carbon.Application/World/AuthoritativeWorld*.cs` and its hosts (wiring only)
> - `desktop/Carbon.Desktop.Networking/World/BuildingSession.cs`, `desktop/Carbon.Desktop/Gameplay/Input/WorldInteractionInput.cs` (the No-Roof order only)
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `tests/engine/Carbon.Maps.Tests/**`, `tests/engine/Carbon.Items.Tests/**`, `tests/server/Carbon.Host.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/building.md`, `docs/adr/ADR-136-*.md`

## Context

Read in master at 2cc58615 and confirmed by a second reader. 226 and 164 part 2 have moved some of these lines since. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **A second order leaves a frame behind for ever.** Each player has one build job and a queue, but only the later tiles of one drag go into the queue. A new placement, a demolition or a repair overwrites the running job and forgets its frame. Cancelling the frame at work stops the queue behind it. Death, leaving and a restart clear both. Nothing takes the work up again: the same piece on the frame is refused as "blueprint already here", and repair wants a finished piece.
- **A blueprint is free, endless and nobody else's business.** A frame without any material is saved with the chunk and blocks its tile. Only its builder and the builder's guests may take it away, not the owner of the floor below and not an operator in creative mode. There is no limit.
- **A festival decoration stays a frame.** `docs/building.md` lets a kit in the hand place its own piece without a hammer. All eight decorations have `toolTier` 1, the work step takes the tier from the best hammer in the bag, and without one the job waits without a word. The tests look only at the answer of the placement.
- **The No-Roof mark is a secret.** The server saves it and tells nobody. The client keeps its old copy and sends its opposite, so a second click sends the same value again. The right is asked only where the tile has a record: the bare ground inside a closed house has none, so any passer-by may take its roof off.
- **A torch turns a bridge into water.** A tile counts as a bridge only while the bridge is its top piece. Every piece may stand on a bridge and any floor may replace one, and then the depth of the water below counts again.
- **A frame older than a change of its cost cannot be cancelled.** A site is saved with one number for each material in the order of the cost list. When an operator adds a material to the piece, `CancelBlueprint` reads past the end and throws; when only the order changed, the wrong goods come back.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **D1 — Orders wait their turn.** A new order goes to the front, and the frame it replaces goes to the head of the queue. Cancelling the frame at work goes on with the next one. The queue has the length it has today; what does not fit is refused with the present notice.
2. **D2 — Work can be taken up again.** Placing the same piece on an open frame that the player may build on takes up the work there. That is the way back after a death, a break or a restart; it needs no new order and no wire change.
3. **D3 — Who may clear a frame.** Its builder, the builder's guests, the owner of the floor below (226's rule of who owns a floor), and an operator in creative mode. A character can have at most 64 open frames without any material; one more is refused with a notice that says why. Frames with material have no limit, they are paid for.
4. **D4 — A kit needs no tool.** Work on a frame whose cost is its own kit asks for no tier. A test builds each of the eight decorations to the end, over ticks and without a hammer. Any pause that lasts (too low a tier, no material) is told to the builder once.
5. **D5 — The mark is a building change like others.** It is told to everybody near, both ways, and the client shows what the server says. On a tile without a record inside a closed room, the right is asked of the owner of the walls.
6. **D6 — What stands on a bridge stands on a bridge.** A tile counts as a bridge when the bridge is its piece or its floor below. Over water only a bridge replaces a bridge.
7. **D7 — Deliveries are kept by item.** A site knows what was delivered of which item. When a chunk is loaded, deliveries of items that the cost no longer names are laid beside the site; the rest counts. `FormatVersion` of `ChunkDeltaCodec` rises by one from master's number at your last merge; older saves are not read.

## Tasks

1. Tests first, each red on the old code, over ticks and not only over answers.
2. The changes above. The queue of a builder is one small class with rules of its own in the engine; `ConstructionService` (935 lines) must not grow: what it decides about orders, rights and pauses goes into classes of its own.
3. `docs/building.md` and the note in ADR-136.

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111).
- Nothing allocates on the tick in steady state.
- No compatibility with old saves; no change of the wire. If a notice needs a code, use an existing refusal.
- Beside this prompt may run 165, 228 and 238.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, listed in the pull request with its fix.
- `ConstructionService.cs` is shorter than before.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/engine/Carbon.Maps.Tests -c Release
dotnet test tests/server/Carbon.Host.Tests -c Release
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Who owns a floor, who may break what (prompt 226).
- Beds, journeys and goods on the ground (prompt 239).
- New pieces, new costs.
