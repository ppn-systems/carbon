# ADR-043: Pool Outbound Packets Through Nalix PacketFactory and IObjectPoolManager

- **Date**: 2026-11-27 (amended 2026-11-28 to resolve D6)
- **Status**: Accepted
- **Amends**: AGENTS.md rule 4 and skills `carbon-packets`, `carbon-handlers`, `do-not-do`, `performance-aot`
- **Scope**: `server/Carbon.Host` (`WorldOutboundSink`, `Program`), `desktop/Carbon.Desktop` (`Program`), `tests/server`, `tests/desktop`, `AGENTS.md`, `.claude/skills/`

## Context

An allocation audit measured 974 B/tick across 8 players in `WorldOutboundSink` (vs. 32 B budget) because `PacketFactory<T>.Acquire()` allocated when `PacketRegistry` was unconfigured, even though packets implement `IPoolable`. Configuring Nalix's `PacketRegistry.Configure(IObjectPoolManager)` eliminates outbound packet allocations on both server and client.

## Decision

- **D1, D6 — Standardized pooling via `PacketRegistry.Configure` (resolved 2026-11-28)**:
  - Server (`Carbon.Host`): `NetworkApplication.RunAsync()` (`ActivateAsync()`) automatically creates `ObjectPoolManager`, sets `ObjectPoolManager.Shared`, and calls `PacketRegistry.Configure(...)`.
  - Desktop (`Carbon.Desktop/Program.cs`): configures `ObjectPoolManager.Shared` and `PacketRegistry.Configure(...)` at startup, resetting `PacketRegistry.Configure(null)` on shutdown.
  - All hot-path outbound sends and handler replies lease via `using PacketScope<T> lease = PacketFactory<T>.Acquire();` (custom `PacketPool` / `PacketLease<T>` wrappers deleted). Isolated tests use `PacketRegistryTestGroup`.
- **D2 — Return once after send completion**: Lease wraps the awaited send inside `try/catch` so packets return to the pool once after transport completion/failure/cancellation; pooled delta and status-effect columns are cleared before return (`PacketPoolTests`).
- **D3 — Reset on return**: `ObjectPoolManager.Return<T>` calls `IPoolable.ResetForPool`. `PacketResetCoverageTests` verifies all 31 S2C packets reset every `[SerializeOrder]` field; fields with non-default initializers (`Level = 1`, `XpToNextLevel = 100`, `EatProgress = -1`) are explicitly set on every send.
- **D4, D5 — Guard & docs**: `RealOutboundSinkTests` enforces the ≤ 32 B/tick budget through `WorldOutboundSink`. `AGENTS.md` rule 4 and skills document `PacketFactory<T>.Acquire()` (`PacketScope<T>`).
