# 336 — What an operator relies on

> **Type:** fix
> **Scope:** server, engine, resources, deploy
> **Depends on:** 323 (both parts: the steps of the start and `WorldDirectory`) and 328 (all three parts: the schema, the stores, the board as one row, the mail in parts)
> **ADR:** ADR-175 "What a server keeps, and how it ends" (written here, Accepted by delegation of the owner); it amends ADR-128 D1 and D2, ADR-086, ADR-110 D8, ADR-077 and ADR-103 D9
> **Declared paths:**
> - Part 1: `server/Carbon.Infrastructure/Configuration/**`, `server/Carbon.Host/{Lifecycle,Composition,Configuration}/**`, `server/Carbon.Abstractions/Persistence/{IWorldSettingsStore,WorldSettingsRecord,WorldSettingsMismatchException}.cs`
> - Part 1: `engine/Carbon.Maps/Worlds/WorldTemplate*.cs`, `resources/config/worlds.json`, `deploy/**`, `server/Carbon.Application/Social/SocialFlushing.cs`, `server/Carbon.Application/World/{WorldDirectory,AuthoritativeWorld}.cs` (the count of what is unsaved)
> - Part 1: `server/Carbon.Application/World/Commerce/EconomyService.cs`, `server/Carbon.Application/Commands/**`
> - Part 2: `server/Carbon.Host/{Lifecycle,Composition}/**` (the sweep of D6), `server/Carbon.Application/World/AuthoritativeWorld.cs` (`FlushTransferredPlayerAsync`), `server/Carbon.Application/World/{Bounties,Persistence}/**`, `server/Carbon.Abstractions/{Auction,Mail,Persistence}/**`, `server/Carbon.Application/Mail/**`
> - Part 1: `desktop/Carbon.Desktop.Networking/Singleplayer/{LocalWorld,LocalHostShutdown}.cs` and their tests
> - Both: `server/Carbon.Infrastructure/Persistence/**`, `tests/server/Carbon.Host.Tests/**`, `tests/engine/{Carbon.Maps.Tests,Carbon.Economy.Tests}/**`, `tests/shared/**`, `tests/architecture/Carbon.Architecture.Tests/**`
> - Both: `docs/technical/persistence.md`, `docs/technical/server-settings.md`, `docs/technical/server-operations.md`, `docs/social/auction-house.md`, `docs/social/mail.md`, `docs/adr/ADR-175-*.md`, `docs/adr/{ADR-077,ADR-086,ADR-103,ADR-110,ADR-128}*.md` (one dated line each)
> - Caller edits only: `server/Carbon.Application/World/Inventory/InventoryService.cs`, `server/Carbon.Application/World/Hosting/Composition/**`, `server/Carbon.Application/World/Hosting/AuthoritativeWorldDependencies.cs`, `server/Carbon.Application/World/Farming/PlotImport.cs`, `server/Carbon.Application/Auction/AuctionService.cs`, `tests/desktop/Carbon.Desktop.Tests/**`, `tools/load-bots/**`

## Context

What the person who runs a server is told, or takes for granted, and what the code does (read before 323 and 328 landed):

- **The terrain is checked against numbers no world uses.** `[HostRuntime] TileSize` and `Frequency` in `server.ini` are written to `world_settings` and compared at every start (ADR-128). The worlds are built with `tileSize` and `frequency` of `worlds.json`: the constructor of `WorldDirectory` puts the template's over the launch's. So a changed frequency of the overworld in `worlds.json`, by hand or by a mod, starts without a word and lays every stored building and chest on other ground, while a changed line in `server.ini`, which moves nothing, is refused with code 5. The seed of Skyhaven comes from `worlds.json` too and is not kept (ADR-128 says so itself).
- **`worlds.json` holds numbers nobody reads**: `spawnX` and `spawnY` of all six worlds, and `worldSeed` of the overworld, the caverns, the tower and the rift, which take the server's seed. Whoever edits the 1337 of the overworld changes nothing.
- **A stop may take longer than the container has.** The last save has 15 s, the friends and guilds after it 10 s, the background builds 5 s: 30 s in all, and 35 with the 5 s of notice the compose file sets. `stop_grace_period` is 30 s, the notice may be set to 15, and the comment in the compose file, `docs/technical/server-operations.md` and `docs/technical/persistence.md` count without the friends and guilds.
- **A backup at a stop** is either waited for without a limit (the scheduled one, `OperationsLoop`) or not at all: `/backup` runs under the token of the stop, so the save in it is cancelled, or the copy still runs while the stores close and the process ends. The operator gets no answer and no line in the log. A half copy never gets a backup's name; that part holds.
- **`/stop` in the compose file is a restart.** `restart: unless-stopped` starts a container again after exit code 0 too. And Docker restarts nothing because a health check fails: a stuck world is shown as unhealthy and stays stuck. The documents say neither.
- **`pending_saves` of `/status`** counts characters whose record is queued or being written, and friend and guild saves. A chunk that could not be saved does not count, while the last line of a failed stop counts characters and chunks (`CountUnsaved`). Two counts of one thing.
- **Tables that only grow.** Nothing deletes a sold, cancelled or expired row of `auction_listings`, or a collected row of `auction_claims`. `mail_operations` gains a row with every letter sent or claimed and is swept only by a request that finds an expired letter (`SqlMailStore.ExpireAsync`). After a deal is closed, only one question is ever asked of these rows: whether an operation whose answer was lost was committed, by the request that made it.
- **A claimed bounty can lose its pay, or pay twice.** The pay goes into the wallet and the bag; the board is written at once, by a commit of its own, and the hero's row with the next save, up to ten seconds later. A crash between the two leaves a claimed contract and no reward. When the write of the board fails and the hero's succeeds, the contract is paid again after a restart. A deal at the auction house, a letter or a move to another world writes the hero's row in between as well. The farm solved the same: `MarkExchanged`, `OwedCharacters` and one transaction for plots, chunks and characters (ADR-103 D9).
- **A tick rate of 0 is read as 30** in `EconomyService`, `InventoryService`, `GeneralCommands`, `ModScriptCommandExecutor` and `StationParts`, and as 1 in `WorldTickRunner` and `TickStatistics`. `FixedTickClock` refuses 0, and the rate is no setting any more: no server gets there.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Two pull requests: part 1 is D1 to D5, part 2 is D6 and D7.

- **D1, `worlds.json` says what a world grows from, and the database keeps that.** `TileSize` and `Frequency` leave `HostRuntimeOptions` and the launch; what is left of the terrain there is the seed. `world_settings` has a row for each world whose changes are stored: world id, seed, frequency, tile size and generator, taken from what the world is really built with. The check runs as soon as the templates of the worlds are read, before any world is read or written and before the start writes anything else (the gameplay secret, which `GameplayEntropy.LoadAsync` makes today before the content is read). A world the database does not know yet gets its row; one that differs ends the start with code 5 and one line that names the world, both values and where to set them (`CARBON_WORLD_SEED` or `worlds.json`), and then nothing at all has been written: all worlds are compared before the first new row. A world without stored chunks (the arenas, the war field, as far as the code agrees) has no row and is not compared.
- **D2, no number without a reader.** `spawnX` and `spawnY` go from the document and from `WorldTemplate`. `worldSeed` stands only where a world has a seed of its own (Skyhaven and the war field, the two town hubs); without it the world takes the server's. That rule stands in the engine beside the template and replaces the question for `WorldKind.TownHub` in the composition. A `worldSeed` that is written counts. `Frequency` asks the same question there today; from now on it comes from the template for every world.
- **D3, the time of a stop is one sum.** One class in `Carbon.Host/Lifecycle` names the shares of a stop: the last save, friends and guilds, builds, and 10 s for a backup that still runs. The parts are given their share from there. The shares that exist, their order and the limit of the notice stay. The compose file gives 60 s, more than the sum with the longest notice (55 s), and a test reads the file and holds the two against each other. The documents name the sum and what stands in it. The client waits for a local world at least that sum without the notice (`LocalWorld.StopTimeout`, 20 s today, less than the shares together): a world is not killed while it saves. The window says that the world is being saved, and closes as soon as the host has ended. A test that sees both projects holds the two numbers together.
- **D4, a backup that has begun is waited for**, scheduled or asked for, through one task and for its share. The stop does not cancel it, and none begins once the stop has. If its share is not enough, one warning says that the backup was not finished; the stop goes on.
- **D5, said as it is.** `/status` and the line of every minute show what a crash now would lose, by the same count as the last line of a failed stop: `unsaved_characters`, `unsaved_chunks`, `unsaved_social`, in place of `pending_saves`; `PendingSaveCount` goes. The documents say that `/stop` under the compose file starts the server anew and that `docker compose stop carbon-host` keeps it down, and that a failed health check restarts nothing by itself. The restart policy stays: a server that does not come back after the machine restarted is worse. The guards and default arguments for a tick rate of 0 go in `server/`: whoever needs the rate is given it. The warning about `CARBON_BACKUP_INTERVAL_MINUTES` in `MonitoringStep` names the document where it lies now, `docs/technical/persistence.md`.
- **D6, finished business is kept for 7 days, and the server sweeps it.** A closed listing goes 7 days after it would have run out, a collected claim 7 days after it was collected (which needs a column for that time: a claim may have waited for months), an operation of the mail 7 days after it was made. What is not collected is never deleted. One class beside the scheduled backup asks the two stores once after the start and then every 6 hours, off the tick, without holding up the countdown, and is done or given up before the stores close. A sweep that fails is one warning and is tried at the next turn. `ExpireAsync` of the mail no longer sweeps operations. The 7 days stand once and are no setting; the log line of each deal is the history an operator has.
- **D7, a reward and the board that paid it are one commit.** A claim marks its hero as one who exchanged something, as a harvest does. The world's save writes the boards of such heroes in the transaction of plots, chunks and characters, which is then no longer the farm's: it is named for what it is and has a store of its own. A paid board is never written without the record that holds the pay, nor that record without the board, on any way: the save of every ten seconds, a deal, a letter, a journey, a departure, the last save, a retry after a failure. The write of the board right after a claim goes, and a journey no longer writes a paid board after the hero's row; accept, give up and kills are written as today. A crash after a claim now takes back both, and the contract can be claimed again.

The version of the schema rises by one in each part; nothing reads the old form (ADR-119).

## Tasks

1. Part 1, first on the old code and red there: a server whose overworld has another `frequency` than its database starts; `/backup` that is held in its copy while the server stops ends without a line; the grace period of the compose file is shorter than the sum of the stop. Beside them, green today and after: the recorded start and the order of a stop that 323 left, and a seed that differs still ends with 5 and an untouched file.
2. D1 and D2 in one commit, with table tests of the template (seed written, seed left out) and tests of the check on both databases: a new world in an old database, one that is gone from `worlds.json`, each value that differs, one world that differs beside one that is new.
3. D3, D4, D5, each a commit.
4. Part 2, first on the old code: the rows of the auction and of the mail after a sale, a cancel, an expiry and a claim, counted a month later by the test clock. And a recorded run of a claim followed by each way the hero's row can be written (save, deal, letter, journey, departure), with a stop of the process before and after each commit and a store that fails once: after a restart the reward is there exactly when the contract is claimed. Those that lose or double it are red today; list them in the pull request.
5. D6 with tests of both edges: a row on its seventh day stays, a claim collected today after 60 days in the box can still be asked for by its operation.
6. D7.
7. ADR-175 with the first commit of part 1; the dated lines in the ADRs it amends.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, finished prompts lie in `docs/archive/execution/`, and `docs/screenshots/` holds only a small set of pictures the documents show. Older pictures named here are read with `git show 90913d12d:<path>`. The pictures of this work are for the review: commit them under `docs/screenshots/<this prompt>/`, link them in the pull request by commit, and delete them again in the last commit, so that none stays on `master`. A picture that a document shows is replaced under its own name.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it, at most seven constructor parameters for a class you add.
- No wire change. Nothing else of the schema, the settings and the config documents changes. An old `server.ini` with the two dead lines is read as before; the lines mean nothing, and `docs/technical/server-settings.md` says so in one sentence.
- A last save is not cancelled, and nothing new stands before it in a stop.
- The world's lock is taken before the lock of the bounty book, never the other way round. No store is called under either.
- No allocation on the tick in steady state; a kill that counts allocates nothing.
- Tests take the clock from outside and wait for no real seconds.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `git grep -nE "TileSize|Frequency" server/Carbon.Infrastructure/Configuration` and `git grep -nE "spawnX|spawnY" resources/config/worlds.json` find nothing.
- [ ] A server with another frequency, tile size, generator or seed for a world that keeps its chunks ends with code 5, names the world and leaves the SQLite file byte for byte as it was.
- [ ] The test that reads `deploy/docker-compose.yml` is green, and red when the grace period is set back to 30 s.
- [ ] A `/backup` that runs when the stop comes is whole afterwards, or the log says that it was not finished; both have a test.
- [ ] `git grep -nE "PendingSaveCount|pending_saves" -- server tests docs ':!docs/execution'` finds nothing.
- [ ] `git grep -nE "ickRate (==|>) 0 \?" server` and `git grep -nE "Math\.Max\(1, .*[tT]ickRate\)" server/Carbon.Host` find nothing.
- [ ] After a month of deals and letters the three tables hold only what is open, uncollected or younger than 7 days, on both databases.
- [ ] The run of task 4 shows, for every way and every stop, the reward and the claimed contract together or neither.
- [ ] CI's job for the PostgreSQL stores is green on the last commit of each pull request.
- [ ] No existing assertion got weaker, except those on `pending_saves`, on the two dead settings and on the write of a board right after a claim.
- [ ] Each pull request shows what an operator reads before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run --project server/Carbon.Host -c Release -- --verify-boot
tools/ci/verify.sh --merge-master
```

## Out of scope

- The guards for a tick rate of 0 in `engine/` (the client uses them too), the order of rift, tower, codex and achievement rows against the hero's, `guild_war_results`, new settings, new numbers in `/status`, the restart policy, `pg_dump` in the compose file. Faults you find: list them in the pull request, do not repair them.
