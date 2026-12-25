# 154 — Every join gets an answer

> **Type:** fix
> **Scope:** `server`, `desktop`
> **Depends on:** 119
> **ADR:** none
> **Declared paths:**
> - `server/Carbon.Handlers/Identity/**`
> - `server/Carbon.Host/Networking/**`
> - `server/Carbon.Application/World/**`
> - `desktop/Carbon.Desktop.Networking/Identity/**`
> - `desktop/Carbon.Desktop.Networking/Session/**`
> - `desktop/Carbon.Desktop.Networking/World/**`
> - `tools/load-bots/**`
> - `tests/**`
> - `docs/**`

## Context

Issue 476: in several runs of 50 load bots over 300 s exactly one of them got no result from its enter-world request within 60 s. The server went on ticking and reported no disconnect. It is not known whether the request is lost, the reply is lost, or the client drops the reply. For a player this is a loading screen that never ends.

Two things are new since the issue was written. The load bots are on master (`tools/load-bots`, prompt 119). Prompt 153 (pull request 492, open while this is written) raises the limits per address and per connection and gives the client a reason when the server refuses a request over a limit (`RequestRejections`, `ServerBusyException`, `WorldEntrySession`). A request that a limit drops without an answer is the first suspect; test that before anything else, on master as it is. Read the branch `fix/153-many-players-one-address`, do not repeat its work, and merge master once it has landed, before the final gate.

## Decisions

The owner's coordinator decided the following. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

- Find the cause before any fix. Give each enter request a trace on both sides: sent, received, queued for the tick, admitted or refused, reply leased, reply sent, reply received, matched to the waiting request. The trace is switched on by the load bots and costs nothing otherwise; what is useful to an operator stays, the rest goes before the last commit.
- Provoke it: 50 to 200 joins at once, joins while others leave, joins during a save, joins of a character that is still leaving, a reply that arrives before the client listens, and an answer slower than the timeout of the request. Shorten the odds by varying the timing on purpose instead of by waiting for luck.
- Every path of the handler answers: refusal, exception, full queue, world stopping, connection moved to another session. A request that cannot be answered ends the connection with a reason.
- The client never waits without an end: after 15 s without an answer it says so in both languages and offers to try again, and the new try is safe when the first one was admitted after all.
- If the cause is in the network package, prove it with a small case without Carbon code, work around it in one named place, and file an issue with that case.

## Tasks

1. Reproduce and name the cause with the trace.
2. Fix it, with a test that fails without the fix and does not depend on luck.
3. Run the load bots three times with 50 bots for 300 s and once with 200 joins at once; every join is answered. Put the figures into the PR.

## Constraints

- One responsibility per class; no new partial file of a large type. A rule or number stands in one place.
- No path, field, fallback or setting stays for an older version.
- No longer timeout, retry or sleep in place of the cause.
- No allocation is added to the tick or to packet dispatch in steady state.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The PR names the cause with the evidence, or says plainly that it was not found and what was ruled out.
- [ ] The new test fails when the fix is reverted.
- [ ] The PR closes issue 476.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The limits per address (prompt 153).
- Faster world entry.
