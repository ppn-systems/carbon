# 82 — Split combat, creatures, items, building and the tick out of the world

> **Type:** refactor
> **Scope:** `server/world`
> **Depends on:** 74, 77; 71 for saving in `.TickAndAoi.cs` only; 79 and 80 run in parallel
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `engine/**` where a pure rule moves to its domain module (ADR-111 D4)
> - `server/Carbon.Host/**` only where composition needs the new type
> - `docs/architecture.md`
> - `tests/server/**`, `tests/engine/**`, `tests/architecture/**`

## Context

ADR-111 decides the shape; read it and `docs/architecture.md` first. This prompt takes the core that every feature uses: inventory and loot, economy, enchanting, mending, sockets, props and building, creatures, combat and skills, and what replicates the world to its players.

## Findings

- Verified: prompt 77 extracted eight features. `docs/architecture.md` describes the pattern, and `RiftService`, `TreasureService` and `WeatherService` show it.
- Verified: `AuthoritativeWorld.WorldPropsAndBuilding.cs`, `.InventoryAndLoot.cs`, `.CombatAndSkills.cs`, `.Creatures.cs`, `.Economy.cs`, `.Enchanting.cs`, `.EnchantMending.cs`, `.Sockets.cs`, `.Auction.cs`, `.Mail.cs` and `.GuildVault.cs` hold about 3,400 lines; `.TickAndAoi.cs` holds 1,088 and mixes the step order with area of interest, saving and dispatch.
- Suspected: the kill of a monster is the busiest crossing: rewards, loot, quests, achievements, parties, pets, boss, battle, tower and rift hang on it. Keep the order in which they run today.

## Tasks

1. Each area is a class that owns its fields and state. `AuthoritativeWorld` keeps the lock, the step order, entering and leaving, and the ports; area of interest, saving and dispatch leave `.TickAndAoi.cs`. Take enchanting, sockets, economy, inventory and building first, and combat and creatures last, when most of prompts 79 and 80 may have merged.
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

- World features (prompt 79).
- Player features (prompt 80).
- `WorldDirectory`.
