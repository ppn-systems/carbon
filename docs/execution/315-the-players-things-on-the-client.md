# 315 — The player's things on the client

> **Type:** refactor (and three small faults, D5, D9 and D10)
> **Scope:** desktop
> **Depends on:** part 1: none; part 2: part 1, 302 part 1, 169
> **ADR:** none (ADR-016, ADR-020, ADR-046, ADR-092, ADR-102 D7, ADR-111 D6 and ADR-136 keep their rules)
> **Declared paths:**
> - Part 1: `desktop/Carbon.Desktop.Networking/Player/Inventory*.cs` and new files beside them, `Session/{RefusalNotices,PacketOutbox}.cs`, `Session/ItemSlotColumns.cs` (or one new file beside it)
> - Part 2: `desktop/Carbon.Desktop.Networking/World/{BuildingSession,MapMutationApplier,ConstructionSession}.cs` and new files beside them, `Session/ReplicatedWorld.cs`, `desktop/Carbon.Desktop.Abstractions/World/Construction/**`, `desktop/Carbon.Desktop.Rendering/World/Structures/StructureNeighbours.cs` (one list, D8)
> - Both: `desktop/Carbon.Desktop.Abstractions/World/{IGameplayController,InventoryActionPolicy}.cs` and one new interface per part beside them, `Session/MultiplayerSession*.cs`
> - Both: `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/{ServerAuthorityTests,MultiplayerSessionPartsTests}.cs`
> - Caller edits only: `desktop/Carbon.Desktop.Networking/Player/{ActionSession,GrowthSession,LocalStatsSession,LocomotionSession,MovementSession,OwnActs}.cs`, `Crafting/**`, `Commerce/LuckyWheelSession.cs`, `World/{WorldEntrySession,ZoneWorldSession}.cs`; the files under `desktop/Carbon.Desktop`, `desktop/Carbon.Desktop.Hud` and `tools/screenshots` that call a request D4 or D6 moves

## Context

**`InventorySession` (613 lines)** is the bag, and what everybody else needed near the bag:

- the kept state: the slots, the selected slot, the copy the HUD reads without a lock, the seconds a perishable has aged since. Twelve classes take the whole session, seven of them only to read the slots, the selected slot or whether the bag has arrived;
- reading the whole bag from the server into a second container, pushes included, and asking again until it is complete;
- nine requests. Four of them repeat "is it there, take its id under the lock, take a number, send";
- where a quick move and a split go to. The split's rule is in `InventoryActionPolicy`, the quick move's is here, behind two tests that reach for it;
- the news of what was gained, a setter (`Loaded`) that also changes what counts as news, and the notice of an item that broke;
- the number of the next item request, which the forge and the lucky wheel come here to fetch, and whether a respec elixir is in the bag, which only `GrowthSession` asks.

**`BuildingSession` (494 lines, 13 constructor parameters)** sends eight requests (one of them, `/trust`, waits for its answer), says why it holds one back, previews a placement, passes markers on to `ConstructionSession`, works out how cosy the room is, and holds a rule of reach for `ActionSession`. One order and a drag of many write the same five checks twice. To learn whether one tile has an open frame it copies all markers into a list, for each tile of a drag.

**`MapMutationApplier` (470 lines, methods of 8 to 10 parameters)** changes the client's map from three kinds of news (a prop, a piece, a chunk that was asked for again), decides which chunks are drawn again, and tells the hero that the tool is too weak or the house is not theirs.

- What makes a mesh change and how far (picture, border of a room, support of a roof, run of a bridge) is worked out once for a push and once for a refresh.
- The four lists of changed chunks are cleared together at three places in two classes. Which maps a tile touches stands twice: `QueueMapAround`, and by hand in `ApplyStructureChanged`, which adds a chunk twice and leaves out the diagonal at a corner.
- The kinds of site that walls and doors turn towards are listed here and again in `StructureNeighbours`.

Rules that stand several times beyond that: an item is built from a packet in the snapshot, in `InventorySlotApplier` and in `ItemSlotColumns`; "the hero is in the world and the link is up" is a private `CanSend` in five sessions (these two, `ActionSession`, `GrowthSession`, `ForgeSession`).

`IGameplayController` has 43 members, and `MultiplayerSession` passes 17 of them on to these two sessions one by one. `MultiplayerSessionPartsTests` counts them and names the way out: an interface per feature, handed out by one property, as chests and furnaces already do.

Three faults a player meets (by reading; show each in task 2):

- **A destroy that is refused says nothing.** The server answers Conflict when the slot holds something else by now, and refuses while a trade has the bag frozen. `RefusalNotices.ActionOf` names every request of the bag except `DestroyInventoryItem`. The player confirms the question, and the item stays without a word.
- **A wall comes down that still stands.** `TryDemolishStructure` is the only request that acts without a link: it removes the piece from the client's own map, whoever it belongs to. The player sees it gone, and it stands again when the link is back and the chunk was sent. The server never heard of it.
- **"Taking down 40%" over bare ground.** Sites come again with their chunk (`ReplaceChunkSites`); a deconstruction is known from pushes only. Whoever walks away, or loses the link, before the push that ends it keeps the pulsing frame until they leave the world.

Looked for and not found: the bag is asked for until it is complete, keeps the old one on screen meanwhile, and is emptied for another hero; the answer to `/trust` ends after 5 s at the latest.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, two pull requests** from two branches, `[exec/315]` part 1 the bag (D2 to D5, D11, D12), part 2 building and the map (D6 to D12). Each is complete by itself and the work of one session, whose first message names the part; without one, do the first that is not on master.
- **D2, the bag is a class of its own**: slots, selected slot, published copy, the ageing between two updates, whether it has arrived. It is told "this slot is now", "this is the whole bag", "it is being asked for again", "forget it". A change ages, writes and publishes in one step; nobody outside calls publish. Who only reads takes this class and not the session.
- **D3, the parts around it**: the filling (request, second container, asking again); the news of what was gained, which takes its catalogs and feeds by constructor and is told when the bag has arrived, instead of a setter that does it; the requests; `InventorySession`, which keeps the two packets and hands them on. The quick move's target goes to `InventoryActionPolicy`, over `ItemRules`. The elixir is asked where the respec is requested. The number of the next item request is not the bag's: a small class that the three senders share (the server reads it nowhere, but the wire keeps it).
- **D4, requests have their own interface.** The nine of the bag leave `IGameplayController` for one interface, implemented by the class that sends them and handed out by one property; the names of the methods stay. `MultiplayerSession` loses the forwards, and the guard's number goes down.
- **D5, one reader of an item from the wire** for push, snapshot and columns, and one answer to "can a request go", in `PacketOutbox`, for all five sessions (its `Ready` does not ask whether the link is up, and stays as it is for the others). The upgrade level is taken as the server sends it, as the columns do; with that the two allowlist entries for `ItemEnhancementPolicy` go. A refused destroy gets its row in `RefusalNotices` and uses the texts that exist. A refused hotbar slot stays silent: only a dead hero gets one.
- **D6, building in parts**: the requests, behind their own interface like D4, where one order and a drag share their checks in today's order; what the client judges before it asks (tool, a frame taken up by hand, the boss's ground) without notices of its own; `/trust` with its wait and its answer; the comfort of a room; the markers with the preview (`ConstructionSession`), which take the packet themselves. `BuildingSession` goes, or is one of these. Whether a tile lies in an open frame is asked of `ConstructionMarkerBook`; its two counters and `CoversSite`, which only tests call today, are used by this or go. The reach of a placement is a `ThingReach` of the engine if `ClientReachTests` stays green with it.
- **D7, the changed chunks are one class** owned by `ReplicatedWorld`: whole chunks, maps, meshes, tiles. It adds a chunk once, knows which chunks a tile touches with a given reach, is drained as today and is cleared by one call. Both ways to queue a map become `QueueMapAround`; the only difference allowed is no chunk twice and the diagonal at a corner.
- **D8, the map in parts**: a prop's news, a piece's news, a chunk that comes again, and what the hero is told about their own blow (weak tool, sword on wood, not your house). The first three change the map and say what changed; the fourth makes notices and numbers of it and is the only one that knows bag, tool rules and texts. What a mesh draws of a tile and how far a change reaches is one value with one rule, asked before and after by push and refresh. The kinds a wall turns towards are one list in `Carbon.Desktop.Abstractions/World/Construction`.
- **D9, nothing is torn down without the server.** Without a link the request answers false and changes nothing. Its `out` chunk goes: every caller throws it away.
- **D10, a deconstruction is shown while the client hears of it.** Its marker is forgotten when its chunk leaves the ring of `ChunkDeltaRequests` and when the hero rejoins; the next push brings it back. Sites are not forgotten there: when a chunk comes back into the ring the client names the revision it knows, and an unchanged chunk is not sent again. After a rejoin the revisions are forgotten and the chunks come whole, sites included. What a part derived from a world (room index, preview) is forgotten with that world.
- **D11, narrow constructors**: at most seven parameters for each class written here, at most five for a method (the preview and the two orders of the interfaces keep theirs), and no parameter object made only to get under the number.
- **D12, nothing else changes**: every text, the order of checks and notices, what is sent and in which order, what happens under the world's lock and on which thread, and the picture.

## Tasks

1. Before each split, on the old code, commit a recorded run in the way of `tests/desktop/Carbon.Desktop.Tests/RecordedRun/`; it passes before and after.
   - Part 1, pushes with frames between them: a push before, during and after the snapshot, one for a slot the list also names, one out of range; a list that stops half way and the next one; two stacks that age; a gain, a split and a spoiled stack; a slot told to be empty; an item that breaks; a lost link, a journey, another hero. Written down after each step: slots, published copy, whether it has arrived, notices and numbers.
   - Part 1, over `LiveWorld`: all nine requests, each once accepted and once held back by the client, with the packets the server got.
   - Part 2: a marker of every stage, one placed over a frame, a refresh that removes a site; all eight requests, held back for each reason (no tool, the boss's ground, part of a drag inside it); a tree hit, felled and grown again; a stone hit with a weak tool, near and far; a piece placed, damaged, repaired, opened, marked and gone, in the middle, at an edge and at the corner of a chunk; a refresh with a room opened, a long bridge and a chest. Written down: markers, map, the four lists, impacts, notices.
2. One test for each fault that fails on the old code. For D10: walking out of the ring and back, rejoining the same world, and a site that is still there after both.
3. Part 1: D5, then D2, D3 and D4. Part 2: D9 and D10 first, then D7, D8 and D6. Each its own commit that deletes the old code, with tests of the new class without a session where it needs none.
4. Measure before and after with `AllocationProbe`: a frame with 40 filled slots of which ten perish; 100 slot pushes; a prop hit; a door that opens. Bytes are equal or lower.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation except the two that the HUD's doubles implement (D4, D6).
- No packet, configuration or text changes. The client still decides nothing: its checks only save a request.
- Members that expect the world's lock say so (`Locked`); no second lock. What the HUD reads without a lock today stays readable without one.
- Neighbours: 302 changes what the client asks the grid about roofs, light and rooms, and the preview: start part 2 from its result and keep its questions. 169 owns the input of the windows: change only the line with the call. `RefusalNotices` gets one row and no other change.
- `PressTable`, `ButtonTable` and the doubles write names of requests down; the names stay, so the tables stay. `CharacterChangeTests` and `SessionSubscriptionTests` name every session: new ones get their line, and what a test reads by reflection follows.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

Part 1 answers for the lines about the bag, part 2 for all.

- [ ] No type this prompt writes or splits has more than 250 lines, a constructor with more than seven parameters or, but for the interfaces' own, a method with more than five.
- [ ] No class outside the bag's own parts takes `InventorySession`; `MapMutationApplier` is gone, and no class of `World/` but the one for the hero's blows names `ToolUsagePolicy`.
- [ ] `git grep -n "bool CanSend =>" desktop/Carbon.Desktop.Networking` finds at most the one in `Session/`.
- [ ] `IGameplayController` counts 35 members after part 1 and 28 after part 2, or the pull request says why not; the guard holds the new number.
- [ ] `ServerAuthorityTests` has two entries fewer after part 1; the one for `ToolUsagePolicy` moved with its line and none is new.
- [ ] The recorded runs did not change but for the lines of D5, D7, D9 and D10, each in the commit that makes it so.
- [ ] The tests of task 2 failed before the repair and pass after it.
- [ ] The figures of task 4, types and lines before and after, and what was not run are in the pull request. No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `IWorldInventoryView` and `IWorldConstructionView` (some forty readers in the HUD and the renderer); `ZoneWorldSession`, `WorldEntrySession` and `ActionSession` beyond their calls; the chests; the server, which sends no end of a deconstruction when its builder dies or leaves; how sites and walls are drawn. Faults you find: list them in the pull request, do not repair them.
