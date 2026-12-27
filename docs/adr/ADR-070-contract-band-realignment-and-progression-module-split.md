# ADR-070: Contract Band Realignment and Progression Module Split

- **Date**: 2026-12-08
- **Status**: Accepted
- **Amended by**: [ADR-191](ADR-191-contracts-by-feature.md) (2026-12-27: bands of 0x1000, numbers given anew)
- **Scope**: `contracts/`, `engine/Carbon.Items`, `engine/Carbon.Progression`, `server/`, `desktop/`, `tools/`, `tests/`

## Context

Over waves of feature work, two structural drifts accumulated across Carbon's core modules:

1. **Misplaced packets in `Carbon.Contracts.Items` (`0x4000–0x40FF`)**:
   - Four account/device-token packets (`RememberTokenRequest`, `RememberTokenResult`, `TokenSignInRequest`, `RememberTokenRevoke` — ADR-037) were allocated in `0x40A0–0x40A3` rather than the `Identity` band (`0x0100–0x01FF`).
   - Five character-lifecycle/vitality packets (`PlayerDeath`, `RespawnRequest` + `RespawnMode`, `StatusEffectSync`, `PlayerOxygenSync`, `StaminaStatusSync`) were allocated in `0x4058–0x4088` rather than the `Entities` band (`0x1200–0x12FF`).
2. **God-assembly coupling in `engine/Carbon.Items`**:
   - Alongside item definitions, containers, crafting, repair, smelting, enhancement, and enchanting, `Carbon.Items` also hosted character progression stats, experience/attribute tuning, skill definitions/mastery, playable races, and monster/NPC actor archetype catalogs (`progression.json`, `races.json`, `skills.json`, `npcs.json`).

## Decision

1. **Contract Band Realignment (`WireProtocol.Version = 25`)**:
   - Move `RememberTokenRequest`, `TokenSignInRequest`, `RememberTokenRevoke`, and `RememberTokenResult` into `Carbon.Contracts.Identity` with opcodes `0x0107`, `0x0108`, `0x0109`, and `0x0112`.
   - Move `RespawnMode`, `RespawnRequest`, `StatusEffectSync`, `PlayerDeath`, `PlayerOxygenSync`, and `StaminaStatusSync` into `Carbon.Contracts.Entities` with opcodes `0x1207` (`C2S`) and `0x1239–0x123C` (`S2C`).
   - Permanently retire old opcodes `0x4058`, `0x4078`, `0x4079`, `0x4080`, `0x4088`, `0x40A0`, `0x40A1`, `0x40A2`, and `0x40A3` per ADR-038 D3 (never reuse; guarded in `RetiredOpCodeTests`).
   - Bump `WireProtocol.Version` from `24` to `25`.

2. **Extract `engine/Carbon.Progression`**:
   - Split character progression, configs, skills, races, actor catalogs, and `CharacterProgressionBinaryCodec` + `ProgressionJsonContext` into a dedicated `Carbon.Progression` engine assembly depending cleanly on `Carbon.Items` (acyclic DAG, zero cycles).
   - Move the embedded `progression.json`, `races.json`, `skills.json`, and `npcs.json` defaults into `Carbon.Progression.Config.*`, and extract progression unit tests into `tests/engine/Carbon.Progression.Tests`.

## Consequences

- `Carbon.Contracts.Items` owns only item, inventory, crafting, enhancement, enchanting, repair, smelting, and trading packets; Identity and Entity packets stay cleanly inside their respective opcode bands and assemblies.
- Downstream consumers (`server/`, `desktop/`, `tools/`) depend explicitly on `Carbon.Progression` for character stats, skills, races, and NPC/monster archetypes while `Carbon.Items` stays focused on items and item systems.
- Incompatible with protocol `<= 24` clients by design (`WireProtocol.Version = 25`).
