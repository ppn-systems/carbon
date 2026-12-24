# 132 — CI runs PostgreSQL, a Debug build and a drawn frame

> **Type:** ci
> **Scope:** `.github`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `.github/workflows/**`
> - `tools/screenshots/**`
> - `tools/ci/**`
> - `.claude/skills/testing-style/SKILL.md`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

CI never runs the PostgreSQL stores, a Debug build or the drawn game.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Two parts in this order.

Part 1, PostgreSQL.
- A separate job when server paths change, with a postgres:17-alpine service (the same image as deploy/docker-compose.yml) and CARBON_TEST_POSTGRES set, whose user may create databases. Filter to the classes that use TestDatabase providers and MailFixture.
- Fail the job when no PostgreSQL case ran: count test names holding the provider. Add it to the needs of ci-ok.
- Fix what the first run shows in the same PR if small, else open an issue with the evidence.

Part 2, Debug and smoke.
- One job builds the host with -c Debug into its own artifacts path (Release and Debug must not share a tree in parallel) and runs WorldDebugOverridesTests.
- Then tools/screenshots/smoke.sh under xvfb with software GL. Fail on a blank image (one colour above 98% of pixels) and on a non-zero exit. Add one two-client scene that fails when the companion never enters.
- Upload the PNGs, kept for 3 days. Time limit 12 minutes. Do not compare pixels with references. Run when desktop, graphics, server, contracts or tools/screenshots change.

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
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Live tests with two clients (prompt 133).
