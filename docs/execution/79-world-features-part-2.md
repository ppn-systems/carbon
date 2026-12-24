# 79 — Move the world's own features into classes

> **Type:** refactor
> **Scope:** `server/world`
> **Depends on:** 74, 77; 71 for the world boss, farming and defence only; 80 and 82 run in parallel
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `engine/**` where a pure rule moves to its domain module (ADR-111 D4)
> - `server/Carbon.Host/**` only where composition needs the new type
> - `docs/architecture.md`
> - `tests/server/**`, `tests/engine/**`, `tests/architecture/**`

## Context

ADR-111 decides the shape; read it and `docs/architecture.md` first. This prompt takes the features that belong to the world: world boss, farming, pets, base defence, prop regrowth and guild war.

## Findings

- Verified: prompt 77 extracted eight features. `docs/architecture.md` describes the pattern, and `RiftService`, `TreasureService` and `WeatherService` show it.
- Verified: `AuthoritativeWorld.WorldBoss.cs`, `.Farming.cs`, `.Pets.cs`, `.Defence.cs`, `.PropRegrowth.cs` and `.GuildWar.cs` hold about 3,300 lines. `WorldBoss/`, `Farming/`, `Pets/` and `Defence/` already hold parts of these features, such as `BossClaim`, `FarmPlotBook` and `DefenceGrounds`.
- Suspected: monsters killed in a battle, by a pet or as the event boss reach these features through branches in the shared kill path; each becomes one narrow call that the feature serves.

## Tasks

1. Each of the six features is a class that owns its fields and state, called at the same point of the tick as before. Take pets, prop regrowth and guild war first; the other three wait until prompt 71 is on `master`.
2. Reuse the interfaces in `World/Hosting/`. Add one only for a need none of them covers, named after what it does, and list it in `docs/architecture.md`.
3. Take the files that are gone off the guard's list in `WorldCompositionTests`. The guard on constructor parameters holds without a new exception.
4. Prove ADR-111 D7: extend the script of `WorldMessageStreamTests` to these features on `master` first, then show the transcript identical before and after over at least 1,200 ticks.
5. Prove that no statement was lost: list every statement of the old files that exists nowhere in the new ones, after normalising whitespace, `this.` and renamed fields and types, and explain or restore each. Prompt 76 dropped one line in such a move and no test noticed. Give the count and the explained ones in the PR.

## Constraints

- No behaviour change (ADR-111 D7): the same packets in the same order, the same saved records, the same tick order, no new lock and no new allocation in the tick or frame. A defect found on the way is listed in the PR, not fixed in it.
- Wrong result: a new class that receives `AuthoritativeWorld`, `WorldDirectory` or `MultiplayerSession`, or a wide interface that mirrors one of them, and reaches back through it. That moves text, not responsibility.
- One commit per extracted feature, each building with its tests green, so the review can follow it. Move code first and change it only where the new boundary needs it.
- Two sibling prompts edit `AuthoritativeWorld.cs`, `AuthoritativeWorld.Features.cs`, the guard list and `docs/architecture.md` at the same time. Touch only the lines your features need there, keep the existing order, and merge `origin/master` after each feature.
- A small partial file whose content is only forwarding goes into `AuthoritativeWorld.Features.cs`; do not make a class that owns nothing.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The named partial files are gone, or the PR says what is left in one and why.
- [ ] The PR has a table of feature, class, interfaces used, fields owned and lines, and the size of `AuthoritativeWorld` before and after.
- [ ] Existing tests pass with no changed expectation; changed construction code is listed.
- [ ] The number of identical transcript lines is given, with the two commits compared.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Player features (prompt 80).
- Combat, creatures, inventory, building and the tick (prompt 82).
