# 156 — CI that keeps up with four runners

> **Type:** ci
> **Scope:** `.github`, `tools/ci`, `tests/architecture`
> **Depends on:** none; the branch already holds the CI change of prompt 117 (pull request 469)
> **ADR:** none
> **Declared paths:**
> - `.github/workflows/ci.yml`
> - `.github/actions/**`
> - `tools/ci/**`
> - `tests/architecture/Carbon.Architecture.Tests/CiCoverageTests.cs`
> - `tests/architecture/Carbon.Architecture.Tests/Ci*.cs`
> - `tests/server/Carbon.Host.Tests/TestDatabase.cs`
> - `tests/server/Carbon.Host.Tests/OnEachProvider*.cs`
> - `docs/persistence.md`
> - `CONTRIBUTING.md`
> - `.claude/skills/review-gates/SKILL.md`
> - `.claude/skills/testing-style/SKILL.md`

## Context

GitHub gives this organization four runners at a time. On 2026-12-24 fourteen runs waited, the oldest run of `master` for almost two hours, and every merge adds one more full run. A pull request that is ready waits hours for its result. The repository is public, so the minutes are free: the time is the cost.

The branch starts from master `8519abc0` merged with the approved heads of the pull requests 456, 466, 467, 469 and 480. Pull request 469 adds the job "Build the server image" and the scope `image`. Those changes are not yours; they leave your diff when you merge `origin/master` later.

## Findings

Measured on the runs 51646189196 and 51647912865.

- Verified: a full run costs about 2,900 runner seconds. Seconds per job: PostgreSQL stores 448, server d-o 301, Debug build and drawn frame 269, build once 232, server p-r 192, desktop 147, server a-c 145, engine shards 75, 62, 61, 60 and 52, architecture 50, graphics 48, engine coverage guard 44, contracts 34, server configuration 29.
- Verified: a test job spends 35 to 40 seconds on checkout, SDK, package cache, the build output and a restore before its first test. The five engine shards run 146 seconds of tests in 310 seconds of jobs. Contracts, graphics, server configuration and architecture run about 45 seconds of tests in 161 seconds of jobs. With four runners, many small jobs are slower than a few large ones.
- Verified: the job "Test PostgreSQL stores" runs 540 cases, of which 165 are on PostgreSQL. The other 375 are SQLite cases that the server shards run as well.
- Verified: `TestDatabase.Create` creates one database for each PostgreSQL case and `OpenWithSchemaAsync` builds the whole schema in it.
- Verified: a push to `master` always runs every job, whatever changed. While merges come one after another this is more than half of all runner time.
- Verified: the tree-dedup gate of a `master` push compares its tree with the tree of the pull request's head commit, with one request per candidate (22 seconds). A pull request run tests the merge commit (`refs/pull/N/merge`), whose tree is the one that reaches `master` when nothing was merged in between, so the gate misses runs that verified exactly this tree.
- Verified: the steps "checkout, setup-dotnet, cache, download, restore" and the inline Python that asserts that tests ran are copied into eight jobs.

## Tasks

1. **One home for each repeated step.** A composite action under `.github/actions/` prepares a job that runs tests from the build output. One script under `tools/ci/`, with a `self-test` like `postgres_tests.py`, asserts that a `.trx` holds executed tests. No inline copy stays.
2. **Large jobs instead of small ones.** One job runs the contracts, engine, graphics, server configuration and architecture suites one after another, each only when its scope asks for it, and goes on after a failed suite so that one run shows every failure. The engine runs in one process without shards. Its coverage guard job goes away because nothing is split any more.
3. **Two server shards that cannot miss a test.** Balance them by the measured seconds. The second is by construction the negation of the first, and a test in `CiCoverageTests` proves it from the workflow text. The guard job goes away.
4. **PostgreSQL in under three minutes.** The job runs only the PostgreSQL cases. Build the schema once into a template database and create each test database from it, and turn off `fsync`, `full_page_writes` and `synchronous_commit` on this throwaway server. `postgres_tests.py check` still fails when no PostgreSQL case ran. Tests that check the schema itself (creation, refusal of another version) still start from an empty database.
5. **A master push runs what it changed.** Use the same scope detection as a pull request, with the parent commit (`github.event.before`) as the base, and fail open to everything when that commit is missing or is not an ancestor. A scheduled run once a day and `workflow_dispatch` run everything. Move the detection out of the workflow into a script under `tools/ci/` with a `self-test` that holds one case per path rule, because two events use it now.
6. **The gate knows the tested tree.** `CI OK` of a green run stores the tree it verified as a small artifact named after the tree, kept for a few days. The gate of a `master` push asks for that one name. It still fails open.
7. **Fewer endings.** Join `Delete consumed artifacts` and `CI OK` into one job if the permissions allow it; otherwise leave both and say why.
8. Update `CiCoverageTests`, `docs/persistence.md`, `CONTRIBUTING.md` and the two skills where they describe the jobs, the shards or the seconds.

## Constraints

- No test that runs today may stop running. In the pull request give the number of executed tests per suite before and after, read from the `.trx` files of two runs.
- `tools/ci/verify.sh` reads the lines `run: dotnet (build|test) *.slnx` from the workflow. Keep that shape and prove with a full local run that it still runs every suite.
- Never cancel a run of `master`: the comment above `concurrency` stays true.
- A path that no rule knows runs everything.
- The plausible wrong result: a scope that is too narrow, so that a red change reaches `master` unseen. The self-test of the scope script holds at least: a contract runs every layer, an engine file runs engine, server, desktop, graphics and benchmarks, a resource runs engine, server and desktop, an unknown path runs everything, a push without a usable base runs everything.
- A job that fails names the failing suite in its title or summary, so nobody opens five logs.
- Pin nothing to this pull request: the numbers above are findings, not constants of a test.

## Definition of done

- [ ] A full run costs at most 1,900 runner seconds in total, and a pull request that touches only `desktop/` at most 650. Give both measurements from your own runs.
- [ ] The number of executed tests per suite is the same before and after, except that the SQLite cases of the PostgreSQL job run once instead of twice.
- [ ] Breaking one test in each of the joined suites makes the job red and names the suite (try it locally with the same commands, not on GitHub).
- [ ] Every script under `tools/ci/` that you add or change has a `self-test`, and the workflow runs it.
- [ ] `CiCoverageTests` fails when a job is missing from `CI OK`, when a test solution is not run, and when the second server shard is not the negation of the first.

## Verification

```bash
python3 -I tools/ci/postgres_tests.py self-test
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh
```

## Out of scope

- Other workflows, branch rules and the merge queue.
- Making single game tests faster.
