# 298 — Tests on every core

> **Type:** ci
> **Scope:** ci, tests, tools
> **Depends on:** none (291 takes classes out of the serial group; merge it when it lands)
> **ADR:** none
> **Declared paths:**
> - `.github/workflows/ci.yml`, `.github/actions/prepare-tests/action.yml`
> - `tools/ci/shards.py`, `tools/ci/test-seconds.json` (both new), `tools/ci/verify.sh`, `tools/ci/trx.py`, `tools/ci/postgres_tests.py`
> - `tests/architecture/Carbon.Architecture.Tests/CiCoverage*.cs`
> - Caller edits only: `.claude/skills/review-gates/SKILL.md`, `.claude/skills/testing-style/SKILL.md`, `AGENTS.md` (the lines that name the gate or its time), a test that reads or writes a fixed path and so cannot run in two processes

## Context

The owner finds the tests slow and wants the work split over parallel lanes. A pull request waits 16 to 21 minutes for CI; the local gate takes 25 to 40. Measured on CI runs 51812226261, 51810766392, 51808396513, 51814001056 and the result files of 51815396153:

- "Plan CI scope" 10 s, "Build once" 257 to 323 s, then the test jobs: "Test server (rest)" 626 to 931 s, "Test server (listed)" 571 to 720 s, "Test desktop" 494 to 611 s, "Debug build and drawn frame" 335 to 422 s, "Test PostgreSQL stores" and "Test suites" 190 to 263 s. "Build the server image" (233 to 283 s) waits for no build.
- **The runner has four cores and most of the time uses one.** Test threads busy at once, per half minute: desktop about 4 for two minutes, then 1.0 for seven and a half; `listed` 4 for two minutes, then 1.0 for more than five; `rest` 4 for three minutes, then 1.0 for more than six. The single thread is a collection with `DisableParallelization`: `GameText` and `Live host` in the desktop suite, `PacketRegistry` in the Host suite. Such a collection guards state **of one process**. Two processes need no guard against each other.
- Test seconds in sum: desktop 934, of them 97 in `SmithStagePictureTests` and 74 in `WeatherPictureTests`; `listed` 816 in 10 classes; `rest` 1,104 in 277 classes; PostgreSQL 668 in 38 classes; the small suites 760.
- The two Host shards are a hand-kept list of ten class names and its negation. It is out of balance again some days after each change.
- About 13 to 20 jobs run at once for the whole repository, and several pull requests are open at a time. A job more for each run makes everybody wait, so the cores of a job come first and further jobs second.

Other repositories of the owner solved parts of this: test classes dealt out by their measured seconds, the heaviest first and always to the lightest part; one table of weights that a command writes from the result files; a check that every class ran in some part.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one planner.** `tools/ci/shards.py` deals the test classes of a suite to jobs, and within a job to processes. It reads the classes from the built assembly (`--list-tests`), so a new class is always in. The weights stand in `tools/ci/test-seconds.json`; a class that is not in it weighs by its number of tests. The heaviest class goes first, always to the lightest part, and ties go by name: every job computes the same plan. A command writes the table from result files. The two filters of `test-host` and their guard go.
- **D2, several processes in one job.** A job runs its parts at the same time, each a `dotnet test --no-build` process of its own with its own results folder and its own temporary folder. How many processes, and how many threads each, comes from measuring (time and peak memory, on the runner of CI and on a machine of 4 cores and 15 GB) and stands once. A part that fails does not stop the others; the log shows whole outputs, one part after the other, and ends with the failed tests.
- **D3, nothing is left out.** The planner fails if a class is in no part or in two. After the run, a part whose result files lack one of its classes fails. No test is removed, skipped, repeated until green or given a longer limit. A test that fails only beside another process is repaired at its cause (a fixed path, a fixed port) or runs in the last, quiet step with the reason written there.
- **D4, what measures real time stays alone.** The two live clients, the load bots and whatever else times real processes run with nothing beside them, in the job that has room for them.
- **D5, few more jobs.** Desktop and server get at most two jobs each. The run has at most two jobs more than today.
- **D6, the local gate runs the same way.** `tools/ci/verify.sh` uses the planner for the long suites, as one job with several processes. It still takes its steps from `ci.yml`, stops after the first failed suite and names the failed tests.
- **D7, the build no longer holds everybody** (part 2). "Build once" becomes two jobs: what the server tests need, and what the desktop tests need. Each test job waits only for its own; "Test suites" waits for what it reads. Contracts and engine are compiled in both; that is the price. No solution is built or evaluated twice within a job, and the build output that is uploaded holds only what the test jobs read. A cache of compiled output between runs is not part of this.
- **D8, the guards stay as strict.** `CiCoverageTests` still proves that every layer solution is built, every test project runs, `CI OK` waits for every job, and every script in `tools/ci` has its self-test run in CI. The self-test of the planner covers: every class once, the same plan twice, a new class, one class heavier than a whole part, class names of which one begins with another, a missing result.

## Tasks

Two pull requests, both by you: **part 1** is D1 to D6, **part 2** is D7. Start part 2 when the coordinator says so.

1. Before any change, take the timings above again from the newest green run, with the seconds per class.
2. The planner with its self-test, then the table from a run that has 291 if it is on master by then.
3. The desktop suite in processes on this machine. Compare the count of tests and the seconds with the single run; repeat it three times. Then the Host suite the same way, then the PostgreSQL stores (each test creates its own database; look at the connections the server allows).
4. The workflow, the guards, the gate, the documents that state how long the gate takes.
5. Part 2: the two build jobs. Give for each job what it waits for and what it downloads.

## Constraints

- No new package, action or service, and no larger runner. Python 3 of the runner, standard library only.
- The steps `dotnet build|test <solution>.slnx` that `verify.sh` and the guards read keep one readable shape; if a long suite gets another line, gate and guards read that one too.
- Keep `cancel-in-progress`, the rule that master tests everything since its last green run, the record of the tested tree and the retention of artifacts as they are.
- Files of tests are touched only for D3. Many branches are open: such an edit is one or two lines.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`. Because the runner of CI is the subject here, up to four measuring pushes without it are allowed for each part.

## Definition of done

- [ ] Part 1: on the pull request's own CI no test job takes more than 420 s, set-up included, and the run ends in at most 13 minutes; without 291 on master the server jobs may take 540 s.
- [ ] Part 2: the run ends in at most 10 minutes when no job waits for a runner.
- [ ] The number of tests that ran is the same as before, for each suite; both numbers are in the pull request.
- [ ] The sum of runner seconds of a run does not grow by more than 10 %.
- [ ] The local gate takes at most 60 % of its former time on the same machine; both figures are in the pull request, with the peak memory.
- [ ] Three runs in a row are green without a repeated job.
- [ ] A class taken out of the plan by hand makes the check fail (shown once).
- [ ] If a time goal is missed, the pull request names the classes or steps that hold the rest; no goal is met by breaking D3.

## Verification

```bash
python3 -I tools/ci/shards.py self-test
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What a single test costs (291 has the cave search and the snow test), the pictures of `SmithStagePictureTests`, the image and the Debug job.
- Skipping a part because its inputs did not change since a green run. Give in the pull request what it would have saved over the last twenty runs.
- Deployment and release workflows.
