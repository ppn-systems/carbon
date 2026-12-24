# 75 — Remove code, data and texts nobody uses

> **Type:** refactor
> **Scope:** `contracts`, `engine`, `server`, `graphics`, `desktop`, `resources`
> **Depends on:** none; 70 to 78 run in parallel, so delete whole members and leave the rest of a file alone
> **Declared paths:**
> - `engine/**`
> - `server/**`
> - `graphics/**`
> - `desktop/**`
> - `contracts/**` (comments and unused helpers only)
> - `resources/localization/*.ini`, `resources/config/**`, `resources/art/**`
> - `tools/audit/**`
> - `docs/**` where a document names something removed
> - `tests/**`

## Context

The owner asked for dead code to go. `tools/audit` finds candidates; `tools/audit/README.md` explains each tool and its blind spots.

## Findings

- Verified: `tools/audit/DeadCode` reports types and members no code references, or only tests do. `config_keys.py`, `i18n_keys.py` and `art_entries.py` report unused data.
- Verified: `i18n_keys.py` reports 33 keys without a builder on `master`, among them `appearance.hair*`, `appearance.eyes*`, `appearance.skin*`, `race.body.*`, `inventory.stat.*` and `quest.chapter.*`. Suspected: some are built from a prefix in data; check each.
- Suspected: ten features written in parallel left duplicate helpers and unused hooks, for example the reserved world command kinds 112 to 115.

## Tasks

1. Run every audit tool on `master` and go through every candidate.
2. Delete what has no user in product code, together with tests that only test it. Keep what a mod, the packet generator, reflection or an accepted ADR needs, and say so in the PR.
3. Teach a tool about a false report when that is a small change.
4. Run the tools again until every remaining line is explained.

## Constraints

- Never reuse or delete an opcode, a packet or a persisted enum value; retired numbers stay reserved.
- Wrong result: deleting something that is unused because of a missing call. Say which candidates look like a forgotten feature and leave those.
- Only deletions and what they force. No renames, no moves.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR has a table: tool, candidates before, removed, kept with the reason, candidates after.
- [ ] Lines removed per layer are given.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run --project tools/audit/DeadCode -c Release -- . /tmp/deadcode.tsv
tools/ci/verify.sh --merge-master
```

## Out of scope

- Splitting classes, merging duplicate rules (later prompts).
