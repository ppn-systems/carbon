---
name: testing-style
description: >-
  How to write and run tests in Carbon: which test project covers which code,
  what a test must prove, naming, determinism and tick stepping, allocation
  guards, world and client test doubles, rules for architecture guards and
  allowlists, and what to do before deleting or weakening a test. Use when
  adding, changing or debugging a test, when deciding which tests a change
  needs, or when a test is flaky.
---

# Testing

xUnit, with FluentAssertions or `Xunit.Assert` as the file already does. Hand-written doubles first; NSubstitute for incidental collaborators.

## Which project

| Code | Tests |
| :--- | :--- |
| `contracts/` | `tests/contracts/Carbon.Contracts.Tests` |
| each project in `engine/` | the project of the same name in `tests/engine/` |
| each project in `graphics/` | the project of the same name in `tests/graphics/` |
| `server/` handlers, world, persistence, host | `tests/server/Carbon.Host.Tests` |
| `server/Carbon.Infrastructure.Config` | `tests/server/Carbon.Infrastructure.Config.Tests` |
| `desktop/` | `tests/desktop/Carbon.Desktop.Tests` |
| `tools/balance-sim`, `tools/mod-tool` | `tests/tools/` |
| structure, naming, localization, resources, CI | `tests/architecture/Carbon.Architecture.Tests` |

```bash
dotnet test tests/server/Carbon.Host.Tests/Carbon.Host.Tests.csproj -c Release --filter "FullyQualifiedName~InventoryServiceTests"
```

## What a test must prove

- **It fails without the change.** Break or revert the production code once and watch it go red. A bug fix always gets a regression test.
- **It asserts behaviour or a tree-wide rule**, never the text of one file, a line count or another pin that routine changes must edit.
- **It asserts exact values**: the status, the slot, the amount, and that a refused command changed nothing.
- **It covers the refusals.** For a world command: the success case, out of reach, not enough resources, dead player, full bag, as they apply.
- A refactor that moves logic starts with characterization tests against the old behaviour.

Name tests `Method_Scenario_ExpectedBehavior`.

## Determinism

- Time is stepped, not waited for: advance the world tick by tick, or inject a `TimeProvider`. No `Thread.Sleep`, no real delay as a condition; wait on a signal with a bounded timeout.
- Rolls use a fixed key (`TestGameplayEntropy`). No unseeded randomness, no dependence on test order, no fixed port.
- Temporary files get a unique name and are removed.
- Nalix keeps process-wide state. A test that calls `PacketRegistry.Configure` joins the collection `PacketRegistryTestGroup` and restores it in `finally`.

## Doubles and harnesses

- Server: `NullOutboundSink` when pushes do not matter, `StatusRecordingSink` or your own recording sink when they do; `TickAllocationHarness` boots a real world on temporary SQLite with players in it.
- Client: `RecordingWorldSession` and `SubstituteWorldSession` in `tests/desktop/Carbon.Desktop.Tests/Fakes/`. A new `IWorldSession` member needs both.
- PostgreSQL stores have no live-database test here. A change to one is unverified unless you ran it against a server; say so in the PR.

## Allocation tests

Measure with `AllocationProbe` and include its result in the assertion message. They hold in Release only; a Debug failure is not a verdict. Never loosen a budget to get green.

## Guards and allowlists

A guard in `Carbon.Architecture.Tests` protects a rule for the whole tree.

1. Before you delete or loosen any test, name the rule it protects. If the rule still stands, the replacement must be shown to fail when the rule is broken.
2. Allowlists only shrink. Several fail on stale entries, so remove a line when you fix its cause.
3. A guard that scans source must prove that it finds a violation; `HandlerContextTests` shows how.
