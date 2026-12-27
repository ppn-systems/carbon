---
name: review-gates
description: >-
  Rules for branches, commits, the local gate and merging. Use before a
  commit, push or PR, when CI is red, or before calling work done.
---

# Review gates

## Branch and commit

- Branch from `origin/master`: `feature/<name>`, `fix/<name>`, `chore/<name>`, or `<type>/<N>-<slug>` for a prompt. One concern per PR; every commit builds.
- `<type>(<scope>): <subject>`: imperative, lowercase, at most 72 characters. Prompt work ends with `[exec/<N>]`.

## Before every push

```bash
tools/ci/verify.sh --merge-master
```

It runs what CI runs on `HEAD` merged with the latest `master`, so commit first.

- While you iterate, run the test solution of the layer you changed, every layer above it, and the architecture tests. Changes in `resources/` affect all of them.
- On a conflict, merge `origin/master` into your branch. In additive files keep both sides.
- Run it again when another PR lands before yours.
- The desktop and server suites run in several processes, in the gate and in their CI jobs. `tools/ci/shards.py` deals their classes by the seconds in `tools/ci/test-seconds.json`; `python3 -I tools/ci/shards.py weigh <results_dir>...` writes the table again from the result files of both suites.
- CI's test jobs run a build without analyzers; the job "Analyze" runs them over every project, and `CI OK` waits for it. The gate builds with them.
- If the environment cannot run it, run the scoped solutions and say in the PR what did not run.
- `CI OK` summarises CI, but GitHub does not require it: look before you merge. A PR of documents alone starts no CI run: run `dotnet test tests/Carbon.Architecture.Tests.slnx -c Release` by hand.
- CI runs the jobs that `tools/ci/scope.py` selects for the changed paths, on pull requests and on `master` alike; everything runs once a day. A `master` run that is dropped while it waits loses nothing: the next one tests its changes too. A new top-level path needs a rule there, or it runs everything.

## Do not merge when

- A build, test or guard fails, or there is a warning.
- A test, guard, budget or allowlist was loosened without a named reason and a replacement.
- A wire, dependency, schema or architecture change has no ADR.
- The diff holds a secret, a local database or a stray binary.
- The PR claims a command that was not run.
