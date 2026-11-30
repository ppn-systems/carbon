# ADR-017: Tick-Queued World Commands for Packet Handlers

- **Date**: 2026-11-26
- **Status**: Accepted
- **Scope**: `server/Carbon.Abstractions/World`, `server/Carbon.Application/World`, `server/Carbon.Handlers`, `tests/`
- **Audit**: TS-1 in `docs/audit/2026-11-codebase-audit.md`

## Context

Gameplay handlers (`MapHandlers`, `ItemHandlers`, `EntityHandlers`) previously mutated world state synchronously on network I/O threads under `_gate`, causing non-deterministic ordering, out-of-band packet sends, lock contention with `StepFixedTick`, and post-await `IPacketContext<T>` reads (audit TS-4).

## Decision

- **D1 — Commands, Not Calls:** Mutating requests push a `WorldCommand` value onto a lock-free `ConcurrentQueue<WorldCommand>` owned by `AuthoritativeWorld` without acquiring `_gate`.
- **D2 — Tick Drain:** `StepFixedTick` drains the queue FIFO at tick start inside `_gate` and executes the underlying `Try*` logic so all mutations and outbound packets follow tick order.
- **D3 — Async Port Submission:** `IWorld*` ports expose `ValueTask<WorldMutationOutcome> Submit*Async(...)` / `ValueTask<OpStatus>` (<= 1 tick / 33 ms added latency at 30 Hz); handlers copy `context.Connection` / `context.Sender` to locals before `await`.
- **D4 — Backpressure & Lifecycle Errors:**
  - Max 16 queued commands per connection -> `OpStatus.RateLimited` immediately.
  - Departed connections -> `OpStatus.Forbidden`; shutdown -> `OpStatus.Conflict`.
- **D5 — No Wire Change:** Packets, opcodes, and `MutationResult` replies stay unchanged; only reply timing moves to tick end.
- **D6 / D7 — Synchronous `Try*` Guard:** Synchronous `Try*` methods stay on `AuthoritativeWorld` for the tick and tests, are removed from `IWorld*` ports, and an architecture test forbids `Carbon.Handlers` from calling `Try*` mutators.
- **D8 — Session Lifecycle Exception:** `TryEnterWorld`, `LeaveWorld`, and `TryGetPendingCharacterSnapshot` remain synchronous.
