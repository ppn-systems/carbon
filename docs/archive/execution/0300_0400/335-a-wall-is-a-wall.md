# 335 — A wall is a wall, for the hand too

> **Type:** fix
> **Scope:** engine, server, desktop
> **Depends on:** part 1: 332 part 3 (the parts of the world), 202 part 3 (chests), 327 pull request 1 (`World/Construction`). 202 part 4 may run at the same time: here only the question in `FurnaceReach` changes. Part 2: 332 part 3 and 327 pull request 2 (`WorldSoundProbe`)
> **ADR:** ADR-174 (what the hand reaches), written with part 1, Accepted by delegation of the owner; it amends D2 of ADR-144 and D3 and D4 of ADR-139, which get one dated line each
> **Declared paths, part 1:**
> - `engine/Carbon.Maps/Building/{StationReach,InteractionReach,ThingReach}.cs` and new files beside them, `engine/Carbon.Maps/Streaming/*Ray*.cs`, `engine/Carbon.Maps/Streaming/*Barrier*.cs`
> - `engine/Carbon.Maps/Streaming/ChunkWorld2D.cs` (one member that hands out the rule), `engine/Carbon.Economy/Vendor/CraftingVenueRule.cs`
> - `server/Carbon.Application/World/Actors/NpcReach.cs`, `server/Carbon.Application/World/FastTravel/{ArrivalSpot,FastTravelService}.cs`, `server/Carbon.Application/World/Bounties/BountyBoardReach.cs`, `server/Carbon.Application/World/Smelting/FurnaceReach.cs`, `server/Carbon.Application/World/Inventory/CraftingVenueQuery.cs`, `server/Carbon.Application/World/Farming/HandReach.cs`
> - `server/Carbon.Application/World/Construction/{TileReach,DoorRequests}.cs`, `server/Carbon.Application/World/Shrines/ShrineService.cs`, `server/Carbon.Application/World/Loot/{GroundLootPickupService,QueuedPickupStep}.cs`
> - `desktop/Carbon.Desktop/Gameplay/Interaction/**`, `desktop/Carbon.Desktop/Gameplay/Input/{EntityPress,TalkGoalTraderPress}.cs`, `desktop/Carbon.Desktop.Networking/World/StationSession.cs`, `desktop/Carbon.Desktop.Hud/Windows/{StationWindowReach,StationNpcReach}.cs`, `desktop/Carbon.Desktop.Hud/Crafting/CraftingStationProbe.cs`
> - `resources/localization/{en,vi}.ini` (the lines of D7), `docs/world/building.md`, `docs/gameplay/economy.md`, `docs/world/villages-and-traders.md`, `docs/world/travel-and-shrines.md`, `docs/adr/{ADR-174,ADR-144,ADR-139}-*.md`
> - Caller edits only: `server/Carbon.Application/World/Storage/**`, `server/Carbon.Application/World/Mail/MailWorldService.cs`, `server/Carbon.Application/World/Inventory/InventoryService.cs`, `server/Carbon.Application/World/AuthoritativeWorld.cs`, `server/Carbon.Application/World/Hosting/Composition/**`, `desktop/Carbon.Desktop.Hud/Windows/*Window.cs`, `desktop/Carbon.Desktop.Hud/Trade/TradeRestock.cs`, `desktop/Carbon.Desktop/Gameplay/Automation/*.cs`, and every other file that reads a constant of `StationReach`
>
> **Declared paths, part 2:**
> - `engine/Carbon.Maps/Streaming/PropEditing/**`, `engine/Carbon.Maps/Building/Construction/ChunkConstructionEnvironment.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Passes/AimPass.cs`, `desktop/Carbon.Desktop.Rendering/World/Actors/ActContactEffects.cs`, `desktop/Carbon.Desktop/Gameplay/Audio/WorldSoundProbe.cs`, `desktop/Carbon.Desktop/Scenes/WorldSceneTelemetry.cs`
> - `desktop/Carbon.Desktop/Gameplay/Interaction/ShrineInteraction.cs`
>
> **Both:** `tests/engine/**`, `tests/server/Carbon.Host.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**`

## Context

"May I use this from where I stand" is asked in many places, and the answer depends on whom one asks. Followed through the code on master 8782eb21e, not played:

| Thing | What the server asks | What the client asks |
|---|---|---|
| anvil, workbench, stove, chest, furnace, guild vault, mailbox | 5 tiles (mailbox 3), walls and doors (`StationReach`) | the same; the window of the vault asks distance alone |
| tier of a repair at an anvil or workbench | 5 tiles, walls and doors | 5 tiles, **nothing between** (`StationSession.GetRepairStationTier`) |
| a person: trade, quest, teaching, tower, rift, festival, wheel, auction, smith, shrine keeper | 175 units, **nothing between** (`NpcReach`) | the key: walls and doors; a click, the smith, the recipe and the open windows: nothing between; a click on a trader is sent from anywhere |
| bounty board, waystone, balloon, cave mouth | 4.5 tiles, **nothing between** | walls and doors |
| door, shrine, a drop picked up | distance and sight (`TileReach`, ADR-144): rock, steps, trunks **and every solid piece of furniture** | walls and doors |
| farm plot | 3 tiles, **nothing between** (`HandReach`) | the same |
| a bed or waystone one arrives at | 3 tiles, walls and doors (`ArrivalSpot`) | |

What a player meets:

- **Through the rock.** Walls and doors are all that `StationReach` knows. A chest, an anvil or a furnace is used through the rock of a cavern, and from the top or the foot of a cliff. A traveller can be put down on the wrong side of a step or behind rock, though ADR-139 D3 wants them beside the bed.
- **Through a house.** A person, a board, a waystone and a plot are used through a wall by a click, or by a client that does not ask itself. The key does not offer them.
- **A key that does nothing.** Behind a table, a shelf or a chest a drop, a door and a shrine are offered to the key, and the server refuses, because to a blow such a piece is an obstacle.
- **A repair that is offered and refused**: the window counts an anvil behind the wall.

In `StationReach` a search over up to 625 tiles runs before a straight walk over the tiles. The walk refuses all that the search refuses, but for one who stands in an open doorway and looks through a second one. The other rule (sight, `SightBarrier`) stands in `Streaming` since ADR-144, with rock, void, steps, cut corners and decks.

On the client, in the same places:

- **A sapling shows green where the server refuses it.** `AimPass` draws the ghost of a kit by the rule of the server (`PlacementRule`); that part is right. Only for a held sapling it judges by a list of its own. This knows neither which ground grows a tree (the floor of a cavern does not), nor a building site, nor a prop one walks over or that lies broken. `TreeTending.TryPlantTree` refuses all of them.
- **Looking at the ground makes it.** `AimPass`, `WorldSoundProbe`, `ActContactEffects` and `WorldSceneTelemetry` read with `GetTileAtWorld`, which generates a missing chunk in the frame, without what the server knows of it. `TryGetPropAt` does the same; `ShrineInteraction` calls it for each tile around the hero, and `HasGrowingTreeAt` is made of it, so also `ChunkConstructionEnvironment`, whose comment says that validation never generates a chunk.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, two pull requests** from two branches, `[exec/335]` part 1 (D2 to D8) and part 2 (D9, D10). Each is complete by itself and the work of one session, whose first message names the part; without one, do the first that is not on master.
- **D2, a hand reaches what is in its room and on its level.** Between the player and a thing stand: rock and the void, a wall, a door, and a step in height. **What only stands about does not**: furniture, stations, trunks and boulders. One walks around them, and a refusal there would only annoy. Water does not either. This is a third rule beside sight and way; blows, shots and casts keep sight.
  - An open door counts as a wall, as today (`ChestServiceTests` holds it), but for who stands in an open doorway.
  - Decks and cut corners count as they do for sight, from the same code.
- **D3, the thing's own tile is never in its way.** The line goes from the player to the nearest point of the thing's tile and ends as it enters. The step into that tile counts, the rock, wall or door on it does not. So whoever stands on one of the four sides of a thing on the same level always reaches it, in a corner, at a cliff or in a wall. The nearest point of a tile that lies across is its corner, where four tiles meet: the line passes if one of the two tiles beside that corner is open, whatever the rounding says, and two walls that meet there are closed. That point lies on the edge, so hand the thing's tile over and do not read it from the point. A person or a drop is judged by the tile they are on. The flag `allowTargetBarrier` goes.
- **D4, one class in `engine/Carbon.Maps` answers**, handed out by the world, for the server and the client: a tile within a `ThingReach`; a point within a radius; the nearest intact piece of some kinds within a reach. It uses the tile walk of the ray, without its trunks, with a barrier of its own as a value type. It loads nothing and allocates nothing. `StationReach` is deleted, with its search and its second walk. Its distances, and the 84 units of a pickup that stand on both sides, move to `InteractionReach`. No distance changes.
- **D5, every row of the table asks it**, on both sides, a window that stays open with the slack it has today. "A piece of this kind at the named tile or beside it" stands once, not in `FastTravelService` and in `BountyBoardReach`; the tile it finds is the one judged. A pickup by a pet or in passing asks the same as one by hand.
  - Filling a can at the water keeps its distance alone; water is no thing on a level.
  - Chests that craft and build draw from (ADR-123: 8 and 16 tiles) are not walked up to and stay. So do orders to build and blows at pieces, which stay with `TileReach`; what only doors, shrines and pickups used of it goes.
- **D6, one arrives in the same room and on the same level**: `ArrivalSpot` asks the rule from the bed or the waystone, still loads the chunk first, and keeps its order of tiles and its way out when there is none.
- **D7, what a player is told.** The key and the click offer only what the rule grants; a click on a trader still asks the server from anywhere, as today (`TraderPress`, held by `TalkGoalTraderFar` in the press table), so the refusal is told. No new status and no wire change. Where a request is refused all the same, "too far" is wrong in front of a wall: the texts for out of range in `[refusal]`, `[repair]`, `[trade_basket]`, `[bounty]` and `[farm]` say that it cannot be reached from here. Example: "You can't reach that from here." / "Không với tới được từ đây."
- **D8, nothing in the world becomes unreachable.** Task 3 is the judge. If a generated thing loses its last place to stand, or can only be used after a jump, the rule is wrong there: correct the rule with the smallest exception that names its reason in ADR-174. Do not move the thing; no generated tile and no `GeneratorVersion` changes.
- **D9, a planting is judged by one question** in the engine that changes nothing and answers with a `PlantOutcome`. `TryPlantTree` asks it under its lock, and `AimPass` asks it for a held sapling, whose own list goes. The highlight of a tool stays. The arrival ground is known to the server alone and stays out.
- **D10, a frame never makes ground.** On the client, tiles and props around the hero are read without loading a chunk. Where the chunk is missing, a tile is the sample and a prop is none. `HasGrowingTreeAt` loads nothing; what is then said twice in `HasSolidProp` of the environment goes. `ArrivalSpot` and the search for the ground of a boss keep the reading that loads: they need it. So does the news of a changed prop (`ZoneWorldSession.ApplyMapPropChanged`), which must also find a fallen one, and the blow in `ActionSession`: leave both.

## Tasks

Part 1:

1. On the old code, a table test in the engine over a small world made by hand: a thing in the open; behind a wall, a corner of two walls, a closed door, an open door, two open doors in a row; behind rock; on a ledge and below it, straight and over a cut corner; across a deck and beside it; behind a table, a trunk, a boulder, water; on a tile of rock and in a wall. Each case for a tile and for a point. Write down today's answers of `StationReach`, `TileReach` and distance alone; then the wanted column, which is D2 and D3.
2. In the host tests, red today: a chest and an anvil through cavern rock and from the foot of a cliff; a person, a board and a plot through a house wall. Green after: a drop and a door behind a table. A traveller to a waystone on a ledge stays on the ledge. In the desktop tests: a repair at an anvil behind a wall; and one table over all rows of Context that puts hint, click, window and server side by side, on the same world.
3. A test over generated worlds, seeds 1, 2, 777 and 1337: villages of all four styles, cavern pockets with their crypts, cave mouths and exits, waystones and boards. For each thing a player uses, and for each person's home tile, there is a walkable tile on the thing's side, reached on foot from the street, the door or the arrival tile, from which the rule says yes. Count the pairs of tile and thing within distance before and after, by what stands between; put the counts in the pull request. Run it on the old rule first, where it must pass.
4. D4 with its callers in the engine, then D5 by row, then D6 and D7. The commit that moves the last caller deletes `StationReach`.

Part 2:

5. Tests first: a sapling aimed at the floor of a cavern, a site, a bush, a stump, a cleared stump and good ground, the colour beside the answer of `TryPlantTree`; and a frame with aim, steps, an act and the key hints at the edge of the loaded ground, after which the number of loaded chunks is the same. Then D9 and D10.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, finished prompts lie in `docs/archive/execution/`, and `docs/screenshots/` holds only a small set of pictures the documents show. Older pictures named here are read with `git show 90913d12d:<path>`. The pictures of this work are for the review: commit them under `docs/screenshots/<this prompt>/`, link them in the pull request by commit, and delete them again in the last commit, so that none stays on `master`. A picture that a document shows is replaced under its own name.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once. Constructors with at most seven parameters.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation. A new member of `IWorldPhysics2D` is not needed: nobody who holds only that asks for a hand.
- 332 renames what this prompt names in `Streaming` and `Building`: take its names. Its fingerprints do not change.
- 0 bytes per question; the key hints of a frame in a full village cost no more than before.
- Open branches change `AuthoritativeWorld.cs`, `StationParts.cs`, `World/Storage` and some of the windows: change only the line with the question. Merge master before the last commit and search again for the old name.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Part 1: `git grep -nwE "StationReach|allowTargetBarrier" -- '*.cs'` finds nothing, and the wanted column of task 1 holds.
- [ ] Part 1: every row of the table in Context has a test behind a wall, behind rock, at a step and behind a table, in which server and client, where the client asks, give the same answer.
- [ ] Part 1: task 3 passes, and its counts show that every pair lost has rock, the void, a wall, a door or a step between.
- [ ] Part 1: the number of an allocation test for the new class is 0, and the time of a refresh of the key hints is in the pull request, old and new.
- [ ] Part 2: `git grep -nE "GetTileAtWorld|\.TryGetPropAt\(" -- desktop`, or the names 332 gave them, finds only the two calls D10 leaves.
- [ ] Part 2: the highlight of a sapling is green exactly where `TryPlantTree` answers `Planted`.
- [ ] Each test of tasks 2 and 5 that was red on the old code is named with its message.
- [ ] ADR-174 has the table of Context with one rule in it. No existing assertion got weaker, except one that held a use through rock or a step, named in the pull request.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Any distance. The reach of tools, of placing and of blows, and that a kit from the hand needs no sight. Sight and way of ADR-144. Where a drop falls (327). The arrival ground on the client. The look of the ghost and the highlight. Faults you find: list them in the pull request, do not repair them.
