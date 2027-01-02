# 485 — Standing still when the war says so

> **Type:** fix
> **Scope:** app/networking
> **Depends on:** none. Prompts 460 to 492 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `app/Carbon.App.Networking/Player/Movement/PaceForecast.cs`
> - `app/Carbon.App.Networking/Player/Movement/MovementSession.cs`
> - `app/Carbon.App.Networking/Player/FlightBody.cs`
> - `app/Carbon.App.Networking/Player/Combat/**`
> - `app/Carbon.App.Networking/Session/SessionHero.cs`
> - `tests/desktop/Carbon.Desktop.Tests/GuildWarClientTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/WarHold*Tests.cs`
> - `docs/execution/485-standing-still-when-the-war-says-so.md`

## Context

In the war camp (10 s) and after the last horn (8 s) the server holds every fighter still, but the client lets the hero run and snaps back over and over.

## Findings

- Verified: on the server `WarFighter.IsImmobile` is `!IsFighting`; `PrimaryAction` and `SkillCastService` refuse too.
- Verified: on the client `PaceForecast.StepLocked` holds only for a status scale of 0 or `IsDown`. Nothing in the prediction reads the phase, though `GuildWarView` has `Phase` and `SignedUp`.
- Verified: `SkillCast.TryCast` asks neither for `IsDown` nor for a bout: it spends the predicted mana and starts the cooldown while the server refuses.
- Verified: `SessionHero` already receives the guild wars and the world, and builds `FlightBody`, `HandAction` and `SkillCast`. `SessionServices.cs` need not change.

## Tasks

1. One rule holds the hero when the world is the warfield, the player is signed up and the phase is `Deploying` or `Ended`. Movement, jump, hand and skills ask it.
2. On entering the hold drop the pending jump and act and discard the steps to replay, as a fall does.
3. Tests: both phases hold walking, jumping, striking and casting, and mana and cooldown do not change; `Fighting` moves; `Deploying` in another world moves, as the fighter still waits at home.

## Constraints

- No change of the wire. The hold is not `IsDown`, or the hero would be drawn lying.
- Nothing allocates in the prediction step.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] With a phase of `Deploying` the predicted position stays and no correction happens.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release --filter "FullyQualifiedName~GuildWarClient"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- A fighter who pressed Leave during the fight (not on the wire), duels, the rules of war.
