# 219 — The two Roslyn audits in parts, and the dead-code audit proves itself

> **Type:** refactor
> **Scope:** tools
> **Depends on:** 180
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `tools/audit/WireAudit/**`
> - `tools/audit/DeadCode/**`
> - `tools/audit/wire-audit.sh`
> - `tools/audit/README.md`

## Context

`tools/audit/WireAudit/Program.cs` has 876 lines: the arguments, reading the sources, five nested types, compiling, the graph of callers, the classification of an expression, the collection of uses and the Markdown. `tools/audit/DeadCode/Program.cs` has 527 lines in one static class with a static dictionary (`s_methodGroups`) that every pass writes; one method of about 170 lines loads the solution, binds the trees, collects candidates and writes the report. Prompt 180 gave `WireAudit` a self test after two of its rules had been wrong for weeks. `DeadCode` has none, and prompts 75, 96, 160 and 181 deleted code because of its report.

Two statements of `WireAudit` are wrong: its summary says a reference inside `graphics/` counts for whoever calls the member, while `SideOf` counts all of `graphics/` as client; the report's column "Engine/graphics refs" therefore shows only the engine.

The plan was made by reading master; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- `Program` of each tool reads the arguments, composes and returns the exit code. Nothing else.
- `WireAudit` gets one type per file and per job, without nested types: the source files (`SourceTree` or a better name), `Side` with the one rule that maps a path to a side, `AuditCompilation` (parses, finds the references), `ContractDeclarations` (packets, fields, opcodes, enum values, types), `CallGraph` (callers, sides, reachability, with `Spread` as its own type), `FieldAccess` (what `Classify` does today), `UseCollector`, `WireReport` (Markdown only, reads a finished result).
- `DeadCode` gets: the loading of the solution, `SymbolKeyComparer`, `Origin` and `Origins`, `SymbolUses` (records and answers; the method groups live in it, not in a static field), `Candidates` (which members and parameters are judged), `DeadCodeReport` (the TSV and the counts).
- `DeadCode --self-test` works like the one of `WireAudit`: small sources held in the tool, compiled without a workspace. It covers at least: a type whose members only call each other is unreferenced; a member that only a test names is `test-only`; a use through an interface, an override, an extension method, a `foreach` pattern, a constructor initializer and a partial method counts; a parameter used only in a base call counts; a method group keeps its parameters; an enum value and a member with an attribute are never candidates.
- The reports do not change, byte for byte, apart from the corrected column title and the summary of `WireAudit`. `--reverse` gives the same report.
- Both tools stay outside the product solutions, with their own package lists as today.

## Tasks

1. Before the first edit run both tools on this branch and keep the reports (outside the repository). Write the self test of `DeadCode` against the old code; if a case is red, that is a finding: fix it in a commit of its own and list what the report shows differently.
2. `WireAudit` in parts, then `DeadCode` in parts.
3. Compare the reports with the kept ones.
4. `README.md` of the folder: the self test of `DeadCode`, and what each tool is made of in one line.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback.
- Zero warnings, no suppression beyond the two `NoWarn` entries that stand there today, no new package, no new project.
- Keep out: the Python audits, `tools/ci`, `tools/balance-sim` (prompt 220), `tools/screenshots`.
- Beside this prompt may run: every other prompt. Prompt 154 changes one line of `WireAudit/Program.cs` (the list `s_receiveMethods`); take it over when it lands first.
- Stay strictly inside `Declared paths`. Anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Both reports are identical before and after apart from the column title; the pull request shows the command that compared them.
- [ ] Every case of the new self test fails when its rule is broken; say how you tried it.
- [ ] No file of the two tools holds more than one top-level type or more than about 250 lines; the pull request shows a table of the classes with their lines.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
tools/audit/wire-audit.sh /tmp/wire-after.md
dotnet artifacts/bin/WireAudit/release/WireAudit.dll --self-test
dotnet run --project tools/audit/DeadCode -c Release -- --self-test
dotnet run --project tools/audit/DeadCode -c Release -- . /tmp/deadcode-after.tsv
python3 -I tools/audit/naming.py
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Deleting what the audits report. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
