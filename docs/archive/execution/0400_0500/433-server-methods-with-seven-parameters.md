# 433 — Server methods with at most seven parameters

> **Type:** refactor
> **Scope:** `server`
> **Depends on:** 431 (merged). Prompt 432 (`graphics/`, `desktop/`) may run beside this one
> **Declared paths:**
> - `server/`, except `server/Carbon.Application/Identity/`, `server/Carbon.Application/Commands/` and `server/Carbon.Handlers/Identity/`
> - `tests/server/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `tests/desktop/`, `tests/shared/`, `tools/`: only `using` lines, names and calls that a changed signature forces
> - `docs/`: only a moved path or name in a document that names it
> - `docs/execution/433-server-methods-with-seven-parameters.md`, `docs/archive/execution/0400_0500/`

## Context

`MethodSizeTests` holds the methods of `engine/` at seven parameters since prompt 431. The server still has calls with up to fifteen values, several of one type side by side, where a swapped pair would not be seen by the compiler.

## Findings

- Reported by a text scan of `master` at `fe56e15de`: about 38 methods of `server/` are over, 23 in `Carbon.Application` and 15 in `Carbon.Host`. The guard of task 1 gives the true list.
- Reported by the same scan, the largest: `ProjectileService.Spawn` 15, `EntityReplicationSink.DispatchEquipmentChangedAsync` 13 and `SendEntityEquipmentChangedEvent` 12, `CombatEventSink.DispatchCombatHitBroadcastAsync` 12, `MonsterDamage.ApplyMonsterHits` 12 and 10, `PlayerStateSink.DispatchInventorySlotChangedEventAsync` 11, `FishingOutboundSink.DispatchFishingChangedEventAsync` 11.
- Verified: in `Carbon.Host` most of them are pairs of a method that queues and one that sends, handing on the same values one by one.
- Reported: `AccountTargetResolver.ResolveAsync` has eight and belongs to accounts and permissions, which this prompt does not touch.

## Tasks

1. Extend `MethodSizeTests` to `server/`. The methods that are over stand in a list that only shrinks.
2. Bring them under the limit, one area per commit, and shorten the list in the same commit. For each, take the first that fits:
   - values that always travel together become a `readonly record struct` named after what they are in the game (the blow, the shot, the changed slot, the catch), passed with `in` where the method is not `async`;
   - a method that does two jobs becomes two;
   - a private chain that hands the same values on becomes a small type that holds them for the length of the call.
   Use a type that the server or the engine already has before you add one.
3. What is left on the list are methods of the excluded folders, each with its reason. If there are none, remove the list with the code that reads it.

## Constraints

- Behaviour stays the same: the same packets with the same values to the same players in the same order, the same refusals, the same log lines and event ids.
- The plausible wrong result: two values of one type swapped while they move into a record (attacker and target, tile x and y, old and new amount). Name the arguments where two of one type stand side by side.
- Another: a value read later than before. What was read on the tick is read on the tick, and a queued or `async` send carries the value it was given, never a reference to state that the tick goes on to change.
- Another: a lock held over more or less than before. A method whose name ends in `Locked` is called under the same lock.
- Another: a record that gathers whatever is over seven. `Args`, `Context`, `Data` and `Params` are signs of a bag.
- The tick and the sending of packets allocate nothing new; packets are leased and returned as before (ADR-043).
- No packet, opcode, stored data or config changes. No budget or benchmark threshold changes.
- No test loses an assertion.
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The guard measures `server/` and was seen to fail with a planted method of eight parameters.
- [ ] The list holds at most methods of the excluded folders.
- [ ] The pull request names each new type with the methods it serves.
- [ ] The allocation tests of the server pass unchanged.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Accounts, passwords, sign-in, roles and permissions.
- Methods of `graphics/` and `desktop/`.
- Faults you find on the way: list them in the pull request, do not repair them.
