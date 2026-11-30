# Wire Protocol Audit (Nov 2026)

- **Baseline**: `f4c9c5e` (`contracts/`: 66 packets, 71 opcodes). Tool: `tools/audit/WireAudit`.
- **Generated tables**: [2026-11-wire-protocol-generated.md](2026-11-wire-protocol-generated.md) (`tools/audit/wire-audit.sh`).
- **Status**: **Completed** via [ADR-038](../adr/ADR-038-retire-dead-wire-opcodes-and-fields.md):
  - **Batch 1 (#164)**: Retired dead opcodes `0x1101` (`MapWorldInfoRequest`), `0x1110` (`MapWorldInfo`), `0x4007`/`0x4008` (`VendorBuyItem`/`VendorSellItem`), `0x4041`/`0x4042` (`TraderBuyRequest`/`TraderSellRequest`).
  - **Batch 2 (#167)**: Removed dead fields (`W-6..W-13`) and settled `W-15..W-21`.
  - **Batch 3 (#168)**: Removed `EntityDeltaBatch.DirtyMasks` (`W-5`).
  - `W-14` (`IPacketStreamable.IsEndOfStream`) kept (used by Nalix SDK). `W-16` (string field note) remains low priority.
