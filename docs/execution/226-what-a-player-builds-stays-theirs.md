# 226 — What a player builds stays theirs

> **Type:** fix
> **Scope:** engine, server, desktop
> **Depends on:** none
> **ADR:** ADR-136 (new, part of this change; accepted on the owner's delegation)
> **Declared paths:**
> - `engine/Carbon.Maps/Building/**`
> - `engine/Carbon.Maps/Worlds/SkyhavenLayout.cs`
> - `engine/Carbon.Maps/Streaming/ChunkDeltaCodec.cs`
> - `server/Carbon.Application/World/Construction/**`
> - `server/Carbon.Application/World/Props/PropHarvestService.cs`
> - `server/Carbon.Application/World/Actions/PlayerActionService.cs`
> - `server/Carbon.Application/World/AuthoritativeWorld.cs`
> - `server/Carbon.Infrastructure/Persistence/**` (the schema version only)
> - `desktop/Carbon.Desktop.Networking/World/MapMutationApplier.cs`
> - `desktop/Carbon.Desktop.Abstractions/World/Construction/**`
> - `resources/localization/en.ini`
> - `resources/localization/vi.ini`
> - `tests/engine/Carbon.Maps.Tests/**`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/adr/ADR-136-what-a-player-builds-stays-theirs.md`
> - `docs/building.md`

## Context

`docs/building.md` says that only the owner and the guests they named may change a structure, and ADR-096 refused raids on houses because they make people quit. The code does not keep that word:

- **Anybody can break a stranger's chest, wall, bed or crop, through a wall.** `PropHarvestService.SwingAtWorld` strikes the structure under the cursor within four tiles and asks neither for sight nor for the owner; `ConstructionService.DamageStructure` hands `attackerId: 0UL` on, and `StructureMaintenance.ApplyDamage` refuses only pieces of a faction. Two blows of an axe empty a chest in a locked house from outside.
- **The balloon at the Overworld's spawn can be taken down for ever**, by a plain right click, for 15 logs and 7 ore. `SkyhavenLayout.PlaceStructure` writes a record only for a piece on a floor or larger than one tile; the balloon is neither, a piece without a record belongs to nobody, and `BuildPermissionTable.CanModify` lets everybody change what nobody owns. The saved chunk removes the balloon again at each start, and nobody can build a new one.
- **The town Skyhaven can be taken apart** for the same reason: about 1,100 of its pieces (floors, bridges, decks, camp fires) have no record. `BuildingService` asks `_isForbidden` only when something is placed, not for demolition, repair, packing up, the no-roof mark and placing from the hand.
- **A guest who upgrades a wall becomes its owner**: `ConstructionEngine.CompleteSite` writes the owner of the site. The host can no longer touch the own wall, also after `/untrust`.
- **Anybody can build on somebody's finished floor** (`PlacementValidator.ValidateTile` asks for the right only when a piece is replaced), and when that piece goes, `StructureMaintenance.RemoveStructure` gives the floor to its owner.
- **An operator in creative mode** is refused like a stranger when they want to clear away what somebody built.

These places were read in master, nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. They become ADR-136.

- **D1, one question.** One class in `engine/Carbon.Maps/Building` answers who may change a piece, and every change asks it: a tool's blow, taking down, repairing, packing up, replacing, cancelling a site, the no-roof mark. In this order: a faction's piece only the faction; a piece of nobody everybody; else the owner and those they trust; the owner of the floor it stands on (not that owner's guests); an operator in creative mode every piece and site of players. `BuildActor` carries whether the actor builds as an operator. The several `IsFaction`/`CanModify` pairs in `StructureMaintenance`, `PlacementValidator` and `ConstructionService` go.
- **D2, a blow is a change.** A swing at a structure carries the player, needs the same line of sight as every other order (`TileReach.IsInSight`) and the right of D1. A refused blow answers as a prop that resists does: the striker alone is told the piece's unchanged state, and the client says "Not your building" (the text it already has) at most once in three seconds. Monsters, traps and base defence stay as they are.
- **D3, nobody is a prisoner.** A player who is walled in may break the piece that holds them: a solid piece in sight and reach that stores nothing. Walled in means that the tiles they can walk to from their own, with every door counted as open, are a closed area of at most `RoomDetector.DefaultMaxRoomTiles`, and no ladder, cave mouth or portal lies in it. Rock and walls close the area, trees and boulders do not. It is asked only after a stranger's piece was struck, never per tick.
- **D4, the floor keeps its owner.** On a floor of another owner only who has the right may build. `StructureRecord` remembers the owner of the floor beneath (`FloorOwnerId`, 0 without a floor), and the floor goes back to them. A `DefenceRuin` remembers it too. The chunk format rises by one, the schema version by one from master's number at your last merge; old worlds are refused as always (ADR-119). The client does not need the new value: it stays off the wire.
- **D5, an upgrade changes the piece, not the owner.** A site that replaces a piece belongs to that piece's owner from the first moment (to the builder when nobody owned it), so the host can cancel it and the finished wall is the host's. The materials come from whoever builds.
- **D6, the world's own pieces have an owner.** `SkyhavenLayout.PlaceStructure` writes a `StructureOwners.Village` record for every tile it places, the balloon included. No second way to say "generated".
- **D7, a world without building refuses every building order in one place**, placing from the hand included; opening a door is not building.

## Tasks

1. Tests first, red on the old code: a stranger outside a closed house strikes the chest behind the wall twice, it stands with its goods; the same without a wall between; the balloon and a floor of Skyhaven resist demolition, a blow, packing up and the no-roof mark; a guest's stone wall over the host's wood wall is the host's, also after `/untrust`; a stranger's torch on the owner's floor is refused, a guest's torch taken away leaves the owner's floor; an operator clears a stranger's wall and site.
2. The class of D1 with its own unit tests (a table: who asks, whose piece, whose floor, answer), then its callers.
3. D3 with tests on the grid: four walls, walls and a cliff, a house with a door, a cave with a ladder, a room of more tiles than the limit, a chest among the walls.
4. D4 and D5 with a save and load, and a base defence battle that rebuilds a guest's piece on the host's floor.
5. D6, D7. The fingerprints of generated structures that change are re-pinned once, with the reason.
6. ADR-136 with the alternatives (breakable by anyone as today; land claims, refused because a ring of torches would claim land), `docs/building.md`, texts.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once, in the domain; a class takes in its constructor only what it calls; more partial files are not a split. No compatibility with older versions.
- The world tick and a swing allocate nothing in steady state; D3 uses the scratch of `RoomDetector`.
- No packet changes and no new package. Zero warnings, no suppression.
- Tests that break a stranger's piece today build it as the striker's own or as nobody's; each changed assertion is listed with its reason.
- Not here: closed ground at villages, blueprints that block others, frames that are never finished, the no-roof mark on clients, goods picked up through walls. Prompt 227 follows on the same files.
- Beside this prompt may run every other prompt but 218. 164 changes constructors in the same files: its lines win.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, an allowlist, a fixture) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The tests of task 1 were red on the old code; the pull request shows their messages.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] `git grep -n "attackerId: 0UL" server` finds nothing, and outside the class of D1 no code asks `CanModify` about a structure (doors, chests and furnaces, which are used and not changed, may; list them).
- [ ] The live client test that builds and takes down still passes, and a live or world test shows the message of D2 once for three blows.
- [ ] `docs/building.md` says who may change what, what a walled-in player may do and what an operator may do.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/engine/Carbon.Maps.Tests/Carbon.Maps.Tests.csproj -c Release
dotnet test tests/server/Carbon.Host.Tests/Carbon.Host.Tests.csproj -c Release --filter "FullyQualifiedName~Construction|FullyQualifiedName~Build|FullyQualifiedName~Defence|FullyQualifiedName~Chest|FullyQualifiedName~TownHub"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Opening a stranger's door by hand stays possible; the owner of the project decides that.
- Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
