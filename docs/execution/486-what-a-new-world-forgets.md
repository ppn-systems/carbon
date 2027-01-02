# 486 — What a new world forgets

> **Type:** fix
> **Scope:** app/networking
> **Depends on:** none. Prompts 460 to 492 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `app/Carbon.App.Networking/Session/SessionPartingList.cs`
> - `app/Carbon.App.Networking/Player/Inventory/InventorySession.cs`
> - `app/Carbon.App.Networking/World/Lifecycle/TravelSession.cs`
> - `app/Carbon.App.Hud/Reveal/**`
> - `tests/architecture/Carbon.Architecture.Tests/MultiplayerSessionPartsTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/TravelJourneyTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/CharacterChangeTests.cs` (the one line in `s_lines`, approved on #1051)
> - `tests/desktop/Carbon.Desktop.Tests/Forgotten*Tests.cs`
> - `docs/execution/486-what-a-new-world-forgets.md`

## Context

An opened bag plays its reveal again on the next entry into a world, and a hero whose recall was overtaken by a war stays marked as preparing a journey.

## Findings

- Verified: `InventorySession.BagOpening` is never cleared, `BagOpeningWatch` starts at 0 and is built with each `HudOverlay`, so an old opening is told again.
- Verified: the serial of an opening is taken from the last view itself, so it needs a field of its own before the view can be cleared.
- Verified: `TravelSession.Journey.Preparing` ends only on an event or on `Reset`, and `Reset` is listed for `Gone`, not for the parting of a journey. The server moves a player without looking at the prepared journey.

## Tasks

1. Forget the opening at sign-out and at entry, with a serial that keeps rising.
2. Forget the preparation, and nothing else of travel, at the parting of a journey.
3. Tests: one opening, the parting of entry and a new watch keep the reveal closed, and a new opening opens it; a begun journey and its parting leave `Preparing` false, with waystones and shrines kept.

## Constraints

- Look through the other session parts for state that outlives its world in the same way and name what you find in the PR; mend only these two.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Entering a mine right after opening a bag shows no second reveal.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release --filter "FullyQualifiedName~TravelJourney"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Requests without an answer (489).
