---
name: review-gates
description: >-
  What must be true before a push, a pull request or a claim that work is
  done: branch and commit rules, the local gate that runs what CI runs, scoped
  test runs per layer, what CI does and does not cover, and the conditions
  that block a merge. Use before committing or pushing, when opening or
  updating a PR, when CI is red, or before reporting a task as complete.
---

# Review gates

## Branch and commit

- Work on a branch from `origin/master`, never on `master`: `feature/<name>`, `fix/<name>`, `chore/<name>`; `<type>/<N>-<slug>` for a numbered prompt.
- One concern per PR. Every commit builds.
- Conventional Commits, `<type>(<scope>): <subject>`: imperative, lowercase, at most 72 characters. The types are listed in `CONTRIBUTING.md`; the scope is a layer or a domain (`contracts`, `world`, `economy`, `desktop`). Work from a prompt ends with `[exec/<N>]`.

## The gate before every push

```bash
tools/ci/verify.sh --merge-master
```

It merges `HEAD` onto the latest `origin/master` in a throwaway worktree and runs every build and test step of `.github/workflows/ci.yml` with `-warnaserror`. That is what GitHub tests, so green here means a green PR. Commit first: it tests `HEAD`, not uncommitted edits.

- A merge conflict fails the gate. Merge `origin/master` into your branch and resolve it. For additive files (locale sections, `tools/screenshots/scenarios.txt`, opcode classes) keep both sides.
- One layer's tests are not enough: the architecture tests miss server allocation budgets, and the server tests miss the localization, hot-path and layer guards.
- A guard that fails after the merge is a real finding. Fix the cause; do not raise a budget or add an allowlist line to get green.
- Run it again when another PR has landed on `master` before yours merges.
- If the environment cannot run it, run the scoped solutions below plus the architecture tests, and say in the PR which steps did not run.

## Scoped runs while you iterate

Run one `dotnet` command at a time: every project writes to the shared `artifacts/` tree.

| Change | Test solution |
| :--- | :--- |
| `contracts/` | `tests/Carbon.Contracts.Tests.slnx`, then every layer below |
| `engine/`, `tools/balance-sim/` | `tests/Carbon.Engine.Tests.slnx` |
| `graphics/` | `tests/Carbon.Graphics.Tests.slnx` |
| `server/` | `tests/Carbon.Host.Tests.slnx`, `tests/Carbon.Server.Tests.slnx` |
| `desktop/` | `tests/Carbon.Desktop.Tests.slnx` |
| `resources/` | engine, host, desktop and architecture tests |
| any code | `tests/Carbon.Architecture.Tests.slnx` |

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

A change under `engine/` also affects the server and desktop tests. Visual changes: capture before and after with `tools/screenshots/capture.sh` (its README lists the requirements).

## What CI covers

- `CI OK` is the check that summarises all others. No branch protection requires it, so a mergeable PR is not proof of a green one.
- A PR that touches only `docs/` or `*.md` starts no CI run, yet tests read some of those files (`AdrNumberingGuardTests` reads the ADR file names). After adding an ADR, run the contracts tests; after editing `AGENTS.md` or a skill, follow `agent-instructions`.
- CI builds the benchmarks but does not run them, and it does not publish Native AOT (see `performance-aot`).

## Do not merge when

- A build, test or guard fails, or there is a warning.
- A test, guard, budget or allowlist was loosened without a named reason and a replacement.
- A wire, dependency, schema or architecture change has no ADR.
- A secret, token, `deploy/.env` or local database is in the diff, or a binary outside `library/`.
- The PR claims a command that was not run.

## Before you say "done"

Every command you report ran in this session, with its result. Say what did not run and why. A new test was seen to fail without the change.
