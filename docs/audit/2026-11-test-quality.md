# Test-Quality Audit (Nov 2026)

- **Baseline**: `a64a98f` (205 test files, ~30k lines).

## Key Findings & Status

- **Fixed**:
  - `InventoryInputController`: Extracted `IInventoryInputHud` seam + 39 mutation-checked behaviour tests.
  - `TQ-1.1..1.5` & `TQ-2.1..2.2`: Rewrote economy/progression formula tautologies into property/monotonicity assertions; deleted output-only benchmark/table tests.
  - `TQ-7.1`: Line-count caps removed in #111; replaced by seam + behaviour testing.
  - `TQ-8`: Added server tests for death/respawn, multi-observer delta dispatch, trader-stock persistence failure, and progression hot-reload.
- **Open Low-Priority Notes**:
  - `TQ-4.1..4.6`: Minor duplicate assertions across layers.
  - `TQ-5.1..5.4`: String-grep architecture heuristics in `VectorArtCatalogTests` / `DamageMitigationTests`.
  - `TQ-6.1..6.6`: Hardcoded shipped-config assertions in `ProgressionConfigTests` / `EnhancementTableTests`.
