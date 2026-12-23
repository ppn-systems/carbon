---
name: performance-aot
description: >-
  Allocation rules for the tick, packet and frame paths, how to measure, and
  Native AOT rules. Use for hot-path code, a failing allocation budget, IL2xxx
  or IL3xxx warnings, or optimisation work.
---

# Performance and Native AOT

## Hot paths

What runs per tick, per packet or per frame allocates nothing in steady state. Keep cold code plain; do not optimise it without a measurement.

- No LINQ, closures, boxing, `params`, string building, iterators or enumeration through an interface. Use `for` over spans, and `static` lambdas with a state argument.
- Test flags with bit operators, not `HasFlag`.
- Use stack or owner-held scratch buffers within a call and pools for data that outlives it. Return to the pool once, in `finally`, after the last reader.
- Copy data gathered under the world lock before using it outside.
- A send that completes synchronously does not allocate.
- Guard hot-path logging with a level check.

## Measuring & Verification

- Guard a hot path with an allocation test: warm up, then assert on bytes. Only Release results count.
- When a budget fails, find the allocation. Never raise the budget.
- A speed claim needs benchmark results from `master` and from the branch in the PR. A path without a benchmark gets one first.

## Native AOT

- Fix trim and AOT warnings in the code; never suppress them.
- No reflection serialization, runtime code generation, type lookup by name or ORM.
- Register every JSON type with a source-generated context and cover it with a load test; a missing one fails only at run time.
- CI does not publish. After a package or trimming-relevant change, publish and boot once, or say in the PR that you could not.
