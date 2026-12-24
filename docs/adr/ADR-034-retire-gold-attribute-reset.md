# ADR-034: Retire the Gold Attribute Reset from the UI and the Wire

- **Date**: 2026-11-27
- **Status**: Superseded by [ADR-080](ADR-080-power-potential-progression-and-timed-skill-mastery.md) (`EntityAllocatePoint` replaced by `CharacterAllocateAttribute` `0x2006`)
- **Scope**: `contracts/Carbon.Contracts.Entities`, `server/Carbon.Application/World`, `desktop/Carbon.Desktop.Rendering/Hud`, `desktop/Carbon.Desktop/Scenes`
- **Amends**: [ADR-021](ADR-021-data-driven-character-progression.md) D6

## Context

ADR-021 D6 exposed `PointAllocationKind.ResetAttributes = 2` on `EntityAllocatePoint` (`0x1204`) via a two-click button on the character sheet. The owner requested removing the UI reset path so resetting attributes is reserved for a future respec scroll item.

## Decision

- **D1 — Remove UI path**: Deleted the reset button, confirm state, click routing, and `character.reset*` / `character.price_*` labels from the character sheet.
- **D2 — Remove wire path**: Removed `PointAllocationKind.ResetAttributes`; value `2` remains reserved and unmapped, so `TryAllocateCharacterPoint` replies `OpStatus.Invalid` to kind `2`. Packet layout and opcode (`0x1204`) are unchanged.
- **D3 — Keep server refund logic**: `CharacterProgressionService.TryResetAttributes`, `RespecConfig`, and `CurrencyReason.AttributeReset` stay intact (unreachable from the wire) for the future respec scroll.

## Amendment (2026-12-24): the gold price and its ledger reason are removed

D3 kept `RespecConfig` and `CurrencyReason.AttributeReset` for a respec scroll. The scroll came as an item that costs no gold ([ADR-081](ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md)), so both are deleted, with the `respec` key of `progression.json`. Currency reason 12 is retired and not given to anything else. `CharacterProgressionService.TryResetAttributes` stays: the elixir uses it.
