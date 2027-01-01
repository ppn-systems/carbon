# 437 — Names that say what the server's parts are

> **Type:** refactor
> **Scope:** `server/Carbon.Runtime`, `server/Carbon.Host`, the sinks' interfaces
> **Depends on:** 435 (merged), ADR-222. Prompt 436 (`app/`, `desktop/`) may run beside this one
> **Declared paths:**
> - `server/`
> - `tests/server/`, `tests/shared/`, `tests/architecture/Carbon.Architecture.Tests/`, `tests/desktop/Carbon.Desktop.Tests/`, `tools/`, `.github/`: only the names this prompt changes
> - `AGENTS.md`, `ARCHITECTURE.md`, `CONTRIBUTING.md`, `.claude/skills/`, `docs/` except `docs/adr/` and `docs/archive/`: only names and paths
> - `docs/execution/437-names-that-say-what-the-servers-parts-are.md`, `docs/archive/execution/0400_0500/`

## Context

The owner asked for the names of classes and namespaces in the two projects to be set right as a whole. Most of `Carbon.Runtime` was written while it was part of the program, so its types are called `Host…`. ADR-222 D3 keeps that word for the executable. Other names disagree with each other: the same role has two suffixes, and the local world has four words.

## Findings

- Verified on the branch of 435: in `Composition/` eleven records `Host…` hold the built parts of the server, beside folders by subject and `Steps/`, which build them.
- Verified: of 31 sinks, 24 end in `OutboundSink` and 7 in `Sink`; a sink is always outbound. Their interfaces stand in `Carbon.Abstractions` and differ the same way.
- Verified: the world a player owns is called `Singleplayer`, `Sidecar`, `LocalWorld` and `LocalNetwork`/`Lan` in one folder, `Lifecycle/Singleplayer`.
- Verified: `Composition/Runtime` holds the composition of mods and one comparison of world settings; `Composition/Startup` registers the network's parts.
- Verified: `HostRuntimeOptions` is read from the section `[HostRuntime]` of the operator's file, and Nalix derives the section from the name of the class.

## Tasks

1. The built parts: `Composition/Host<X>` becomes `Composition/Parts/Server<X>` for Accounts, Chat, Commands, Community, Content, Monitoring, Network, Settings, Stores, Wire and Worlds; `HostModdingRuntime` becomes `ServerModding` there.
2. The rest of `Composition/`: `HostCommandComposition` becomes `CommandComposition`; `HostModdingComposition` becomes `ModdingComposition` in `Composition/Modding`; `WorldSettingsComparison` goes to `Composition/Steps`, whose step it serves, and `Composition/Runtime` disappears; `Startup` becomes `NetworkComposition` in `Composition/Network`.
3. The run: `HostLifetime` becomes `ServerRun`, `HostExitCode` and its extensions `ServerExitCode…`, `HostReadyNotice` `ReadyNotice`, `ConfigHotReloadWatcher` `ConfigWatcher`.
4. Sinks: one suffix, `Sink`, for the types and their interfaces alike, and for the tests and doubles named after them.
5. The world a player owns is `LocalWorld` in names of types, members and folders of both projects: `Lifecycle/Singleplayer` becomes `Lifecycle/LocalWorld`, `SidecarWorldTerms` `LocalWorldTerms`, `SingleplayerSettings` `LocalWorldSettings`, `LocalNetworkControl` `LocalWorldDoor`, and so on. `Lan` stays for what is sent to the near networks.
6. `Carbon.Host`: `HostBoundary` becomes `ProgramBoundary`, `SettingsStep` `SettingsReader`, `ServerConsoleCommandLoop` `ConsoleCommandLoop`, `SingleplayerControlChannel` `LocalWorldChannel`.
7. `HostRuntimeOptions` becomes `RuntimeOptions` (the client has a `ServerOptions` already), and with it the section of the operator's file becomes `[Runtime]` (the owner agreed on 2027-01-01). The keys keep their names. Change every shipped file, script, container file, document, message (`LaunchCheck`, `NetworkStep`) and test that names the section. If Nalix already reads a section of that name, open a blocker issue.
8. Read every other name of the two projects once against what the type does. Change one only where it says something untrue or the same role has another word next to it, and list each with a reason. A name that is merely not the best stays.

## Constraints

- No line changes but names, `using` lines, comments that name a renamed thing, and file places. Do it by script, one commit for each task, each of which builds `Carbon.slnx`.
- Names that are data keep their value: the keys of the operator's file, environment variables and arguments (`--singleplayer`, `CARBON_SINGLEPLAYER_…`), the lines on standard output, log categories and texts, numbers of exit codes, file names, opcodes. The one exception is the section of task 7. An old file is not read under its old name and nothing translates it (no compatibility with older versions); a test shows that a key under `[Runtime]` reaches the launch.
- The plausible wrong result: another class of options renamed, or a place missed that still writes `[HostRuntime]`, and settings silently fall back to their defaults. `git grep HostRuntime` finds only accepted ADRs and the archive at the end.
- Another: a name taken twice. Look for the new name in `server/`, `engine/` and `contracts/` first; on a clash, choose the nearest name that says the same and list it.
- Another: a guard, allowlist, shard or test weight that names the old type or folder and now matches nothing.
- `SingleplayerSettings` and others in `contracts/` or `app/` with like names are not touched.
- A test class takes the new name of its subject; no test is lost. Give the number of each suite before and after.
- Accepted ADRs and the archive keep the old names.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] No type, member or folder of `Carbon.Runtime` has `Host` in its name but what is data; the pull request lists those.
- [ ] `git grep -E "OutboundSink|Sidecar" -- server` finds nothing but data, listed.
- [ ] The pull request has one table of old and new names, and the script that undoes them shows that nothing else changed.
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

- `Carbon.Application`, `Carbon.Handlers` and `Carbon.Abstractions` beyond the sinks' interfaces and what they force.
- Dividing or joining types, and any change of behaviour.
