# 240 — A window tells all it knows

> **Type:** fix
> **Scope:** desktop
> **Depends on:** 176, 177, 178, 231, 235, 244
> **ADR:** none (the reason of a refused chest is an existing status, not a new packet)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Minimap/**`
> - `desktop/Carbon.Desktop.Hud/Codex/**`
> - `desktop/Carbon.Desktop.Hud/Crafting/**`
> - `desktop/Carbon.Desktop.Hud/Trade/**`
> - `desktop/Carbon.Desktop.Hud/Storage/**`, `desktop/Carbon.Desktop.Hud/Social/**`
> - `desktop/Carbon.Desktop.Hud/Character/**` and the character sheet's preview
> - `desktop/Carbon.Desktop.Ui/**` (the guard of a button that changed its meaning)
> - `desktop/Carbon.Desktop/Gameplay/Storage/**`, `desktop/Carbon.Desktop/Gameplay/Trade/**`
> - `desktop/Carbon.Desktop.Networking/Session/RefusalNotices.cs`, `desktop/Carbon.Desktop.Networking/Storage/ChestSession.cs`
> - `desktop/Carbon.Desktop.Abstractions/World/Trading/**`
> - `server/Carbon.Application/World/Storage/ChestService.cs`, `server/Carbon.Handlers/Items/ItemHandlers.Chest.cs`
> - `server/Carbon.Application/World/Codex/CodexCatalogMetadata.cs`
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/server/Carbon.Host.Tests/**`
> - `tools/screenshots/scenarios.txt`, `tools/screenshots/Carbon.ScreenshotTool/**`, `docs/screenshots/240-*/**`

## Context

Read in master at 2cc58615 and confirmed by a second reader; the prompts 175 to 178 have rewritten most of these windows since and kept the faults. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **The map renames the wrong pin.** Pin numbers start at 1 in every world. The chosen pin and the text in the name box survive a change of world, so closing the map writes the old name on another pin and saves it.
- **The codex leaves things out without a word.** The page of a monster shows eight drops of up to twelve, sorted by item number: the boss's own piece, and for four bosses the trophy, always fall off. The page of an item shows five materials of up to ten; 27 of 220 recipes need more than five.
- **A double click on a gem costs gold twice.** The same button sets a gem and takes it out again. When the answer to the first click comes before the second, the button already means the opposite. The guild window has the same shape: "Apply" becomes "Cancel application", and in the list of invitations the next row slides under the pointer.
- **The scroll merchant takes diamonds and complains about gold,** in the window, in the notice and after the server's refusal.
- **Taking an item out of a chest with a full bag is refused without a word.** `RefusalNotices.ActionOf` has no entry for the transfer of a chest.
- **A sealed crypt chest never says why.** The answer is "you cannot do that right now". The sentence about the warden appears at another chest: when its owner takes the right away while it is open.
- **The codex puts monsters in the wrong place.** The filter "Overworld" hides every species that also lives in caves.
- **The character sheet shows nothing of a race that a mod adds.**

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **D1 — A choice belongs to its map.** The chosen pin and the name box are cleared whenever the pins (`MapPins`, 244) are bound to another world or character. A name is written only when the player has typed in the box for this very pin.
2. **D2 — The codex is complete.** All drops and all materials are shown: in as many rows as they need, with the scroll bar of the window parts when the page is full. The own piece of a boss comes first, then its trophy, then the rest. The server sorts, the page shows.
3. **D3 — A button that has changed its meaning takes no click for 0.4 seconds.** That is the rule of the question before a deletion, as one shared part for every button and row that can turn into something else under the pointer: gem, guild application, invitations. It is not repeated in each window.
4. **D4 — Too little of what the merchant takes.** One text for gold and one for diamonds, chosen in one place that window, notice and refusal share.
5. **D5 — A full bag is said before the request,** as a full chest is today, and a refused transfer has a notice.
6. **D6 — A closed chest says why.** The server answers an open request with a status of its own for "the warden lives" (`Conflict`) and for "not yours" (`Forbidden`), and the client has a sentence for each, and one for a right that is lost while the chest is open.
7. **D7 — Where a species lives is where its table lists it.** The filters and the atlas read the corrected `preferredBiomes` (231); a species that lives in both is shown under both.
8. **D8 — The sheet of a hero of a mod's race** shows the numbers of that race, which the client already has from the served configuration.

## Tasks

1. Tests first, each red on the old code. For D2 a test over the shipped data: every drop and every material of every entry can be reached on its page.
2. The changes above.
3. Captures in both languages: a boss with twelve drops, an item with ten materials, the scroll merchant without diamonds, the sealed chest. Look at them with the Read tool and improve until they look right.

## Constraints

- Use the shared window parts of 175 (`UiScrollBar`, `UiRowList`, `ItemCell`, `UiChip`, `UiGauge`); no new way to scroll or to draw a cell.
- Domain-driven design, SOLID, one responsibility per class (ADR-111). No partial file as a split.
- Nothing allocates per frame in steady state.
- No wire change: a status that exists already carries the reason.
- `scenarios.txt`: put new lines beside their kind, never at the end of the file; names have at most 18 letters.
- Beside this prompt run 237 (texts), 243 (the smithy, gems), 257 (invitations of two), 166 (client sessions): keep your edits in shared files small.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, listed in the pull request with its fix.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~Chest"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New pages, new sorting, a search in the codex.
- Names and wording of other texts (prompt 237).
