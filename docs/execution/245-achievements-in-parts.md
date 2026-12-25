# 245 — Achievements in parts

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 195 (part 2)
> **ADR:** none (ADR-108 keeps its rule)
> **Declared paths:**
> - `server/Carbon.Application/Achievements/**`
> - `server/Carbon.Application/World/WorldDirectory.Achievements.cs`
> - `server/Carbon.Application/World/Deeds/AchievementRecorder.cs`
> - `server/Carbon.Host/Program.cs` (construction only)
> - `engine/Carbon.Progression/**` (achievement types only)
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/engine/Carbon.Progression.Tests/**`

## Context

Read on master 63d85c06; nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

`AchievementLedger` (518 lines) has four jobs under one lock:

- It holds what each character has counted and earned, and who of them is online.
- It loads a character once, retries a failed load at the next flush, joins what was counted meanwhile with the saved record or the history, saves what changed, takes a failed save back as unsaved, and forgets saved characters who left.
- It answers the achievements tab and lets a player choose a title.
- It says what happened: the state of the tab, titles to the others, notices to the player and, for rare ones, to the guild.

The same five values (connection, title, counters, earned, others) are copied out under the lock in `Seed`, `OnPlayerEntered`, `Handle`, `CompleteLoad` and `Announce`, each time as separate locals.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **One class per job** (ADR-111): the book of characters and who is online, which owns the lock; loading and saving with its retries; what is sent; and the class that takes deeds and requests and joins the three.
2. **One value for what is copied out.** What the lock lets out is one small immutable value with one method that makes it.
3. **Nothing is sent, loaded or saved while the lock is held**, as today. The lock is not handed to another class; the others ask the book.
4. **Rules of the domain** (a creative hero counts nothing but keeps history and title, what is earned without a notice, what the merge of record, seeds and history gives) belong to `AchievementProgress` or a type beside it in the engine where they do not need the server.
5. **Behaviour stays:** the same messages in the same order, the same saved record, the same moments of loading and saving.

## Tasks

1. Missing tests on the old code first: a load that fails twice and then works loses no count; a save that fails is saved by the next flush, also when the hero left meanwhile; a hero who comes back while the save of the last visit runs; a creative hero's first load keeps the history; a second connection of one character; a rare achievement reaches the guild once.
2. The parts, one commit each.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once, domain rules go to `engine/`; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no reader for an older format.
- Zero warnings, no suppression, no new package, no new project or layer edge, no wire change.
- Counting a deed that earns nothing allocates nothing.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched has more than 250 lines.
- [ ] No existing assertion got weaker; the pull request lists each changed test with its reason.
- [ ] The pull request shows types and lines before and after, the allocation of one counted deed before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~Achievement"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New achievements, titles, the achievements tab of the client. Faults you find: list them.
