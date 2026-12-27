---
name: testing-style
description: >-
  Rules for tests: what a test must prove, determinism, doubles, allocation
  tests and guards. Use when adding, changing, deleting or debugging a test.
---

# Testing

Tests mirror the source layers; put a test in the project that matches the code. Name it `<Method>_<Scenario>_<ExpectedBehavior>`.

## What a test must prove

- It fails without the change. Revert the production code once and see it go red. Every bug fix gets a regression test.
- It asserts behaviour or a tree-wide rule, never the text of one file, a line count or another pin that routine changes must edit.
- It asserts exact values, and that a refused action changed nothing.
- It covers the refusals: out of reach, too few resources, dead player, full bag, as they apply.
- Before a refactor moves logic, characterize the old behaviour.

## Determinism

- Step ticks or inject time. No sleeps; wait on a signal with a bounded timeout.
- Clocks come from `tests/shared`: `ManualClock` (moved by hand), `TickClock` (moves with a world's ticks), `SkippingClock` (ends every wait at once), `TimerClock` (ends a delay when moved past it). Never derive another `TimeProvider`.
- A world in a test always has a clock, and its start keeps scheduled events out of the test unless the event is the subject. The machine's clock is read only in the files `TestClockGuardTests` lists, each with its reason.
- What another thread, a socket or a process brings about is waited for with `Eventually` (30 seconds of real time and a reason), never with a fixed number of rounds. Stepping a world in the test's own thread is not waiting.
- Fixed keys for rolls. No dependence on test order, fixed ports or external services.
- Clean up temporary files. Restore process-wide state and do not run such tests in parallel.
- A Host test class runs beside the others. It joins `PacketRegistryTestGroup`, which runs alone, only when it changes state of the process (`HostCollectionGuardTests` names the calls) or has the reason written at the attribute.

## Doubles

- Hand-written doubles first, mocks for incidental collaborators. A new interface member needs every double updated.
- The desktop and server suites run in several processes at once (`tools/ci/shards.py`): a test writes only under a folder of its own and takes a free port. A class that times real processes is named in the `QUIET` table of that script, with the reason, and runs alone.
- Store tests run on PostgreSQL too when `CARBON_TEST_POSTGRES` holds a connection string whose user may create databases. CI sets it in the job "Test PostgreSQL stores", which runs only the cases whose argument named `provider` is `Postgres` (`tools/ci/postgres_tests.py`): a store test is a theory that takes its provider from `TestDatabase` as that argument, or the job misses it. A test of the schema itself opens its database with `Open()`, which starts empty; `OpenWithSchemaAsync()` copies a template. `tools/ci/verify.sh` does not start a server, so say in the PR when a store change was not run against one locally.

## Budgets and guards

- Allocation tests count in Release only. Never loosen a budget to get green.
- Allocated bytes are read only through `tests/shared/AllocationProbe.cs` (`Measure`, or `Start`/`Stop` for work that cannot be repeated), after a warm-up that reaches steady state.
- Before you delete or loosen a test, name the rule it protects. If the rule stands, show that the replacement fails when the rule is broken.
- Allowlists only shrink.
- A guard that scans source proves that it finds a violation.
