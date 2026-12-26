# 180 — Audit tools that find what is there, and a gate that shows why it failed

> **Type:** fix
> **Scope:** `tools`
> **Depends on:** 156 (merged)
> **ADR:** none
> **Declared paths:**
> - `tools/audit/**`
> - `tools/ci/verify.sh`
> - `tools/screenshots/Carbon.ScreenshotTool/ArtShowcaseRunner.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/Program.cs`
> - `docs/enhancement.md`
> - `docs/art/**` (stale references only)
> - `docs/adr/**` (stale references only, no decision)
> - `docs/*.md` (stale references only)

## Context

The tools under `tools/audit` guide clean-up work, so a wrong row costs somebody an afternoon or a feature. Reading them showed:

- `WireAudit` counts `packet.Field!` as a write: `Classify` treats every `PostfixUnaryExpressionSyntax` as `++` or `--`, and the null-forgiving operator is one of them. A field that is only read then looks written.
- `WireAudit.SidesOf` and `IsReachable` put an unfinished answer into their memo as a guard against cycles. A member that is asked while its cycle is still open keeps the partial answer: a member of a recursive group can stay "unreachable" or lose a side for good, and the result depends on the order of the files.
- `WireAudit.csproj` and `DeadCode/Program.cs` name `docs/audit/2026-11-…`, and `stale_doc_refs.py` has an option for that folder. The folder is gone; the reports stand in `docs/archive/2026-11-audits.md`.
- `ArtShowcaseRunner` returns 0 when the art could not be loaded, so `filmstrip.sh` reports success with no picture.
- Documents tell the reader to run `Carbon.Desktop --showcase`; the option belongs to `tools/screenshots/Carbon.ScreenshotTool`.
- `verify.sh` runs the tests with `-v quiet`, which prints the name of a failing test but neither its message nor its stack. A failure that does not come back is then lost; that happened twice.

Counts and lines are from `f6a9ab0f`. Check each statement before you act on it.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- `Classify` counts only `++` and `--`, before and after the name.
- Reachability and sides are computed forward from the entry points over the graph of callers (a work list until nothing changes), not by recursion with a memo. The result does not depend on the order of files or members; run the tool twice with the projects in reverse order and compare.
- The rules of `WireAudit` that can be tested without a workspace (classification of an expression, spread over a graph) get a self test inside the tool, started with `--self-test` as `tools/ci/scope.py` does it: small sources in the code, no test project and no new package.
- After the fix run `WireAudit` and `DeadCode` on master and put what they find now and did not find before into the pull request as a table: member, what the tool says, and whether a reader confirms it. Remove nothing in this pull request.
- `--include-audit` and every mention of `docs/audit/` go. Every stale path that `stale_doc_refs.py` reports is corrected, so that it ends with 0. A type or member that no longer exists is corrected in `docs/*.md` and `docs/art`; in accepted ADRs and in `docs/execution` such a name is history and stays, and the tool lists those under a heading of their own instead of among the faults.
- `ArtShowcaseRunner` returns 1 with a message on the error stream when a sheet could not be drawn.
- `verify.sh` prints message and stack of each failing test (`--logger "console;verbosity=minimal"` beside `-v quiet`) and keeps its other output as it is. Prove it once with a test that fails on purpose and is not committed.

## Tasks

1. `WireAudit`: self test first, red for the two faults; then the fixes; then the table.
2. The stale references.
3. The showcase and the gate script.

## Constraints

- Tools only; no product code and no test project changes.
- Zero warnings, no new package.
- Stay strictly inside `Declared paths`; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `--self-test` fails on the old code for both faults and passes now; the order of the projects does not change the report.
- [ ] `python3 -I tools/audit/stale_doc_refs.py` and `--instructions` end with 0.
- [ ] `filmstrip.sh` fails when the art cannot be loaded (shown with an empty resource folder).
- [ ] The output of `verify.sh` for a failing test is shown in the pull request.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
tools/audit/wire-audit.sh
python3 -I tools/audit/stale_doc_refs.py
python3 -I tools/audit/stale_doc_refs.py --instructions
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Removing dead code the tools find, the CI workflow (prompt 156), the capture scenarios.
