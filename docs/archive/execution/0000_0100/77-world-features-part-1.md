# 77 — Move the first world features into their own classes

> **Type:** refactor
> **Scope:** `server/world`
> **Depends on:** none; 70, 71, 74 and 75 edit other parts of the world in parallel. Prompts 79 and 80 follow
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `engine/**` where a pure rule moves to its domain module (ADR-111 D4)
> - `server/Carbon.Host/**` only where composition needs the new type
> - `docs/architecture.md`, `docs/README.md`
> - `tests/server/**`, `tests/engine/**`, `tests/architecture/**`

## Context

ADR-111 decides the shape; read it first. `AuthoritativeWorld` is 41 partial files and more than 16,000 lines. This prompt takes the features no other running prompt edits: rift, tower, treasure, fishing, lucky wheel, weather, seasons and fast travel.

## Findings

- Verified: these partial files are about 3,900 lines: `AuthoritativeWorld.Rift.cs`, `.Tower.cs`, `.Treasure.cs`, `.Fishing.cs`, `.LuckyWheel.cs`, `.Weather.cs`, `.Seasons.cs`, `.FastTravel.cs`.
- Verified: `MailWorldService`, `TradeService`, `ConstructionService` and `DuelService` show the pattern: a class in the feature's folder with explicit constructor dependencies. `IPlayerActionContext` and `IWorldAdminContext` are narrow host interfaces.
- Suspected: rift and tower share arena steps (`IsArenaWorld`, spawning, regeneration) that become one small shared type.

## Tasks

1. Each of the eight features is a class that owns its fields and state. `AuthoritativeWorld` creates it, calls it at the same point of the tick as before, and forwards the port methods.
2. What several features need from the world (queue a notice, mark a character dirty, give an item, spawn a monster, read the clock) is a small set of narrow interfaces, each named after what it does. Prompts 79 and 80 will reuse them, so describe them in one short section of `docs/architecture.md`, or create that file and link it from `docs/README.md`.
3. An architecture test holds the list of partial files `AuthoritativeWorld` may still have; it may only shrink. It also rejects a constructor parameter or field of type `AuthoritativeWorld` or `WorldDirectory` in the feature folders.
4. Prove D7: every message sent over a scripted run of at least 1,200 ticks that uses these features is identical before and after.

## Constraints

- No behaviour change (ADR-111 D7): the same packets in the same order, the same saved records, the same tick order, no new lock and no new allocation in the tick or frame. A defect found on the way is listed in the PR, not fixed in it.
- Wrong result: a new class that receives `AuthoritativeWorld`, `WorldDirectory` or `MultiplayerSession`, or a wide interface that mirrors one of them, and reaches back through it. That moves text, not responsibility.
- One commit per extracted feature, each building with its tests green, so the review can follow it. Move code first and change it only where the new boundary needs it.
- Leave `AuthoritativeWorld.cs` and `AuthoritativeWorld.TickAndAoi.cs` otherwise untouched, so the parallel prompts merge easily.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The eight partial files are gone, or the PR says what is left in one and why.
- [ ] The PR has a table of feature, class, interfaces used, fields owned and lines, and the size of `AuthoritativeWorld` before and after.
- [ ] Both guards fail when their rule is broken.
- [ ] Existing tests pass with no changed expectation; changed construction code is listed.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- World boss, farming, pets, defence, quests, creative, duels, war, parties (prompt 79).
- Combat, inventory, building, the tick (prompt 80).
