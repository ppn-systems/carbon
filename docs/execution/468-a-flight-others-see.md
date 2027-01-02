# 468 — A flight that others see

> **Type:** fix
> **Scope:** `server/Carbon.Application/World`
> **Depends on:** none. Runs beside 450, which draws the cloud under a flyer and found this (issue 992).
> **Declared paths:**
> - `server/Carbon.Application/World/Creative/**`
> - `server/Carbon.Application/World/Replication/**`
> - `tests/server/Carbon.Host.Tests/**`

## Context

Whoever takes off or lands while standing still is drawn by the others as before, until the next step. With 450 that means no cloud, or a cloud that stays.

## Findings

- Verified: `CreativeSwitch.ShapeBody` sets the `JumpComponent` and the collider and marks nothing dirty; only the health is marked there.
- Verified: the height reaches others as `EntityDeltaEntry.JumpHeight` alone, in the row that `TickChanges` builds when the entity has a dirty flag or a repetition is due. No spawn packet holds a height.
- Suspected: whoever comes into view of a flyer at rest is told no height either. Check what a newly visible body is followed by.

## Tasks

1. A take-off and a landing without a step reach every observer on the next tick.
2. Whoever comes into view of a resting flyer, or signs in beside one, learns the height with the body or on the tick after it.
3. Tests through a real server with two connections: take-off, landing and leaving creative mode while standing still, and an observer who arrives later. Nothing more is sent for a player who neither moves nor changes.

## Constraints

- No new field, packet or flag on the wire.
- Nothing is allocated in a steady tick, and no body repeats itself more often than today.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 3 pass, and those of tasks 1 and 2 fail when the change is reverted.
- [ ] The Verification commands pass, and `CI OK` is green.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~CreativeMode|FullyQualifiedName~TickAllocation"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- How a flyer is drawn.
