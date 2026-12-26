# 311 — Small faults of the world

> **Type:** fix
> **Scope:** engine, server, desktop, tools (one README)
> **Depends on:** pull request 1 of 303 (merged), and not at the same time as pull request 2 of 303
> **ADR:** none (ADR-019, ADR-031, ADR-049, ADR-078, ADR-088 and ADR-104 keep their rules; D1 does what ADR-049 already says)
> **Declared paths:**
> - `engine/Carbon.Maps/Navigation/TileWalkabilityGrid.cs`
> - `engine/Carbon.Creatures/Pets/PetRoster.cs`
> - `engine/Carbon.Items/Creative/**`
> - `server/Carbon.Application/World/Commerce/**`
> - `server/Carbon.Application/World/Treasure/**`
> - `server/Carbon.Application/World/Players/DepartureCleanup.cs`
> - `server/Carbon.Application/World/Creative/CreativeHand.cs`
> - `server/Carbon.Application/World/Pets/{PetKeeper,PetStep}.cs`
> - `desktop/Carbon.Desktop.Networking/Session/RefusalNotices.cs`
> - `desktop/Carbon.Desktop.Networking/Player/TreasureSession.cs`, `desktop/Carbon.Desktop.Abstractions/World/Treasure/**`
> - `desktop/Carbon.Desktop.Hud/Treasure/TreasureTrackerWidget.cs`
> - `tests/engine/{Carbon.Maps.Tests,Carbon.AI.Tests,Carbon.Creatures.Tests,Carbon.Items.Tests}/**`, `tests/server/Carbon.Host.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/{monster-ai,treasure,pets,death-and-leaving}.md`, `tools/audit/README.md`
> - caller edits only, another branch moves the composition: `server/Carbon.Application/World/AuthoritativeWorld.cs` or, if they are on master by then, the files of `server/Carbon.Application/World/Hosting/Composition/**` (constructor arguments)

## Context

Six small faults, each followed through the code on master b0e53a7c1. They have nothing in common but their size: each is one rule in the wrong place or one answer nobody gives.

- **A step beside a deck hides and holds.** `TileWalkabilityGrid.GetWalkability` knows the deck of a bridge, `CanTraverse` does not: it compares the height of the ground beneath. Where the bank is higher than the water, or a bridge leads up a step, `WorldCollision.Raycast`, which asks it, reports a hit at the edge of the deck: a monster on the bank does not see the hero on the bridge, blows and shots stop there, and a pickup is refused. A land monster finds its path over one step all the same, because `AiActorTerrain` gives it the grid of one who jumps; over two steps, and for a walker's grid over one, the path search answers `Unreachable`. `WorldCollision` lets every body pass that is not bound to water, because there a step counts for nothing on either side of a deck, and `Confinement` says the same for rooms. ADR-049 promises it for `CanTraverse` too ("or an explicit bridge/structure ramp allows stepping"). The same call is asked by `WorldCollision.ResolveHighGroundCliffLips` (303 moves it and the ray into classes beside `WorldCollision`), so today the lip of a high bank also pushes back whoever wants to step south from it onto a deck.
- **Gold of the dead lands where nobody can stand.** `EconomyService.DropDeathGold` throws each pile 10 to 30 units in a random direction and asks nothing. A tile is 32 units wide, so beside rock, a wall or a cliff a pile is drawn inside the rock, or lies a step below or round a closed corner, where the pickup refuses it for want of a clear line.
- **A won treasure is forgotten.** `TreasurePrize.TryWinLocked` waits while the bag is locked (a trade, a duel, a mail, auction or vault request in flight). The guards may fall in that time without the hunter's hand: to a friend, or to a wound that bleeds. If the hunter then leaves the world, `RunningHunts.LeaveLocked` removes the hunt and the stored row stays: they must dig and fight again for what was won.
- **A dig that is refused says nothing.** The Dig button is grey while digging but still takes the click, and it does not turn grey while the guards stand. Each click starts the spade on the own figure again, and the server answers `Conflict`. With the bag locked it does the same. `TreasureSession.SendAsync` speaks only of `RateLimited`.
- **A full bag in creative mode.** `CreativeBag.TryAdd` throws away what `InventoryDraft.Add` could not place. With no room at all the answer is `Ok`, nothing changes, and the player clicks on. The client would say nothing to another answer either: `RefusalNotices.ActionOf` does not know `CreativeSpawnItem`.
- **A pet sent home stays knocked out.** `PetKeeper.SettleLocked` asks `TryRecover` of the active pet only. One that was knocked out and then dismissed, or changed for another, stays at 0 health; the stable shows "Knocked out" for as long as nobody summons it, though `docs/pets.md` promises it back after three minutes.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a deck has no steps.** In `CanTraverse` the comparison of heights is left out when the tile one leaves or the tile one enters carries a deck, for every mask that is not bound to water; a water creature swims beneath as today. That the tile must be open and that no corner is cut stays, and is still asked first. The rule stands in the grid, so the path search, the lip and the ray get it by the same call; none of them gets a second copy. `CliffJump` stays as it is: a land monster still hops over a single step, also beside a deck.
- **D2, gold falls where the fallen could have stepped.** A pile lies where it was thrown if the ground lets a swimmer step there from the tile of the body (`CanTraverse` with the mask of a swimmer on the ground, not in a jump; a throw reaches the next tile at most), else at the body's feet. The number of random draws, the split, the claim and the sum stay. Only the gold of the dead; the loot of a monster, a chest or a treasure falls as today. `EconomyService` gets at most this one parameter; it has six. It must be `ChunkWorld2D.NavGrid` itself: `ForTerrainMask` gives a grounded swimmer the grid of a walker.
- **D3, a hunt that is won is paid when the hunter leaves.** Won means guarded and no guard left. Then the leaving does what the win does: the payment in the ledger, the deed, the flush. What drops lies at the site, claimed by the character as always, and waits its usual time. The class that pays stays the only one that knows how; the departure asks it and `RunningHunts` learns nothing of prizes. When `DepartureCleanup` runs, the trade or duel is over and the player is off the list, so the lock of the bag no longer answers for them; the prize never touches the bag, and the deed goes to the achievement ledger, not into the record that is already taken. A hunt whose guards still live leaves as today, and so does one whose guards were sent off. While the hunter stays, the win waits for the bag as today.
- **D4, a dig is asked once and a refusal is said.** While the last word of the server is `Digging` or `Guarded` the client sends no dig, starts no act, and the button is grey in both; Give up works as today. Whether a dig can be asked is said once, by `TreasureView`; session and widget ask it. Any other refusal of a request on the tracker, not only one that came too fast, is said with the text `refusal.forbidden` ("You cannot do that right now"). `Ok` and a lost reply say nothing, as today. The act still starts at once (ADR-135).
- **D5, nothing fits, so nothing is `Ok`.** An add of which not one unit finds a place answers `OpStatus.InventoryFull`; an unknown item stays `Invalid`. If a part fits, it goes in and the answer is `Ok`, as today. `CreativeBag` says which of the three it was; the hand does not find out by counting. The client says refusals of `CreativeSpawnItem` like those of any other request, through the general texts that exist, `refusal.bag_full` among them.
- **D6, every pet of the stable gets well by itself.** When its wait is over it is whole again, whether it is chosen or not, on the tick. Which pets are due is asked of the roster; `TryRecover` stays the one rule. The owner gets one status with `PetResult.Recovered` and the character is saved. A dismissed pet that is hurt but not knocked out does not heal; that stays.
- **D7, `tools/audit/README.md` names who does what.** `DeadCodeAudit` and `AuditRun` are given their input: `Program` calls `SolutionLoader` in the one and `SourceTree` in the other. Correct the two lines, nothing more.
- **D8, nothing else changes**: no packet, opcode, status value, stored form, text or number.

## Tasks

1. The tests first, each red on today's code for the reason named above; keep the output of that run for the pull request.
   - D1, `TileWalkabilityGridTests` and `GridPathfinderTests`: from a high bank over a deck to the other bank, and up a step beneath a deck, both ways, straight and diagonal; a path of a walker's grid over one step and of a jumper's over two; a ray along the bridge; a monster in `Carbon.AI.Tests` that sees its target on the deck from the bank and one that chases it across two steps; a walker who steps south from a high bank onto a deck. Green before and after: a land monster's path over a single step, the same places without the deck, a destroyed deck, a wall on the bridge, a creature bound to water.
   - D2, `DeathGoldDropTests`: many deaths from fixed seeds beside rock, a wall, a closed corner and a cliff, and on open ground, in deep water and on a bridge. After it no pile lies on a tile the body could not have stepped to, and the sum is what the purse lost. On open ground every pile lies exactly where it lay before.
   - D3, `TreasureWorldTests`: the last guard bled to death while a trade holds the bag, then the hunter leaves, once by signing out and once by a journey; the treasure drops once, no hunt is left after coming back, the deed counts once. A store that fails first and works later pays once. Leaving with one guard alive pays nothing and keeps the hunt.
   - D4: a click on Dig while digging and while guarded sends nothing and starts no act; a refusal with `Conflict` or `NotFound` gives one notice.
   - D5: the table of `CreativeBagTests` (fits, fits in part, does not fit, unknown); the world answers `InventoryFull` and stages nothing; the client's notice.
   - D6: a pet knocked out and dismissed, and one changed for another, are whole after `KnockedOutSeconds` with one `Recovered`, not before; the same after signing out and in; two due in the same tick give one status.
2. D1 to D6, one commit each with its tests. Then D7 and a sentence each in the four documents where they say something else or nothing.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation. A type you add has at most seven constructor parameters.
- 0 bytes on the tick in steady state, a stable full of knocked-out pets included. The path search of a tick is not slower than today beyond its noise; `CanTraverse` looks for a deck only when the heights differ.
- Client and server move with the same code; D1 needs nothing on the client.
- Recorded runs may change only where a body, a path or a ray passes a deck beside a step; name D1 for each number you replace.
- Zero warnings, no suppression, no new package or project.
- If one of the six turns out not to be a fault, leave it out and say why; the others go on.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every new test for D1 to D6 failed before its fix and passes after it, except those marked as green before and after; the pull request lists both.
- [ ] `git grep -n "IsBridgeAtWorld" -- engine/Carbon.AI server` finds nothing: no caller got its own rule of a deck.
- [ ] `AddToBag_WithAFullBag_ChangesAndTellsNothing` expects `InventoryFull`, and `TryAdd_WithAFullBag_PutsNothingIntoWornSlots` expects that nothing fitted; they are the only existing assertions that changed their meaning, beside the recorded numbers of D1. The other `TryAdd` tests only name the new answer.
- [ ] The allocation tests of the tick are green, one of them with a dismissed, knocked-out pet.
- [ ] `git diff origin/master --stat -- contracts resources` is empty.
- [ ] The pull request names each fault, what the player sees now, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What hides a target and what stops a body (303), trades and their refusals (306), how a building is divided (302).
- `StationReach`: its walls and doors are the rule of a room, and rock between a hero and an anvil is no fault of it.
- A chest struck in a base defence battle: it holds and says nothing, as ADR-096 and ADR-136 leave it.
- How many targets a blow strikes (ADR-048), and where other loot falls.
- Faults you find beside these: list them in the pull request, do not repair them.
