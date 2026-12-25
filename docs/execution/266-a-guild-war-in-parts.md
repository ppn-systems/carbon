# 266 — A guild war, in parts

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 164 part 2, its second pull request (the first, #544, is on master).
> **ADR:** none (ADR-097, ADR-111, ADR-124 and ADR-130 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/War/**`
> - `server/Carbon.Application/World/WorldDirectory.cs`, `server/Carbon.Application/World/AuthoritativeWorld*.cs`, `server/Carbon.Application/World/Bouts/BoutService.cs`, `server/Carbon.Application/World/Death/PlayerDeathService.cs` (caller edits only: composition and calls of the war)
> - `engine/Carbon.Combat/War/**`, `engine/Carbon.Maps/War/**`
> - `tests/server/Carbon.Host.Tests/**`, `tests/engine/Carbon.Combat.Tests/**`, `tests/engine/Carbon.Maps.Tests/**`
> - `tests/architecture/Carbon.Architecture.Tests/WorldCompositionTests.cs`

## Context

`GuildWarService` is 1,113 lines in two files (`GuildWarService.cs`, `GuildWarService.Clock.cs`; listed as a split type in `WorldCompositionTests`), takes 12 constructor parameters and does nearly everything a war needs:

- the request of a player and who may make it (rank, guild, phase, side, closing server), as one nested conditional;
- what stands between wars: one open war per guild, four arenas, the ten-minute pause of a pair, today's results and the renown they still allow;
- the life of a war. `GuildWarMatch` is a bag of settable fields (`Phase`, `PhaseEndTick`, `Arena`, `Winner`, `Outcome`, `Mustering`, `ForfeitTick`, the dictionaries `Arriving` and `Dropped`), and every transition is several assignments in the service;
- the muster, the check of who is free off the lock, the deploy and the call back of dropped fighters;
- the fighters on the field: enter, leave, remove, down, stand up, stop, eject, protect, strip what they cast;
- the flags, the finish, the chain of result saves;
- the status packet (a refusal is the same snapshot with 18 positional arguments), the offers for the chat line, the moves between worlds.

`Won`, `Unfit` and `IsReady` are public settable properties: the first is set in an initializer in `WarfieldService.AttachGuildWarAsync`, the other two by `WorldDirectory.AttachGuildWarAsync` after the service is already attached to its world. `WarfieldService` next to it takes 17 parameters and holds four duties: building the wars, who is on the way in, whether a player is free for war, and what leaves the world after the tick (offers, roll calls, moves).

Rules that stand twice: the centre of a camp tile (`Stand`, `GuildWarMoves.RunAsync`), the start of the UTC day (`Finish`, `AttachGuildWarAsync`), "leader or officer" (`ApplyLocked`, `Challenge`), "still a member of the guild of its side" (`CountPresent`, `EjectFormerMembers`, `CallBack`). The ten-minute pause, the day limits and the join wait use `TimeProvider`; phases and respawns use ticks.

`engine/Carbon.Combat/War` already holds `GuildWarRules` (numbers, `FieldedSizes`, `Renown`) and `GuildWarScoreboard`. That project references `Contracts.Social` but not `Carbon.Maps`, so `GuildWarPhase`, `GuildWarAction`, `GuildWarResult` and `GuildRank` are at hand and `WarfieldLayout.ArenaCount` is not. The scripted run of `WorldMessageStreamTests.PlayWarAsync` runs without a store, without chat offers and reaches only part of the above.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a war keeps its own life.** An entity in `engine/Carbon.Combat/War` holds phase, deadline, arena, sign-ups, who is on the way, who dropped, forfeit countdown, score, outcome, winner and renown, and says in methods what can happen to it: answered, withdrawn, expired, cancelled, signed up and off, mustered, deployed, started, forfeiting, finished. Each answers whether it was possible. Nobody outside sets a field. It knows guild and character ids, ticks and counts passed in; no names, players, roster, lock, store or clock. The server keeps names and fighters beside it, not behind forwarding members.
- **D2, the rules between wars are engine rules too**: what a member of a rank may ask of a war in a phase from a side (and which refusal comes first), one open war per guild, which arena is free (their number is passed in), the pause of a pair, the day's results and what they still allow, the day boundary. A table test covers each.
- **D3, the parts on the server**, each a class named for its subject: taking a request; mustering, deploying and calling back; the fighters on the field; who stands on the flags; the way home; ending a war and saving its result; telling (status and refusal in one place) and offers. What runs the tick only orders these. In `WarfieldService`: who is on the way in, who is free for war, and what leaves after the tick become classes of their own.
- **D4, given at composition.** Who hears a winner, and what the war asks of the other worlds (move a player, may sign up, can be taken now), are constructor arguments. No settable or `+=` delegate remains, and a war that exists is complete. Whether a player can go (`GuildWarMoves.CanGo`) and moving them become two classes, and what leaves after the tick calls the mover, not the war; then the wars and the moves form no cycle and no `Late<T>` is added, whose count only shrinks (ADR-130 D2, D4). `AttachGuildWarAsync` stays the start at boot, when the guilds are loaded; until then a world has no war.
- **D5, one home for each rule**: those listed in the context, the centre of camp and flag tiles in `WarfieldLayout` (the client's own copy in `WorldSceneRenderer.GuildWar.cs` stays, see out of scope), and the bare numbers of the service (seconds between two tries to send home, the minute a war waits for an arrival) in `GuildWarRules`.
- **D6, narrow constructors**: at most seven parameters per class, none takes `AuthoritativeWorld`, `WorldDirectory` or its dependencies bag.
- **Fallbacks go**: the tick rate of 30 when none is given and the result store that may be null (tests give one in memory). `CountPresent`, whose answer nobody reads, gets a name that says what it does.
- **D7, nothing a player sees or a store holds changes**: the packets and their order within a tick (a war may send twice in one tick; do not merge), the tick on which each thing happens, who is called without the lock and who under it, the rows and renown. No wire or schema change.

## Tasks

1. Before any change, on the old code: a recorded run of whole wars with a real result store and a notice service that records offers and answers them. It reaches every refusal of `GuildWarResult`, decline, withdraw, expiry and the pause after them, a wanted arena when all four are taken, a busy and a surplus sign-up, too few on a side, flags taken and contested, a down and a respawn, a member thrown out, a dropped fighter called back, a forfeit, a win by score and by clock, a draw, the day limit across a restart, a disbanded guild and a closing server. Written down per step: statuses, offers, moves, result rows (without their random id), renown, saved characters, deeds. It passes twice with the same text, and later unchanged.
2. D1 and D2 in the engine with their tests (each event against each phase), the server using them; old rules deleted in the same commit.
3. D4 and D5.
4. D3 and D6, one part per commit.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No allocation on the tick while wars are fought (`TickWithTwentyFighters_AllocatesNothingInSteadyState`); nothing new allocated per second.
- The world's lock is held where it is held today, and `Unfit` and `IsReady` (whatever they are called then) are still asked without it; say in each class what it expects.
- Zero warnings, no suppression, no new package or project, no new layer edge.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type under `World/War` or `engine/Carbon.Combat/War` has more than 250 lines; `GuildWarService.Clock.cs` is gone and no type there is `partial`.
- [ ] No constructor under `World/War` has more than seven parameters.
- [ ] `git grep -nE "Action<PlayerState>\? Won|Func<ulong, bool>\? (Unfit|IsReady)" -- server` finds nothing.
- [ ] The recorded run of task 1 and the scripted run of `WorldMessageStreamTests` did not change.
- [ ] `GuildWarService` has left the split-type table of `WorldCompositionTests`; its other numbers are equal or lower.
- [ ] No existing assertion got weaker.
- [ ] The pull request shows types and lines before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The guild roster (`SocialService.GuildWar.cs`), the result store, packets, the client, and the numbers or rules of a war. Faults you find: list them in the pull request, do not repair them.
