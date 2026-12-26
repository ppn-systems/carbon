# 133 — Two real clients test the shared features

> **Type:** test
> **Scope:** `tests`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `tests/desktop/**`
> - `tests/architecture/**`
> - `.github/workflows/**`
> - `tools/ci/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Most features between players have no test over the real protocol.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.



Part 3, live tests.
- Grow LiveHero into LiveWorld with two heroes on one in-process host over loopback. Branch feat/110 changes LiveHero.cs: rebase on it.
- One scenario each for player trade, party, duel, mail, auction, guild with vault, chest, craft, build, furnace. Act through MultiplayerSession, assert what both clients see, and assert the text key of one refusal.
- Wait on conditions with a limit of 10 s, never on a fixed sleep. Keep them in the serial Live host collection, in a shard of their own, under 3 minutes in all.
- Architecture guard: list the C2S opcodes that no live test sends, with an allowlist that may only shrink.
- Bugs found are fixed in their own PRs.

Other packages add packets at the same time: they only add to the allowlist or to a scenario, so merge Part 3 last.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each rule and limit in the decisions has a test that fails when it is broken; what no test can show (look, sound) is described with captures or figures.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Fixing what the tests find beyond a few lines: open an issue with the evidence.
