# 435 — A server that starts as an object

> **Type:** refactor
> **Scope:** `server`
> **Depends on:** 433 (merged), ADR-221 D8. Prompt 434 (`desktop/` to `app/`) may run beside this one
> **Declared paths:**
> - `server/`, except `server/Carbon.Application/Identity/`, `server/Carbon.Application/Commands/` and `server/Carbon.Handlers/Identity/`
> - `tests/server/`, `tests/shared/`, `tests/architecture/Carbon.Architecture.Tests/`, `tests/Directory.Build.props`, `tests/*.slnx`, `Carbon.slnx`
> - `tests/desktop/Carbon.Desktop.Tests/Live/`, and other files of `tests/desktop/`, `tools/`, `deploy/`, `script/`, `.github/`: only names, paths and references that the new project forces
> - `AGENTS.md`, `.claude/skills/`, `docs/technical/`: only names and paths
> - `docs/execution/435-a-server-that-starts-as-an-object.md`, `docs/archive/execution/0400_0500/`

## Context

On the PC the client starts `Carbon.Host` as a separate program and steers it through arguments, environment variables, standard input and standard output. That stays. ADR-221 D8 wants the same server to be able to run inside another program, for a machine that has no such processes. Nothing for a phone is built here: this prompt makes the server startable, steerable and stoppable as an object, and leaves the executable as a thin shell around it.

## Findings

- Verified on `master`: `Program.StartAsync` opens the parts in order and closes them in reverse; `HostBoundary` turns refusals into exit codes. So a start is already one call, but it takes the arguments of a program.
- Verified: the process is touched in these places: `SettingsStep` (environment), `StopRequest` (Ctrl+C) and `TerminationSignal` (SIGTERM), `ParentProcessWatchdog` (standard input and the parent's process id), `HostReadyNotice` and `LocalNetworkComposition` (lines on standard output that the client reads), `ServerConsoleCommandLoop`, and `ContentStep` (files beside the executable).
- Verified: `SettingsStep` and `Startup` use the process-wide `ConfigurationManager.Instance` and `InstanceManager.Instance` of Nalix, and the client configures `PacketRegistry` and `ObjectPoolManager` for its own process.
- Reported: a comment in `HostLifetime` says that Nalix's own Ctrl+C handler disposes `InstanceManager` early. What else of Nalix outlives a stopped server is not known; Nalix has no source here.
- Verified: `LiveServer` in the client's tests already runs a server beside a client in one process, composed by hand for the test.

## Tasks

1. Begin with the question that decides the rest: in one process, start a server, connect a client, stop it, and do the same again with another world. Write it as a test with the real composition, not `LiveServer`'s. Report what of Nalix stands in the way and how you go round it. If it cannot be done without a change to Nalix, open a blocker issue with the evidence and go on with the tasks that do not need it.
2. Make a library `Carbon.Hosting` of everything in `Carbon.Host` but the shell. It is handed its settings as values, its folders, its loggers and a token. It gives back an object that says when it is ready and on which ports, takes the requests of a local world (pause, cheats, game mode, the door to the local network, sending a guest out) as calls, tells of the door's state, and stops in order.
3. `Carbon.Host` keeps the arguments, the environment, standard input and output, the signals, the watch on the parent, the console commands and the exit codes, and turns them into those calls.
4. Hold the line with a guard: `Carbon.Hosting` does not name `Console`, `Process`, environment variables, signals or the folder of the executable.

## Constraints

- The executable behaves as before, seen from outside: the same arguments and variables, the same lines on standard output and error, the same exit codes, the same log lines, the same files in the same places, the same order at start and stop with the same time limits (ADR-175).
- The client is not changed: it starts and steers `Carbon.Host` as today, and `RealLocalHost` passes unchanged.
- The plausible wrong result: a second world that runs on what the first one left (an old connection hub, a closed pool, settings or ports of the first). The test of task 1 must fail for that; show it by leaving something behind on purpose.
- Another: a stop that returns before the world is saved and the stores are closed. The folder can be deleted and the same world opened again at once after the stop.
- Another: a check that only the shell made, and that an embedded server would now lack. The secret of the launch and the loopback gate hold for both (ADR-064).
- Nobody but the shell and the tests references `Carbon.Hosting` now. No Android or iOS project, and no in-process `ILocalWorld`, is written.
- No packet, stored data, config or balance changes. No sign-in rule changes.
- The tick allocates nothing new. Native AOT of `Carbon.Host` stays without warnings.
- No test loses an assertion.
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The test of task 1 passes with the real composition: two worlds, one after the other, with a client, in one process.
- [ ] `Carbon.Host` holds only the shell, and the guard was seen to fail with a planted `Console` in the library.
- [ ] The lines, variables and exit codes the client and the operators rely on are covered by tests that were there before or are added first.
- [ ] `dotnet publish` of `Carbon.Host` with Native AOT gives no warning, or the pull request says that this environment could not run it.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release --filter "FullyQualifiedName~Carbon.Desktop.Tests.Live."
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A server inside the app on any machine, and the client's `LocalWorld`.
- Two servers at the same time in one process.
- Faults you find on the way: list them in the pull request, do not repair them.
