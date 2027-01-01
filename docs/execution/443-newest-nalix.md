# 443 — Upgrade the Nalix packages to their newest versions

> **Type:** chore
> **Scope:** `packages`, `server`, `app`
> **Depends on:** none. Prompt 444 (a local world that keeps its database small in memory) starts after this one is merged.
> **Declared paths:**
> - `Directory.Packages.props`
> - `.claude/skills/csharp-style/SKILL.md`
> - `server/**`
> - `app/**`
> - `desktop/**`
> - `tests/**`
> - `tools/**`
> - `docs/technical/persistence.md`
> - `docs/technical/server-operations.md`

## Context

The owner asked for the newest Nalix packages and the newest `Nalix.Database`. Carbon is on 14.4.6 for all fourteen entries. The packages no longer move together: the core, the database and the extensions are released apart. ADR-218 and ADR-219 name 14.4.6 as the version they were written for; an accepted ADR is not rewritten, and a version bump needs no new one.

## Findings

Read from nuget.org, the packages themselves and the public source (`https://github.com/ppn-systems/nalix`, which can be cloned to read; it is not part of this repository).

- Verified: the newest versions are
  - 14.4.8: `Nalix.SDK`, `Codec`, `Hosting`, `Network`, `Runtime`, `Framework`, `Environment`, `Abstractions`;
  - 14.4.13: `Nalix.Database`, `Nalix.Database.Abstractions` (they ask for core 14.4.7 or later);
  - 14.4.6: `Nalix.Observability`, `Nalix.Observability.Contracts`, `Nalix.Rbac`, `Nalix.Rbac.Contracts`. Nothing newer exists, and they accept a later core.
- Verified: `Directory.Packages.props` is the only file that sets the version. `csharp-style` says "the Nalix packages move together", which stops being true.
- Verified: no public member that Carbon could call was removed in the core. In `Nalix.Database.Abstractions` the constructors of `IndexSchema`, `TableIndex` and `OrderedTableIndex` changed; generated code calls them, and the generator ships in the package.
- Changes that act without a line of ours:
  - Database: the data source now runs the automatic checkpoint itself (`AutoCheckpointIntervalSeconds`), not the `DatabasePartition`. It runs on a pool thread, writers wait, and it is skipped when nothing was committed. `CarbonDatabase.OpenDirectory` sets 300 seconds and had it through the partition before.
  - Database: after a transaction that cannot be undone completely, the data source refuses reads, writes and checkpoints until it is opened again.
  - Database: a directory lock file `db.lock`, and recovery of damaged logs that judges more cases than before.
  - Runtime: an exception that leaves the dispatch pipeline is now answered to the client, and a refused request that carries a sequence id is answered within the directive cooldown.
  - Runtime: the grace period of a slow consumer starts when its broadcast queue fills.
  - Network: the handshake deadline starts when the server begins to read, and `NetworkWebSocketOptions.SendTimeoutMs` (30 seconds) now covers packets, replies and broadcasts; a send that runs out of it after its write began closes the connection.
  - SDK: the handshake throws the new `ServerIdentityException` when the server cannot prove its key.
- Suspected: `DatabaseGuard.CheckDirectoryBeforeOpen` refuses a directory that holds files but no `snap_*.dat` or `wal_*.seg`. A start that ends after `db.lock` is written and before the first log exists would leave a directory that is refused for ever. Check it.
- Suspected: `HandshakeRefusal` in `app/Carbon.App.Networking`, which calls `HandshakeAsync`, or what stands above it, catches the type thrown before. Find what it catches and whether `ServerIdentityException` still ends in the same message and is not retried as a lost connection.
- Suspected: a database written with 14.4.6 opens with 14.4.13; the snapshot version byte is 1 in both. Check it with a real directory, as task 4 says.

## Tasks

1. Set the versions above and give the comment in `Directory.Packages.props` words that stay true: three groups, each at its newest.
2. Make everything build, Release and Debug, and fix what a new diagnostic reports at its cause.
3. Settle the two suspected findings about `DatabaseGuard` and `ServerIdentityException`, with a test for whatever you change. If nothing needs a change, name the code or test that shows it in the PR.
4. Before the bump, write a database directory with the current packages (accounts, characters, chunk deltas, mail), close it cleanly once and once without `Dispose`, and keep both copies outside the repository. Open both after the bump and say in the PR whether all rows are there. Old worlds need no support (ADR-119), so a failure is a fact to report and not a blocker, as long as it ends in the refusal of `DatabaseGuard` and the directory is left as it was.
5. Show that the automatic checkpoint still runs and once per interval, and that a commit made before a stop without `Dispose` is there after opening again.
6. Correct the sentence in `csharp-style` and any sentence of the two named documents that the upgrade makes wrong.

## Constraints

- Do not silence a `NALIX` or `NLXDB` diagnostic with a pragma, `NoWarn`, `.editorconfig` or `SuppressMessage`.
- Adopt no new feature: no encryption, rescue opening, tiered tables, schema version option or `Nalix.Database.Hosting`. Tiered tables are prompt 444.
- Allocation budgets stay as they are. A budget that fails after the upgrade is a blocker, not a number to raise.
- No option is tuned. Where a default or its meaning changed, say in the PR what it means for Carbon.
- A player must not see a second answer: where a Carbon handler already answers its own failure, show that the new answer of the runtime does not come on top of it.
- Do not add a database directory or a package to the repository.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change. The wide paths are for what the upgrade breaks, not for other improvements.

## Definition of done

- [ ] `Directory.Packages.props` holds eight entries at 14.4.8, two at 14.4.13 and four at 14.4.6.
- [ ] `dotnet build Carbon.slnx` ends with 0 warnings and 0 errors in Release and in Debug.
- [ ] `dotnet list Carbon.slnx package --include-transitive` shows one version of each `Nalix.*` package, without a downgrade.
- [ ] The diff adds no suppression and raises no budget.
- [ ] The PR gives the results of tasks 3, 4 and 5 and what each change in the findings means for Carbon.
- [ ] The server published with Native AOT builds with 0 `IL2xxx` and `IL3xxx` warnings, or the PR says what the environment could not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet build Carbon.slnx -c Release
dotnet build Carbon.slnx -c Debug
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Every package that is not `Nalix.*`, and open Dependabot PRs.
- The text of accepted ADRs.
- The schema version of Carbon and the wire protocol.
