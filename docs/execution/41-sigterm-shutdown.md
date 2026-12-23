# 41 — Save the world when the server receives SIGTERM

> **Type:** fix
> **Scope:** `server/host`
> **Depends on:** none. Runs in parallel with 38, which also edits `server/Carbon.Host` (configuration and composition), and 40, which edits `tests/server/Carbon.Host.Tests`.
> **Declared paths:**
> - `server/Carbon.Host/Program.cs`, `server/Carbon.Host/Lifecycle/**`
> - `deploy/**`
> - `tests/server/Carbon.Host.Tests/**`

## Context

`docker stop`, `docker compose up` with a new image and most supervisors end a process with SIGTERM. The server ends at once on it, so up to about ten seconds of progress of every player is lost at each restart.

## Findings

- Verified: `Program.cs` requests shutdown only from `Console.CancelKeyPress`. Nothing in the repository handles SIGTERM.
- Verified: the executor of prompt 37 sent SIGTERM to the published server: exit code 143 and no shutdown log. SIGINT ended it with code 0.
- Verified: `WorldTickRunner.RunAsync` flushes every ten seconds and once more when its token is cancelled. The final flush exists; SIGTERM never reaches it.
- Verified: `deploy/docker-compose.yml` sets no `stop_grace_period`, so Docker kills the server ten seconds after SIGTERM.
- Suspected: the final flush and the wait for background builds can take longer than that with many players. Measure what you can and choose the grace period from it.

## Tasks

1. SIGTERM starts the same orderly shutdown as Ctrl+C: queued commands answered, dirty state flushed, exit code 0. A failed tick still exits non-zero.
2. A repeated signal during shutdown does not cut the final flush short.
3. `deploy/docker-compose.yml` gives the server enough time to finish.
4. A test starts the real host as a process on a temporary SQLite database, makes state dirty that no periodic flush has saved, sends SIGTERM, and reads the saved state back from the database. It fails without the change.

## Constraints

- Use what .NET offers for signals; no new dependency. It must work in the Native AOT build, and Ctrl+C on Windows must keep working.
- Wrong result to avoid: a handler that returns before the flush has ended, so that the runtime ends the process anyway.
- Wrong result to avoid: a test that passes because the periodic flush or a disconnect saved the state. Show in the PR why it cannot.
- If a real process test cannot make dirty state without a client library change, test the signal with a process and the flush through `HostLifetime`, and say so in the PR.
- The test cleans up its process and files when it fails, uses free ports, and skips on Windows with a reason.
- Keep edits in `Program.cs` to the signal lines; prompt 38 edits the same file.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The test of task 4 passes, and the PR shows it failing without the change.
- [ ] The published Native AOT server, sent SIGTERM, logs its shutdown and exits with code 0; the PR has the log lines and the time it took.
- [ ] SIGINT behaves as before.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet publish server/Carbon.Host -c Release -r linux-x64
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The flush interval, saving after a crash or SIGKILL, and a notice to players before a restart.
