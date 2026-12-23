---
name: performance-aot
description: >-
  Allocation rules for Carbon's hot paths (world tick, packet dispatch, client
  frame), pooling patterns, traps that allocate silently, how to measure with
  the allocation probe and BenchmarkDotNet, and Native AOT and trimming rules.
  Use when code runs every tick, packet or frame, when an allocation budget
  or hot-path guard fails, when a publish reports IL2xxx or IL3xxx, or when
  asked to optimise something.
---

# Performance and Native AOT

## Which code is hot

`HotPathGuardTests` lists the folders treated as hot: all of `engine/` and `graphics/`, the world, handlers and networking in `server/`, and most of the desktop client. In them it bans `System.Linq` and `Enum.HasFlag`. Within those folders, what runs per tick, per packet or per frame allocates nothing in steady state; load-time code there still avoids LINQ because the guard works per folder.

Cold code (startup, persistence, sign-in, tools) should be plain and readable. Do not optimise it without a measurement.

## Hot-path rules

- No closures, boxing, `params` arrays, string building, iterator methods or interface-typed enumeration. Use `for` over spans, and `static` lambdas with a state argument.
- Test flags with bit operators: `(flags & Flag) != 0`. `HasFlag` boxes until the method is optimised, which an isolated test does not show.
- Reuse: `stackalloc` or a scratch buffer owned by the world for tick work, `ListPool<T>` or `TypedObjectPool<T>` for data that outlives the call, `PacketFactory<T>` for packets. Return to the pool in `finally`, once, and only after the last reader is done.
- Data gathered under the world lock and used after it is copied with `PostLockBuffer<T>`.
- Constrain generics to `struct` or `unmanaged` where a value type would otherwise box.
- A send that completes synchronously must not allocate. Check `IsCompletedSuccessfully` before `AsTask()`, as the sink does.
- Logging on a hot path sits behind `IsEnabled`.

## Measuring & Verification

- Guard a hot path with `AllocationProbe` (`tests/shared/AllocationProbe.cs`): warm up, then assert on bytes. The numbers count in Release only.
- Server-wide budgets are `ServerTickAllocationTests` and `RealOutboundSinkTests`. When one fails after your change, find the allocation; do not raise the budget.
- For a speed claim, run the affected benchmark on `master` and on your branch and put both tables in the PR (`tools/benchmarks/README.md`, ADR-061). A hot path without a benchmark gets one first.

## Native AOT

- `Carbon.Host` sets `PublishAot`, and every product project is marked trimmable, so the trim and AOT analyzers run in a normal build. Fix the code; never silence IL2xxx or IL3xxx with a pragma or `NoWarn`.
- No reflection-based serialization, runtime code generation or service location by type name. Packets use `[GenerateFormatter]`; JSON goes through a source-generated `JsonSerializerContext`. Register every new JSON type there and cover it with a load test, since a missing one can fail only at run time.
- No EF Core or other ORM: the stores use hand-written SQL.
- CI does not publish. After changing a package, or anything that could matter for trimming in the host or client, publish it yourself (this needs the platform's native toolchain) and boot it once with `--verify-boot`:

  ```bash
  dotnet publish server/Carbon.Host/Carbon.Host.csproj -c Release -r linux-x64
  ```

  If you could not, say so in the PR.
