# 469 — Charges are set down

> **Type:** feat
> **Scope:** `server/Carbon.Application/World/Blasts`
> **Depends on:** ADR-229 accepted; 466 merged before the pull request opens (this branch holds it already).
> **Declared paths:**
> - `contracts/Carbon.Contracts.Entities/**`
> - `engine/Carbon.Items/**`, `engine/Carbon.Combat/**`, `engine/Carbon.Maps/**`
> - `server/Carbon.Application/World/**`, `server/Carbon.Abstractions/World/**`, `server/Carbon.Runtime/Networking/Sinks/**`
> - `app/Carbon.App/Gameplay/**`, `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Networking/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`
> - `resources/config/items.json`, `resources/localization/**`
> - `tools/screenshots/**`, `tests/**`
> - `docs/adr/ADR-228-*.md` (one pointer line), `docs/gameplay/**`, `docs/balance/README.md`, `docs/execution/467-walls-that-give-way.md`, `docs/screenshots/**`

## Context

[ADR-229](../adr/ADR-229-charges-are-set-down.md): the owner wants a charge set down on a tile like a crop, and no throw.

## Findings

- Verified: `ChargeThrow.Throw` clamps the aim to `ItemChargeConfig.ThrowTiles` with `AimLanding.GroundPoint`, lights the charge and calls `CombatAnnouncer.QueueChargeLit(from, at, …)`. A refusal comes before `HeldItemUse.TryTakeOne` and keeps the charge.
- Verified: `ThrowTiles` is read in `ItemCatalog` (range check), `ChargeThrow` and `items.json` only.
- Verified: `ChargeLitEvent` holds `FromX` and `FromY`. The client needs them for the arc (`ChargeView`, `ChargeShape`, `ChargePainter`) and for the guess of `ChargeSession` which charge is its own.
- Verified: `Striking.Strike` refuses by `ItemUseRules.Refusal` and then tells `ChargeSession.Thrown` where the hero stood.
- Verified: `PlacementPreview` in `Carbon.App.Rendering/World/Structures` resolves the tile aimed at for tools and placeables only; a charge is a consumable and aims at none. `PlacementGhostRenderer` and `AimPass` draw it. Its reach goes from the hero to the centre of the tile.
- Verified: `PlacementRule` in `Carbon.Maps/Building/Placement` is one rule that server and client both use.

## Tasks

1. The rule of D1 and D2 in `engine/`, free of allocation, with the reach in `items.json` beside the other numbers of a charge (2 tiles for all three) in place of `throwTiles`.
2. The server sets the charge down by that rule, before it takes it from the hand. Names say what happens now: no type, member, text or document speaks of a throw of a charge. `LitCharge` and the blast keep the one who set it.
3. `ChargeLitEvent` loses the point it came from. The client knows its own charge by the tile it asked for, which ends the guess by distance and the window for it as far as it can.
4. The client shows the charge faintly on the tile aimed at with the circle it will blast, in the look the game has for placing; another colour where the tile takes none or the charge is refused. Nothing is shown over the HUD, while a charge of one's own burns, or without a charge in hand.
5. A press on a tile that takes no charge says why in a few words, in both languages, and sends nothing. The refusals of `ItemUseRules` stay.
6. The arc goes. The hero sets the charge down with the motion the game has for planting or placing, whichever fits; the fuse starts on the ground. The words and hints of the items say "set down" in both languages.
7. Tests: a tile in reach, one just out of it, a wall, water, a tile with a rock, with a built piece, with a monster, behind a wall; a refused charge stays in the bag; server and client give the same answer over a stretch of a mine; a friend's charge beside one's own does not count as one's own; the packet's round trip. Tests that held the throw say the new rule instead, and none is dropped without one in its place.
8. `docs/gameplay/charges.md`, the sentence on hunting in `docs/balance/README.md`, the pointer line in ADR-228 and the wording of prompt 467 follow. New pictures replace those of the throw.

## Constraints

- The numbers of ADR-228 for burning, reach of the blast and harm stay.
- No new opcode, no allocation in a steady frame or tick.
- The server decides; the preview is only shown.
- The texts, the code and the pull request name no other game.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 7 pass, and fail when the change is reverted.
- [ ] Nothing in code, data or documents but ADR-228, ADR-229 and prompt 466 speaks of throwing a charge.
- [ ] Pictures of the preview on a free and on a taken tile, by day and in a mine, looked at and improved at least once.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Locally only the test classes the change touches, and once before the pull request:

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

GitHub CI runs the full suites, the analyzers and Debug.

## Out of scope

- Cracked walls (467), new charges, other numbers.
