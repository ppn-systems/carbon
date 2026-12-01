# Prompt #21 — Replicate worn-armour forge level + enchant glow so other players see it (ADR-055, wire 16)

## Findings & Evidence
- Verified: only the weapon's forge level and packed glow are replicated — `EntityEquipmentChanged.WeaponUpgradeLevel` (`contracts/Carbon.Contracts.Entities/S2C/EntityEquipmentChanged.cs:45-46`) and `.WeaponEnchantLines` (`:57-58`); `EntitySpawn` carries the same pair (last orders `SerializeOrder(24..26)`, `contracts/Carbon.Contracts.Entities/S2C/EntitySpawn.cs:120-128`); client view `RemoteEntityView.WeaponUpgradeLevel/WeaponEnchantLines` (`desktop/Carbon.Desktop.Abstractions/World/RemoteEntityView.cs:65,75`).
- Verified: worn-armour FX use `VisualArmorFx` (8 values: level+glow per head/chest/legs/feet, `desktop/Carbon.Desktop.Rendering/VectorArt/Characters/VisualArmorFx.cs:20`), built only for the LOCAL player in `WorldActorRenderer.cs:172`. ADR-054 Consequences records remote armour as a limitation.
- Wire is at `WireProtocol.Version = 15` (ADR-054). ADR-039: no compatibility before release.
- Owner wants other players to see forge sheen + enchant aura on armour too.

> Scope: `docs/adr/` (ADR-055), `contracts/Carbon.Contracts.Entities/`, `contracts/Carbon.Contracts.Common/WireProtocol.cs`, `server/` (where spawn/equipment packets are filled), `desktop/` (session view + renderer), `tests/`.

=== PROMPT START ===

# ROLE
Network Protocol + Client Rendering Engineer.

# GOAL
Remote players' head/chest/legs/feet show the same forge sheen and enchant aura as the local player, with a compact, pooled wire addition.

# TASKS
1. ADR-055 (Accepted): add 4 armour forge levels + 4 packed `EnchantGlow` bytes to `EntitySpawn` and `EntityEquipmentChanged` (append new `SerializeOrder`s; consider packing level (4 bits) into one byte per piece with glow in another → 8 bytes total), bump `WireProtocol.Version` 15 → 16, document bandwidth (+8 bytes per spawn/equipment change only, not per tick).
2. Server: fill the fields wherever those packets are built (spawn into AoI, equipment change, forge/enchant success on worn armour must trigger an `EntityEquipmentChanged` broadcast to AoI). Pooled `PacketFactory<T>.Acquire()` per AGENTS rule 4; no per-tick cost.
3. Client: store in `RemoteEntityView`, build `VisualArmorFx` for remote players in `WorldActorRenderer` exactly as for the local player.
4. Tests: packet round-trip with all 8 bytes; `WireProtocol_Version_Is16`; server test that forging/enchanting worn armour broadcasts the change; renderer test that a remote view with armour FX produces non-default `VisualArmorFx`; zero-alloc on the render path.
5. Update ADR-054 Consequences (limitation resolved by ADR-055) and screenshot two players side by side.

# CONSTRAINTS
- Follow `carbon-packets`, `carbon-handlers`, `carbon-network`, `performance-aot`, `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings.
- Concurrent PR #23 polishes `ModularCharacterOverlays`/GearEffects tests — merge origin/master on conflicts, no force-push.
- Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] ADR-055 Accepted; Version 16; fields on both packets.
- [ ] Named tests pass; build/test Contracts, Server, Host, Desktop slnx (Release) → 0 warnings.
- [ ] Commit `[exec/21]`; draft PR with bandwidth note and screenshot.

=== PROMPT END ===
