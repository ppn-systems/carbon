# 454 — The fallen lie still

> **Type:** fix
> **Scope:** `app/Carbon.App.Networking/Player`
> **Depends on:** none. Runs beside every open prompt.
> **Declared paths:**
> - `app/Carbon.App.Networking/Player/**`, `app/Carbon.App.Networking/Activities/RiftSession.cs`, `app/Carbon.App.Networking/Session/**`
> - `app/Carbon.App.Abstractions/World/**`
> - `app/Carbon.App/Scenes/**`, `app/Carbon.App/Gameplay/**`
> - `app/Carbon.App.Hud/Banners/HeroDown.cs`, `app/Carbon.App.Rendering/World/Actors/WorldActorRenderer.cs`
> - `tests/desktop/**`, `tests/server/**`

## Context

The owner fell in an arena, lay there waiting to stand up, and could still move: the lying body slid over the floor.

## Findings

- Verified: in a rift a fallen member lies where they fell for `respawnSeconds` (`RiftFates.FallLocked`, `RiftBodies.LayDown`), and the server drops their input (`PlayerMoveInputs.DrainLocked` asks `IsDead`).
- Verified: the client hears of that fall through `RiftView.DownMask`, and of no `PlayerDiedEvent`, so `Death.View` stays empty. `WorldGameplayScene` stops the frame's input only for `DeathScreenInput.Handle`, which asks `Death.View`. `RiftView.IsSelfDown` is read by `WorldActorRenderer` alone. So the client goes on predicting steps that the server never takes.
- Verified: `FlightBody.IsDeadOrFlying`, `RestPromptBuilder`, `PointerOverHud`, `WorldSoundProbe` and others ask `Death.View` in the same way.
- Verified: in the tower a fall ends the run and the climber is made whole and sent home (`TowerFates.FallLocked`).

## Tasks

1. One place on the client says whether the hero is down, for a death and for a fall in a rift, and the prediction, the picture and the screen ask it.
2. While down the hero takes no step, jump, blow, skill, item, mount or interaction, in the prediction and in what is sent. A blow or jump pressed before goes too. What the player may still do stays: the chat, the settings, leaving the rift.
3. Standing up gives the control back at once, at the place the server names, without a slide.
4. Look at the tower's fall, a duel's end and the war for the same fault, and fix what you find there in the same way.
5. Tests: through a real server and client, a member falls in a rift with the walk key held; the position on the client does not change until they stand up, and no correction follows; then they walk. One that a fall lets go of a held blow.

## Constraints

- No change to the wire, to the server's rules or to how long a fall lasts.
- Replace the scattered questions that mean "is down"; leave those that mean the death screen.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 5 pass, and fail when the change is reverted.
- [ ] The PR lists each place that asked `Death.View` and what it asks now.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The screens of the tower and of the rift.
