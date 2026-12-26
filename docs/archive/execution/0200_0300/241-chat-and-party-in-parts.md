# 241 — Chat and party in parts

> **Type:** refactor
> **Scope:** server
> **Depends on:** 196, 214
> **ADR:** none (ADR-058, ADR-060 and ADR-101 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/Chat/**`
> - `server/Carbon.Application/Parties/**`
> - `server/Carbon.Host/**`, `server/Carbon.Infrastructure/**` (composition only)
> - `tests/server/Carbon.Host.Tests/**`

## Context

Read by outline on master 5192f448; nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- `ChatService` (646 lines) implements six interfaces: the roster of online players, the routing of a line, the block lists, the moderation (mute, announcement), the system notices and the offers a player answers with yes or no. It needs eleven things in its constructor, and `GuildChannel` and `Parties` are set from outside afterwards.
- `PartyService` (501 lines) holds the seats, the invitations, the parties that lapsed, the turn for loot, the online roster and the packets in one class behind one gate.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **Chat:** one class each for the online roster, the block lists, the moderation, the offers with their lifetime, the system notices, and the routing of a line to its channel. The rate limit and the fee of a line are a part the routing asks. Every consumer gets the narrow interface it calls; the interfaces are no longer served by one object. No property is set after construction: where two parts need each other, find the smaller interface that breaks the ring.
2. **Party:** `Party` and a book of seats know their own rules (who joins, who leads next, when a held seat runs out, whose turn the loot is) without gate, clock or sink; the invitations are a part of their own; the service keeps gate, order of the calls and the packets.
3. **Behaviour stays,** line for line on the wire, with the same locking promises: chat never takes the world lock; the party gate is never held while a world lock is taken.

## Tasks

1. List what the tests cover today; add what is missing on the old code first: order of the notices and packets of an invitation, a relog into a held seat, an offer that expires, a blocked whisper, a mute in every channel.
2. The parts of chat, one commit each, then the party.
3. Unit tests for the rules that no longer need a service.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once, domain rules go to `engine/`; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no reader for an older format.
- Zero warnings, no suppression, no new package, no new project or layer edge, no wire change.
- Nothing allocates on the tick in steady state.
- Beside this prompt may run 164, 179, 230, 232 and 236, which edit callers and tests: their lines win. Do not rename members they call without need.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type in `Chat/` and `Parties/` has more than 250 lines or implements more than two service interfaces.
- [ ] No existing assertion got weaker; the pull request lists each changed test with its reason.
- [ ] The pull request shows types and lines before and after, and what was not run.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~Chat|FullyQualifiedName~Party|FullyQualifiedName~Notice"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Chat commands (214), guilds (196), texts, new features. Faults you find: list them.
