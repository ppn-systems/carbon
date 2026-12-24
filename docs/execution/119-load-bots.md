# 119 — Load and soak bots over the real protocol

> **Type:** feat
> **Scope:** `tools`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `tools/load-bots/**`
> - `tools/**`
> - `.github/workflows/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Nothing shows how the server behaves with many real connections over minutes.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Four parts in this order. No new dependency, listener or wire change. If load-bots needs a layer edge that the architecture tests refuse, stop and write the ADR for it.

Part 4, tools/load-bots.
- N accounts register, enter, walk, attack, chat and reconnect against a local host for a set time.
- Report tick p99 (from the status line), bytes per client, disconnects, refusals and memory growth. Exit non-zero on an unexpected disconnect or memory growth above 20% after warm-up.
- Refuse any host other than loopback unless a flag is given. Profile: 50 bots for 5 minutes in a manual or weekly workflow, never on each PR. Put the first results in docs/performance.md and say on what machine.

- The status line of prompt 118 is built at the same time. Until it is on master, read the tick times from the existing `TickTimingReport` or measure them in the host process the tool starts.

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

- Fixing what the bots find: open an issue with the evidence.
