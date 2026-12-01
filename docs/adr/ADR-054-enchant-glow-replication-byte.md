# ADR-054: Enchant Glow in the Replicated `WeaponEnchantLines` Byte

- **Date**: 2026-12-01
- **Status**: Accepted (PR #275 review)
- **Amends**: [ADR-052](ADR-052-enchanting.md) (meaning of `WeaponEnchantLines`)
- **Scope**: `contracts/Carbon.Contracts.Entities/S2C/EntitySpawn.cs`, `contracts/Carbon.Contracts.Entities/S2C/EntityEquipmentChanged.cs`, `engine/Carbon.Items/Enchanting/` (`EnchantGlow`, `EnchantAuraKind`), `server/` (equipment look, ground loot), `desktop/` (rig and loot rendering), `tests/`

## Context

Prompt #19 colours an item's enchant aura by its dominant category: offense is crimson, defense is azure, utility is
emerald, and a tie between categories is mixed. The owner's inventory knows every line. Other players only see what
`EntitySpawn.WeaponEnchantLines` (order 26) and `EntityEquipmentChanged.WeaponEnchantLines` (order 9) carry. ADR-052
defined that byte as the line count (`0..4`). With only the count, a remote held weapon or a loot drop cannot show the
category colour. The prompt's constraint is "no wire change expected", and AGENTS rule 5 asks for an ADR before any
change to the wire protocol.

## Decision

- **D1 — Packed glow.** The byte now carries an `EnchantGlow`:
  - bits 0-2: the line count (`0..4`)
  - bits 4-6: the `EnchantAuraKind` (1 offense, 2 defense, 3 utility, 4 mixed)
  - bits 3 and 7: always 0

  `0` still means not enchanted. The server writes `EnchantmentCatalog.GetGlow(lines).Pack()`, and clients read it with
  `EnchantGlow.Unpack`.
- **D2 — Same layout, new protocol version.** Both fields stay `byte` at the same `SerializeOrder`, with no opcode or
  size change. The meaning changes, so `WireProtocol.Version` goes from 14 to 15: a v14 peer read the byte as a bare
  count and would see `0x14` as 20 lines. The login version check (`AuthService`) refuses any client that is not on 15.
- **D3 — Old values stay valid.** A bare count `1..4` (the ADR-052 meaning, kind bits 0) unpacks to that many lines
  with a mixed aura. An unknown kind also reads as mixed, and a count above 4 clamps to 4. An ADR-052 sender and a new
  reader therefore always agree on whether an item is enchanted and on its line count.
- **D4 — Tests.** Contracts tests check that packed values survive both packets unchanged. Engine tests check
  `Unpack`/`Pack`, the bare-count compatibility and the dominant-category rule.

## Consequences

- Remote held weapons and loot drops show the same aura colour as the owner's inventory, at no extra bytes.
- An ADR-052 (v14) client would read the new byte as a count (`0x14` as 20). The v15 bump makes the login check refuse
  such a client, so the two meanings never meet on one connection.
- Worn armour is not covered. Neither packet carries per-armour level or enchant data, so other players' armour shows no
  forge or enchant effect. The local player's own armour does show both, from its inventory. Adding per-armour fields
  would be a real layout change and needs its own ADR.

## Alternatives rejected

- **A new field for the category.** It is a layout change (a new `SerializeOrder`) and costs a byte per spawn and per
  equipment change, for information that fits in the free high bits.
- **Count only, neutral colour for remote items.** The same item would look different in its owner's bag than in their
  hand to others, which breaks the "same look everywhere" goal.
