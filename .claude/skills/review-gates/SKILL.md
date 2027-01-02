---
name: review-gates
description: >-
  Rules for branches, commits, what to run locally, CI and merging. Use before a
  commit, push or PR, when CI is red, or before calling work done.
---

# Review gates

## Branch and commit

- Branch from `origin/master`: `feature/<name>`, `fix/<name>`, `chore/<name>`, or `<type>/<N>-<slug>` for a prompt. One concern per PR; every commit builds.
- `<type>(<scope>): <subject>`: imperative, lowercase, at most 72 characters. Prompt work ends with `[exec/<N>]`.

## Locally: only what you need

CI runs on several machines at once what takes one machine far longer. Do not repeat it: no `Carbon.slnx`, no whole test solution besides the architecture tests, no Debug build, no `tools/ci/verify.sh`.

- **While you work**, build the one test project without analyzers and run the classes your change touches:

  ```bash
  RunAnalyzers=false dotnet build tests/<layer>/<Project> -c Release
  dotnet test tests/<layer>/<Project> -c Release --no-build --filter "FullyQualifiedName~<Class>"
  ```

  Do not switch analyzers on and off between builds and do not delete `artifacts/`: either builds everything anew.
- **Yours, because CI cannot do it**: seeing a new test fail without the change, looking at pictures, measuring what you claim. Also run the allocation tests of a hot path you changed.
- **Before the pull request**: merge `origin/master`, run the architecture tests once, push, open the draft. In additive files keep both sides of a conflict.
- `tools/ci/verify.sh --merge-master` repeats the suites on one machine. It is for when GitHub CI is down.

## On GitHub

- Pushes to a branch without a pull request start no CI, so push often. Open the pull request when the work is complete: from then on each push starts CI anew and cancels the run before it.
- **Red CI**: read the log of the failed job, reproduce only that test, and put all fixes into one push.
- **`[skip ci]`** in the message of the last commit of a push starts no run. Use it on an open pull request when a run would prove nothing: documents, pictures, or a step of a fix that more pushes follow. Never on the last push that changes what is built or tested, and never in the title or body of the pull request, which become the message on `master`.
- The desktop and server suites run in several processes. `tools/ci/shards.py` deals their classes by the seconds in `tools/ci/test-seconds.json`; `python3 -I tools/ci/shards.py weigh <results_dir>...` writes the table again from the result files of both suites.
- The analyzers run in the jobs "Analyze" alone, and `CI OK` waits for them.
- `CI OK` summarises CI, but GitHub does not require it: look before you merge. After a push with `[skip ci]` the head has none: the last run counts if nothing built or tested has changed since. A PR of documents alone starts no CI run: run `dotnet test tests/Carbon.Architecture.Tests.slnx -c Release` by hand.
- CI runs the jobs that `tools/ci/scope.py` selects for the changed paths, on pull requests and on `master` alike; everything runs once a day. A `master` run that is dropped while it waits loses nothing: the next one tests its changes too. A new top-level path needs a rule there, or it runs everything.

## Do not merge when

- A build, test or guard fails, or there is a warning.
- A test, guard, budget or allowlist was loosened without a named reason and a replacement.
- A wire, dependency, schema or architecture change has no ADR.
- The diff holds a secret, a local database or a stray binary.
- The PR claims a command that was not run.
