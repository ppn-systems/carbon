# 288 — A quest, in parts

> **Type:** refactor
> **Scope:** server, engine, desktop
> **Depends on:** 238 (both edit the composition of the world)
> **ADR:** none (ADR-107, ADR-111, ADR-121 and ADR-130 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/Quests/**`, `server/Carbon.Application/World/Deeds/PlayerDeeds.cs`, `server/Carbon.Application/World/Persistence/CharacterChanges.cs`, `server/Carbon.Application/World/WorldDirectory.Quests.cs`
> - `server/Carbon.Application/World/AuthoritativeWorld*.cs` (composition and calls of the quests only)
> - `server/Carbon.Abstractions/Persistence/CharacterQuest.cs` (it moves to the engine)
> - `engine/Carbon.Progression/Quests/**`
> - `desktop/Carbon.Desktop.Hud/Quests/QuestOffer.cs`, `desktop/Carbon.Desktop.Networking/Player/QuestSession.cs`
> - `tests/server/Carbon.Host.Tests/**`, `tests/engine/Carbon.Progression.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**`
> - Caller edits only: the files under `server/Carbon.Application/World/` that report a `PlayerDeed`; the readers of `CharacterQuest` in `server/` (`CharacterRecord`, `IPlayerStateSink`, `PlayerState`, `CharacterColumns`, the outbound message and sink); `desktop/Carbon.Desktop.Hud/Quests/QuestTrackerWidget.cs` and `QuestLetter.cs` (other work changes them); `tests/architecture/Carbon.Architecture.Tests/WorldCompositionTests.cs` and the same number in `docs/adr/ADR-130-*.md` D4 (only to lower it); `docs/quests.md`

## Context

There is one chain of quests (`quests.json`); the daily bounties are a different feature and are not part of this.

`QuestService` (464 lines, 19 constructor parameters) does all of the following:

- the four requests of a player: accept, turn in, skip, track;
- handing in: the NPC beside, the room in the wallet, a draft of the bag, the slot changes, the gold, the experience, the notice;
- the place in the chain: finding it again by id on entry, offering the next quest, taking the first one;
- the goals: which deed counts for which kind, what is read from the bag and the level, what already counts when a quest is taken (an own structure among the loaded chunks, a biome in the Codex), the rule that progress only rises;
- the stored best of the tower and the rift, read off the tick (`Bests` is settable and `BestRead` is kept for tests);
- telling: the status, "ready" and "completed".

The rules stand in more than one place. "The chain is over" is asked six times in the service. "The goal is met" is written in the server's turn-in, and again in `QuestOffer`, `QuestTrackerWidget.IsReady`, `QuestLetter` and `QuestSession.TryGetMarker`. `CharacterQuest` is a bag of fields that the service changes with `with` expressions in four places.

The two copies do not agree. For a talk quest, `QuestOffer.CanTurnIn` answers yes beside any NPC (`npcNetworkId != 0`). The server wants the NPC the quest names. A player who opens the book at the Elder while the quest asks for the blacksmith sees a lit "Turn in" button; pressing it is refused.

`CharacterChanges` reaches the service through a `Late<QuestService>`, one of the two cycles that `WorldCompositionTests` counts, because the class that reads goals is the same one that pays rewards and so needs `ICharacterChanges` itself.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a character's place in the chain keeps its own rules.** `CharacterQuest` moves to `engine/Carbon.Progression/Quests` with the same fields and says in methods what can happen to it: offered at a place of the chain, found again by id, accepted, advanced (never down, never past the count, and whether that made it ready), tracked or hidden, passed on to the next. The stored form and the packet stay.
- **D2, the rules of a goal are one engine rule, asked by both sides**: whether the chain is over; whether the quest may be accepted, turned in or skipped as it stands; how much a goal needs; which deed counts for which kind, and whether it adds up or is a height reached; which kinds are read from the items or the level; which count from a stored best. `PlayerDeed` moves beside it. What needs the world comes in as arguments: the resolved target, whether it is a boss, whether the character talked to is the one the quest names, the slots, the level. A new `QuestGoalKind` that no rule covers fails a test.
- **D3, the button and the server agree.** A talk quest may be turned in only beside its NPC, on the client too, which already knows both halves (`QuestLetter.SpeakerOf`, `IWorldQuestView.IsQuestGoalNpc`). A test in the book: beside another NPC the button is off and the reason is `quest.talk_hint`; beside the right one it is on. Red on the old code. `QuestBookTests.TalkQuest_IsTurnedInOnlyBesideItsCharacter` uses an id that belongs to nobody; give it the right character. This is the one change a player sees.
- **D4, the parts on the server**, each a class named for its subject: taking the requests; handing in and paying; advancing goals from deeds and from the character; what counts at once on accept (buildings, Codex, stored best); finding the place on entry; telling and saving a change of the quest. `QuestRules` keeps resolving the names of the content to ids.
- **D5, goals know nothing of rewards.** `CharacterChanges` and `PlayerDeeds` call the class that advances goals, which needs no `ICharacterChanges`. This is expected to end the `Late<>` of the quests: what is built between `CharacterChanges` and `WorldChatService` reads `_changes` only inside lambdas, so `CharacterChanges` can be built after the class it needs. Then lower `WorldLateCycles`. If the order of construction cannot do without it, keep it on the narrow class and say why.
- **D6, narrow constructors**: at most seven parameters per class, none takes the world or `AuthoritativeWorldDependencies`. The world's ports call the class that does the work; no new class only passes calls on (`PlayerDeeds` stays).
- **D7, nothing else changes**: the same packets in the same order (a quest that is done at once still sends both statuses and the notice), the same rows, the reward all or nothing, no wire change.

## Tasks

1. **Record first, on the old code**, and keep it as a test: enter a world new; accept, advance and turn in one quest of each way of counting (deed, items held, level, structure and biome already there, stored best, talk); a full bag; a full wallet; skip; hide the tracker; creative mode; a rift; a reordered chain on re-entry. Written down after each step: the packets in their order, the saved quest fields, bag and wallet. It must pass before and after.
2. D1 and D2 with table tests in the engine: every kind against every deed; every request against not accepted, accepted, met and chain over.
3. The parts of D4, one per commit, each deleting what it replaces; then D5 and D6.
4. D3 with its test, red before. The client asks the engine rules and loses its own copies.
5. `docs/quests.md` names the class that takes deeds now.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation.
- No allocation on the tick or in the client's frame in steady state (`Kill_ThatAdvancesAQuest_AllocatesNothing` and the window allocation tests stay).
- The world's lock is held where it is held today; say so where a class expects it.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue. Other work is changing many of the callers: there, change only the lines that name what moved.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The recorded run of task 1 did not change.
- [ ] The test of D3 passes and was red on the old code.
- [ ] `git grep -n -E "QuestService|Late<[A-Za-z.]*Quest" -- server` finds nothing, or only the `Late<>` that D5 allows and the pull request explains.
- [ ] No class under `World/Quests` or `engine/Carbon.Progression/Quests` has more than 200 lines or seven constructor parameters.
- [ ] `git grep -nE "(Quest|saved) with \{" -- server/Carbon.Application/World/Quests` finds nothing.
- [ ] `git grep -n -E "Progress >= |Progress < |npcNetworkId != 0UL" -- "desktop/*Quest*" server/Carbon.Application/World/Quests` finds nothing.
- [ ] `WorldCompositionTests` numbers are equal or lower.
- [ ] No existing assertion got weaker; the pull request shows types and lines before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New quests, kinds, targets or rewards; `quests.json` and the locale files.
- The quest book's look, the way marker and `QuestGuide`, the bounty board, achievements.
- Faults you find: list them in the pull request, do not repair them.
