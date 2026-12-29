# 404 — Take the local player's movement apart and ask the engine's flight rule

> **Type:** refactor
> **Scope:** `desktop/networking/player`
> **Depends on:** none; 403 runs in parallel and may also edit `SessionHero` and `MultiplayerSession`
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/`
> - `tests/desktop/Carbon.Desktop.Tests/`
> - `tests/engine/Carbon.Simulation.Tests/`
> - `docs/execution/404-how-the-hero-moves-in-parts.md`
> - `docs/archive/execution/0400_0500/`

## Context

`LocomotionSession` takes nine constructor parameters and does four jobs, and it holds a copy of a rule the engine already has.

## Findings

- Verified: `LocomotionSession.SyncCreativePhysicsLocked` repeats `CreativeBody.ColliderFor` and `CreativeBody.TryAdjustJump` (`engine/Carbon.Simulation/ECS/Components/CreativeBody.cs`) line for line; the server calls the engine's.
- Verified: the class holds stamina (`PredictStaminaTick`, `TryPredictStaminaSpend`, `RefuseSwingWhileExhausted`, `OnStaminaChangedEvent`), mounts and boats (`MountSpeed`, `HullSpeed`, `IsRidingNow`, `IsAboardNow`, `IsAboardLocked`), water and oxygen, and creative flight.
- Verified: it is used by `SessionHero`, `SessionScene`, `SessionPartingList`, `SessionComposition`, `MultiplayerSession`, `ZoneWorldSession`, `LocalStatsSession`, `PaceForecast`, `Gathering`, `CorrectionReplay`, `CreativeFlightRequest`, `HandAction` and `SkillCast`.

## Tasks

1. Call `CreativeBody` and delete the copy.
2. Give stamina, and riding with boats, a class each. Callers take the part they need, not the whole.
3. Delete `LocomotionSession` if nothing of its own is left; otherwise it keeps water and flight under a name that says so.

## Constraints

- No player sees a difference: no number, packet, save, key or message changes. Where no test holds the behaviour you move, write one first and see it pass on the old code.
- At most seven constructor parameters, no partial file as a split, no interface with one implementer, no wrapper that only forwards, nothing kept for an older version. A split that makes the code harder to follow is left out, and the pull request says why.
- A part that listens to packets must be subscribed and let go in the same order as today; `SessionSubscriptionTests` and `CharacterChangeTests` hold it.
- A stamina meter that survives a change of character is the plausible wrong result.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] No class that comes out of it takes more than seven constructor parameters.
- [ ] `SyncCreativePhysicsLocked` holds no number and no height of its own.
- [ ] `StaminaPredictionTests`, `SessionSubscriptionTests`, `CharacterChangeTests` and the recorded runs pass with no changed expectation.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `GrowthSession` and the other sessions.
- Movement speeds, stamina costs, prediction.
- Faults you find on the way: list them in the pull request, do not repair them.
