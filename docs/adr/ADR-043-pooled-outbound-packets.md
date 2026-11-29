# ADR-043: Pool Outbound Packets Through Nalix PacketFactory and IObjectPoolManager

- **Date**: 2026-11-27 (amended 2026-11-28 to resolve D6)
- **Status**: Accepted (superseded custom wrapper by D6 resolution: Nalix `PacketRegistry.Configure` + `PacketFactory<T>.Acquire`)
- **Amends**: AGENTS.md rule 4 and the `carbon-packets`, `carbon-handlers`, `do-not-do` and `performance-aot` skills
- **Scope**: `server/Carbon.Host` (`WorldOutboundSink`, `Program`), `desktop/Carbon.Desktop` (`Program`), `tests/server`, `tests/desktop`, `AGENTS.md`, `.claude/skills/`

## Context

Every server send leases its packet with `PacketFactory<T>.Acquire()` and returns it on dispose: 22 calls in
`WorldOutboundSink.cs`, plus the handlers. AGENTS.md rule 4 relies on that lease being allocation-free.

Audit round 3, ALLOC-1, measured the steady world tick through the real `WorldOutboundSink`. The setup was 8 players,
each on a hand-written connection whose sends complete synchronously and are only counted (`RealOutboundSinkTests`).
Result: **974 B/tick** at 10 frames/tick. With the null sink the same tick costs 1.2 B, and the guard's budget is 32 B.

The cost is the packet objects, not async-`Task` boxing, since every send completed synchronously. An in-process
`EventListener` on the runtime's GC allocation-tick events sampled only `EntityDeltaBatch` (96 B per send) and
`EntityDespawn` (40 B per send). Each send costs a fixed amount, whatever the batch size.

`PacketFactory<T>` allocates on its own, with no send at all:

| per call, `EntityDespawn` | bytes |
|---|---|
| `PacketFactory<T>.Acquire()` + dispose | 40 |
| the same, with an `ObjectPoolManager` registered in `InstanceManager` | 40 |
| the same, in a fresh process with the manager registered before any packet type is touched | 40 |
| the same, after `SetMaxCapacity<T>(64)` and `Prealloc<T>(16)` | 40 |
| `IObjectPoolManager.Get<T>()` + `Return<T>()` | **0** |

Two consecutive leases never return the same instance. `PacketFactory<T>`'s public surface is only `Acquire` and
`AcquireBatch`, with no configuration point. The packets implement `IPoolable` and `IPoolRentable`. Why the factory does
not pool in our setup is not visible through the public API. The server never registers a pool manager itself.

## Decision

1. **D1 — Original workaround (`PacketPool`), now retired by D6 resolution.** Originally, `server/Carbon.Host/PacketPool.cs` wrapped an `IObjectPoolManager` and exposed `Rent<T>()` / `PacketLease<T>` because `PacketFactory<T>.Acquire()` allocated when `PacketRegistry.Manager` was unconfigured in isolated tests. With `Nalix.Codec.DataFrames.PacketRegistry.Configure(IObjectPoolManager)` identified (resolving D6), custom `PacketPool` and `PacketLease<T>` are removed:
   - On the server (`Carbon.Host`), `NetworkApplication.RunAsync()` (`ActivateAsync()`) automatically creates a single `ObjectPoolManager`, sets `ObjectPoolManager.Shared`, registers it in `InstanceManager`, and calls `PacketRegistry.Configure(...)`.
   - On the desktop client (`Carbon.Desktop/Program.cs`), startup creates `ObjectPoolManager`, calls `ObjectPoolManager.Configure(...)` and `PacketRegistry.Configure(ObjectPoolManager.Shared)`, and resets `PacketRegistry.Configure(null)` on shutdown.
   - All hot-path outbound sends in `WorldOutboundSink`, handler replies, and client sends lease directly via `PacketFactory<T>.Acquire()` (`PacketScope<T>`). Isolated tests that do not run `NetworkApplication.RunAsync()` configure `PacketRegistry.Configure(...)` within a serialized xUnit collection (`PacketRegistryTestGroup`).
2. **D2 — Return after the send completes, exactly once.** The lease (`using PacketScope<T> lease = PacketFactory<T>.Acquire();`) is declared in the dispatcher around the awaited send and inside its `try/catch`. The packet goes back only when the send has completed, failed or been cancelled, never while the transport may still read it, and exactly once. Pooled delta and status-effect columns (PERF-3, ALLOC-6) are cleared before returning the lease. `PacketPoolTests` holds sends pending on a controlled connection with `RecordingPoolManager` wired via `PacketRegistry.Configure`: the packet stays rented until the send ends, a second send gets a different instance, and failed and cancelled sends return the packet once.
3. **D3 — Reset on return.** Nalix's `ObjectPoolManager.Return<T>` invokes `IPoolable.ResetForPool` when returning a packet rented via `OnRent()`. `PacketResetCoverageTests` checks, by reflection over every server-to-client packet type in the contracts assemblies, that no `[SerializeOrder]` field keeps a previous value after `ResetForPool`. It found no leftover in the 31 types. A field with an initializer (`Level = 1`, `XpToNextLevel = 100`, `EatProgress = -1`) resets to its type default instead. Two more tests cover this: one requires a reset packet of every pooled type to equal a fresh one except an explicit list of known deviations, and the other requires the sink to set every such field on every send.
4. **D4 — Guard.** `RealOutboundSinkTests.StepFixedTick_RealSinkWithSynchronousConnections_StaysWithinTheTickAllocationBudget` measures the steady tick through the real sink with `PacketRegistry.Configure(pool)` and asserts the 32 B/tick budget.
5. **D5 — Docs.** `AGENTS.md` rule 4 and the `carbon-packets`, `carbon-handlers`, `do-not-do` and `performance-aot` skills standardize on `PacketFactory<T>.Acquire()` (`PacketScope<T>`) backed by `PacketRegistry.Configure` / `ObjectPoolManager.Shared`.
6. **D6 — Resolved (2026-11-28).** Confirmed in `Nalix 14.4.0`: `PacketFactory<T>.Acquire()` pools whenever `PacketRegistry.Configure(IObjectPoolManager)` has been called, which `NetworkApplication.RunAsync()` / `ActivateAsync()` does automatically on the server host. `PacketPool` and `PacketLease<T>` have been deleted.

## Alternatives Considered

- **Keep `PacketFactory<T>` and accept the cost.** Rejected: about 1 KB per tick for 8 players grows with players and
  observers, and contradicts rule 4.
- **Find the missing `PacketFactory<T>` setup.** Preferred if it exists, but it is not visible through the public API.
  Worth asking Nalix's maintainers. If a setup step makes `Acquire` pool, D1 shrinks to that step, and D2 to D5 stand.
- **A hand-rolled per-type pool in Carbon.** Rejected: `IObjectPoolManager` already pools without allocating and
  is the library's own mechanism.
- **A per-connection send channel (PERF-3).** Orthogonal: it bounds what is in flight but does not remove the packet
  object.

## Consequences

- **Positive:** the outbound path can be held to the same budget as the tick, through the real sink.
- **Trade-off:** pooled packets live as long as the slowest send. A stalled connection holds its packets until the send
  completes or fails. Meanwhile `Get` creates new instances, so a stall costs allocations, never correctness.
- **Risk:** a packet returned while still in use would corrupt another recipient's frame. D2 keeps the existing scoping;
  the guard and the dispatch tests cover it.
