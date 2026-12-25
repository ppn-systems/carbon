# 242 — The codex and the status effects in parts

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 195 (part 2)
> **ADR:** none (ADR-029 and ADR-079 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/Codex/**`
> - `server/Carbon.Application/World/StatusEffects/StatusEffectService.cs` and new files beside it
> - `engine/Carbon.Combat/Statuses/**`
> - `server/Carbon.Application/World/AuthoritativeWorld*.cs` (construction only)
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/engine/Carbon.Combat.Tests/**`

## Context

Read by outline on master 5192f448; nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- `WorldCodexCoordinator` (688 lines) calls itself slim. It counts discoveries, loads and retries records, writes and rewrites them, remembers what is unsaved and builds the packets.
- `StatusEffectService` (657 lines) applies and removes effects, decides what a monster's hit causes, computes the scales for walking, harvest and regeneration, derives the effects of hunger and food, lists them for the owner, and writes and reads the saved text `v1;…`.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **Codex:** one class for what a hero has discovered and what follows (no store, no sink), one for loading with its retries, one for saving with what is unsaved, one for what is sent. The tier rules of the bestiary are domain rules and stand once.
2. **Statuses:** the saved text is one codec with write and read side by side; what a monster's hit causes is one class with the table of procs; the effects derived from needs are one class; the scales are asked of the buffer in `engine/Carbon.Combat`, not of the service. The service keeps applying, removing and the buffers.
3. **Behaviour stays:** same rolls in the same order, same saved text byte for byte, same packets.

## Tasks

1. Missing tests on the old code first: a recorded run of monster hits with a fixed key keeps its outcome; the saved text of every effect kind there and back; a codex whose load fails twice and whose save fails once loses nothing.
2. The parts, one commit each.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once, domain rules go to `engine/`; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no reader for an older format.
- Zero warnings, no suppression, no new package, no new project or layer edge, no wire change.
- Nothing allocates on the tick in steady state.
- 164 (part 2) moves callers in the same world files: its lines win.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched has more than 300 lines.
- [ ] No existing assertion got weaker; the pull request lists each changed test with its reason.
- [ ] The pull request shows types and lines before and after, the allocation of a hit before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~Codex|FullyQualifiedName~Status"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New effects, balance, the codex window. Faults you find: list them.
