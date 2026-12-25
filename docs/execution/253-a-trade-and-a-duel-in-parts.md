# 253 — A trade and a duel in parts

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 164 (part 2)
> **ADR:** none (ADR-059, ADR-084, ADR-090 and ADR-097 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/PlayerTrade/**`
> - `server/Carbon.Application/World/Duels/**`
> - `server/Carbon.Application/World/Bouts/BoutService.cs` (the chat line of an invitation only)
> - `server/Carbon.Application/World/AuthoritativeWorld*.cs` (construction and the calls into trades and duels only)
> - `engine/Carbon.Economy/Trading/**`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/engine/Carbon.Economy.Tests/**`

## Context

`PlayerTradeService` (850 lines, 11 constructor parameters) and `DuelService` (571 lines, 11 parameters) each do everything about an agreement between two players: the queue, who may ask whom, the limit of requests, the table of running agreements, the clocks, the end, the messages and the chat line. What they have in common is written twice and has drifted:

- Three requests in 60 seconds: `RequestWindow` with its table and pruning in one, a tuple of three ticks with its own table and pruning in the other. The numbers stand twice.
- "One blocks the other" by the chat block list, the pair of `IsBlocking` calls: here, there, and in `PartyService`.
- The invitation as a chat line with Accept and Decline: `PlayerTradeService.MirrorRequestsInChat` and `BoutService.MirrorDuelInvitesInChat`, with two `ChatOffer` records, one on a `ConcurrentQueue` and one on a `Queue`.
- The pair test (alive, not lingering, in no bout, out of combat for 5 seconds, 4 tiles apart): `CheckPair` twice, each with its own order and extra conditions.

`ActivePlayerTrade` and `PlayerTradeOfferBook` hold the phase rules of a trade (request, open, locked, countdown, confirm, revision): a rule of the game, tested only through a whole server world. `PlayerTradeOfferBook.Gold` and `Lines` are open to every caller although only `ReplaceOffer` may change them.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, what two features share stands once.** One class for the limit of requests per character, with its number and window as arguments and its own forgetting of old entries; one answer to "does one of these two block the other"; one class that puts invitations into chat, fed by both. `PartyService` keeps its own block test (prompt 241 is moving it).
- **D2, the pair test is composed, not merged.** Trades and duels have different rules and keep them, with the refusals in the order players get today. The common part (distance, combat window) stands once; the difference stays with each feature, in a class of its own that answers with that feature's result.
- **D3, a trade in parts.** The phases and offers of a trade are a type of `engine/Carbon.Economy/Trading` that knows sides 0 and 1 and no connection, and changes only through its own methods. On the server: the table of running trades (who is in which, whose bag is frozen), the validation of an offer against the bag, the finishing swap with its audit line, and what the two players are told are separate classes. What is left of the service is the queue and the order of steps.
- **D4, a duel in parts.** The table of duels, the ring with its clocks, the holding and giving back of what a fighter had, and what the two are told are separate classes. The rules that need no server type (ring, phase, time left) sit with `ActiveDuel` and its methods; `DuelFighter` keeps what it holds.
- **D5, nothing changes for a player.** Results, their order, messages, numbers, the moment of every packet and the audit line stay. The constants others read (`ReachTiles`, `DamageFactor`, …) move with the rule they belong to; every reader follows.
- **D6, the world gives classes, not lambdas, where one owns the answer** (ADR-130 D1). Where a class cannot be handed over without a new `Late<T>`, the delegate stays and the pull request says so.

## Tasks

1. Before the split, tests on the old code that pin what no test covers yet: the order of refusals of a request and of an acceptance for both features (one table each), the fourth request within the window and the first after it, a decline cooldown that runs out, the pruning of both tables, a confirm at the last tick before and at the opening of the countdown.
2. D1 with its three classes and unit tests.
3. D3: the trade in the engine with unit tests of every phase change, then the parts on the server.
4. D4.
5. The whole-world tests stay as they are; only a renamed member or a moved constant is edited in them.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`.
- No name with `Manager`, `Helper`, `Util`; no interface with one implementation unless a test or a layer needs it.
- Zero warnings, no suppression, no new package, project or layer edge, no wire change, no schema change.
- `TickLocked` of both features allocates nothing, as today; the test that says so stays or is added.
- Everything runs under the world lock as today; the chat lines are sent outside it, after the dispatch.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched has more than 250 lines, no constructor of a part more than about eight dependencies; where one needs more, the pull request says why.
- [ ] The numbers of `WorldCompositionTests` do not rise.
- [ ] The tests of task 1 passed on the old code and pass unchanged in what they assert.
- [ ] No existing assertion got weaker; the pull request lists each changed test with its reason.
- [ ] The pull request shows types, lines and constructor sizes before and after, and what was not run.

## Verification

```bash
dotnet test tests/engine/Carbon.Economy.Tests -c Release
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~Trade|FullyQualifiedName~Duel|FullyQualifiedName~Bout|FullyQualifiedName~GuildVault"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The trader's shop (`TradeService`), the auction, parties and guild wars; the windows of the client.
- New rules, numbers and texts. Faults you find: list them in the pull request, do not repair them.
