# 323 — A server start one can read

> **Type:** refactor
> **Scope:** server
> **Depends on:** nothing for part 1; 199 (all parts), 206 and 321 for part 2 (they change the world services of auction and vault, `AuthoritativeWorld` and `WorldDirectory`, and land first)
> **ADR:** none (ADR-111, ADR-119, ADR-128 and ADR-130 keep their rules; ADR-130 gets a dated line with its new numbers, as earlier prompts did)
> **Declared paths:**
> - `server/Carbon.Host/Program.cs`, `server/Carbon.Host/Startup.cs`, `server/Carbon.Host/Composition/**`, `server/Carbon.Host/Configuration/**`, `server/Carbon.Host/Lifecycle/**`
> - `server/Carbon.Infrastructure/Configuration/**`, `server/Carbon.Abstractions/Persistence/SchemaVersionException.cs`, `server/Carbon.Abstractions/Persistence/WorldSettingsMismatchException.cs`
> - `server/Carbon.Application/World/*.cs` (`WorldDirectory*.cs`, `AuthoritativeWorld.cs` and their new neighbours)
> - `server/Carbon.Application/World/{Admin,Auction,Creative,FastTravel,Hosting,Mail,Persistence,Quests,Storage,WorldChat}/**`
> - `server/Carbon.Abstractions/World/**`, `server/Carbon.Abstractions/Auction/AuctionTicket.cs`, `server/Carbon.Abstractions/Mail/MailTicket.cs`, `server/Carbon.Abstractions/Social/GuildVaultTicket.cs`
> - `tests/server/Carbon.Host.Tests/**`, `tests/shared/**`, `tests/architecture/Carbon.Architecture.Tests/**`
> - `docs/persistence.md`, `docs/server-settings.md`, `docs/adr/ADR-111*.md`, `docs/adr/ADR-130*.md`
> - Caller edits only: `server/Carbon.Application/Auction/AuctionService.cs`, `server/Carbon.Application/Mail/MailService.cs`, `server/Carbon.Application/Social/**`, `server/Carbon.Application/Chat/**`, `tests/desktop/Carbon.Desktop.Tests/**` (and the test of D3 on 3 and 4), `tools/load-bots/**`

## Context

`Program.RunAsync` is one method of about 490 lines. It reads the settings, takes the lock of a local world, opens the store, loads the content, builds the worlds and the services around them, fills the late slots of `SharedWorldState`, provisions the owners, builds the network and runs until the end. Which step needs which cannot be seen, and none can be tested without a process. The compositions it calls are lists, not divisions: `Startup.Build` takes 19 parameters, `HostStartupBindings.RegisterHandlers` 20, `HostCommandComposition.Create` 19, `AccountServices.Create` 16.

**How the process ends is told at six places**: a bare `return 2` in `Program`, 3 in `WorldLock`, 4 and 5 in two exceptions of the persistence, 0, 1 and 6 in `WorldTickStopReason` (with the comment "2 to 5 and 7 are other exit codes of the host"), 7 in `BusyPortReport`. The table for operators in `docs/persistence.md` is a seventh.

What a person who runs a server meets today, read in the code:

- **A setting that is refused ends in a crash.** `LaunchReader`, `OperationsOptions` and `DebugContentCheck` throw the right sentence, but nobody catches it: the process aborts with a stack trace. A refused config file (`RefusedConfigFile`) and a missing config folder end the same way.
- **The server says it is ready before it listens.** `Carbon.Host ready` and `CARBON_HOST_READY` are written before the network app starts; a server whose port is taken says "ready" and then ends with 7.
- **`--verify-boot` names a wrong seed.** It logs `world.WorldSeed`, which is that of the starter town (50501), not the seed the server was started with.
- **A network app that fails loses the last save.** `HostLifetime` knows three exceptions. Any other one (a port the system forbids, a fault while players are on) leaves it at once: the ticks are not stopped, no final save runs, and the stores are closed under the running loop.

`WorldDirectory` (640 lines and four partial files, 13 interfaces) builds the worlds (a constructor of about 110 lines), ties tower, rift and war to them, ticks them, saves them (who first, what a failure does), routes an operator's action, and forwards for chat, auction, mail, vault, quests and achievements. "Prepare in the world of the sender, finish in the world that prepared" stands three times, through an `object? Origin` in each ticket.

`AuthoritativeWorld` (1,095 lines, 11 interfaces) forwards twice what the directory has forwarded already: `Prepare…Async`/`Complete…Async` of auction, mail and vault, the fees and the nearby players of the chat, the season switch, the admin calls, the endpoint of the waystones. `AuctionTerms`, `MailTerms`, `GuildConfig` and `GuildCreateGold` each repeat "the economy's or the default". Only the waystone endpoint is used through its interface in the server; the others are implemented for the directory's calls and for tests.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Two pull requests: part 1 is D1 to D5, part 2 is D6 to D9.

- **D1, the start is a list.** `RunAsync` reads as the steps in their order, one line or two each: settings, store, content, worlds, the services around the worlds (chat, friends and guilds, parties, auction, mail, achievements), accounts, operations (countdown, status, heartbeat, backup, commands), network, run. Each step is a class under `Composition/` or `Lifecycle/` that takes the results of the earlier ones it needs and gives one result. Who opens something closes it; the order of closing stays as today: network, watcher, watchdog, services, stores, world lock, and the SIGTERM registration after them. The late slots of `SharedWorldState` are filled by the step that makes the part.
- **D2, a step takes parts, not lists**: at most seven parameters for every constructor and method of the composition. Parameters that are optional only because a test leaves them out become required parts; the tests get them from one place. No container, no locator, no bag of everything handed from step to step.
- **D3, one place for the end of the process.** One enum in `Carbon.Host/Lifecycle` holds all codes, 0 to 7, each with its sentence. The constants of the exceptions, of `WorldLock` and of `BusyPortReport` go, and the runner's reason is no longer a number by itself. No code changes its value or meaning except as D4 says. A test holds the enum against the table in `docs/persistence.md`, and 3 and 4 against what the client knows (`LocalHostReadinessProbe`, which stays as it is; the test of the client's numbers goes beside `LocalWorldStopTests`, the only suite that sees both).
- **D4, a refused start is a sentence and a code.** A step that refuses says why on standard error in one line, without a stack trace: 2 for everything the operator wrote wrongly (a variable, an argument, a config file with its name, no config folder), 3, 4 and 5 as today. Give refused settings an exception type of their own; do not catch `InvalidOperationException` as such. A refused config file is an `InvalidDataException` out of the content step alone: its name is that of `RefusedConfigFile.NameIn`, and `ServerGameConfig` gives one to each document it reads itself, since most of its refusals carry none today; what the engine refuses without one keeps its sentence. The rows of the documents for 1 and 2 say the new meaning. Any other failure before the run is one critical log line with the exception and code 1. A secret's value never stands in the line.
- **D5, the run keeps its word.** The ready lines are written once the listeners are open (`NetworkApplication.ActivateAsync` exists; see what it and `RunAsync` do together before you choose). An app that fails in any way stops the ticks, and the last save runs before anything is closed; the failure is logged and the code is 1, or 7 for a taken port as today. `--verify-boot` names the seed of the launch.
- **D6, the directory holds the worlds and ticks them.** Its other duties become classes of their own: building the worlds from the catalogue (ground before caverns, one shared state); tying tower, rift and war to the worlds; the save of all worlds (turns, who owes first, failures, observer, unsaved counts); the operator's desk (which world an action, a season or a look at the environment goes to). No partial file remains. `WorldLoader` and `WorldShutdown` are such classes already. A class that holds the worlds takes the list of them, stands beside the directory in `World/` and is named in `s_worldHolders` of `WorldCompositionTests` with its duty; no class in a feature folder and none that serves one world gets in. A world is still looked up only where ADR-130 D3 allows it: the desk and the tickets of D7 ask `WorldSessions`, which gets the question for a world by its id.
- **D7, a prepared step knows where it was prepared.** One generic class holds the rule of the tickets for auction, mail and vault, and one generic interface replaces the three `I…World` interfaces. What stands in a ticket is the port that prepared it, typed, not an `object`. A ticket that no world prepared completes at once, as today.
- **D8, callers ask the owner.** The members of `AuthoritativeWorld` that only forward go: chat fees and nearby players to `WorldChatService`, seasons to `SeasonRequests`, admin to `WorldAdminService`, cheats to `CreativeModes`, waystones and beds to `FastTravelService`, the terms to `WorldTables`, where "or the default" stands once as `GroundLoot` does. They are reached the way `WorldPorts` does it, over the connection. What takes the world's lock or orders several parts stays (enter, leave, save, stop, snapshot for a journey). Tests ask the owners too; forwarding is not rebuilt in `WorldSeams` or `TestWorld`.
- **D9, an interface nobody takes the world as goes from the world.** The numbers of `WorldCompositionTests` and `WorldDirectoryPartsTests` fall with it. The directory implements only what it does itself.
- **D10, the lists of the guards.** `s_worldHolders` may grow by the classes that take over a duty of the directory, each with its duty beside its name. `ADR-130` gets one dated line that names the question `WorldSessions` answers by world id.

## Tasks

1. First, on the old code, the recorded start, on the real process (`OperatorHostProcessTests.HostProcess`, in a file of its own so that the other suites that start a host can share it): for a public server, a local world and `--verify-boot`, the lines of the host in order without times, ports and keys; for each code from 0 to 7 that a process can be brought to, its code and its last line. Code 1 and 6 are proven at `HostLifetime` where a process cannot be made to fail.
2. Beside it the order of a stop: ticks end, waiting commands are answered, last save, friends and guilds, background builds, then the closing of app, stores and lock. And red on the old code, one test each: the four faults of the context, with a refused variable, an unknown argument, a broken `skills.json` and a missing folder for the first.
3. Part 1: D3 and D4, then the steps of D1 one by one, each a commit that deletes what it replaces, then D2 and D5.
4. Part 2, on the old code first: tests of the save order (a world that owes goes first; one that fails keeps no other from saving; the achievements are saved in any case) and of a ticket whose player changes worlds between the two halves, as far as `WorldDirectoryFaultTests`, `SaveAtomicityTests` and the vault, mail and auction tests do not hold them yet.
5. D6, D7, D8 and D9, feature after feature.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No wire change, no change of a stored form, a setting or a config document.
- The order in which the worlds are built, loaded, ticked and saved stays, and so do the locks: `WorldSessions.Gate` before the lock of a world.
- The world lock is taken before the database is touched and freed after its last write; a schema or terrain that does not fit changes nothing in the database.
- The values that reach a world stay what they are: the seed of the launch outside the town and the war field, tile size and frequency of the template (what `Program` sets for them today is overwritten in the directory, so it goes).
- `tools/load-bots` still wraps the loop the runner drives. Native AOT: no reflection.
- No allocation on the tick in steady state.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `Program.cs` has at most 120 lines, no type touched under `Carbon.Host/Composition` or `Lifecycle` more than 250, and no constructor or method there more than seven parameters (`WorldTickRunner`, with eight, keeps its own).
- [ ] A number that ends the process stands in one file of `server/`; the test against the document is green.
- [ ] The recorded start of task 1 did not change but for the lines and codes D4 and D5 name; the pull request shows them before and after.
- [ ] Each of the four faults has a test that was red on the old code.
- [ ] `WorldDirectory` is one file of at most 300 lines; `git grep -n "object? Origin" server` finds nothing.
- [ ] The interfaces counted on `AuthoritativeWorld` are at most 4 (11 today), and every one left is named in the pull request with who takes the world as it.
- [ ] No member of `AuthoritativeWorld` or `WorldDirectory` only passes its arguments on to one part for auction, mail, vault, chat, seasons or admin.
- [ ] The pull request shows types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.LoadBots.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run --project server/Carbon.Host -c Release -- --verify-boot
tools/ci/verify.sh --merge-master
```

## Out of scope

- `WorldTickRunner` beyond its reason, the times of the stop, `WorldFeatures` and `Hosting/Composition` beyond callers, `WorldTransfers` beyond callers, `WorldSessions` beyond callers and the question of D6, `SocialParts` inside, new settings, what the client says about an exit code. Faults you find: list them in the pull request, do not repair them.
