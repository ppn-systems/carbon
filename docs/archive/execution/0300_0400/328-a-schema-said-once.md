# 328 — A schema said once

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 206 (both pull requests) for parts 1 and 2: it changes the bounty board and `SqlBountyStore`; 323 (both parts) for part 3: it changes `MailTicket`, the ports of the worlds and who builds the mail
> **ADR:** ADR-167 "One schema text for both databases" (written here, Accepted by delegation of the owner); it amends ADR-119 D1 and D3, and ADR-077 (how a board is stored)
> **Declared paths:**
> - Part 1: `server/Carbon.Infrastructure/Persistence/**`, `server/Carbon.Abstractions/Persistence/{IDatabaseSchema,CharacterCodexRecord,ChunkDeltaRecord}.cs`
> - Part 1: `server/Carbon.Abstractions/Social/ISocialStore.cs` and new files beside it, `server/Carbon.Application/Social/{SocialSaveQueue,SocialState,SocialParts,SocialFlushing,GuildRegistry}.cs`, `server/Carbon.Application/Social/Friends/FriendshipLedger.cs`
> - Part 1, caller edits only: other files of `server/Carbon.Application/Social/**`, `server/Carbon.Application/World/Codex/**`, `server/Carbon.Application/World/Persistence/WorldPersistenceFlusher.cs`, `server/Carbon.Host/**` (the names of stores), `tests/desktop/Carbon.Desktop.Tests/**` (they build the schema by its class)
> - Part 2: `engine/Carbon.Economy/Bounties/**`, `server/Carbon.Application/World/Bounties/**`, `server/Carbon.Abstractions/Persistence/{IBountyStore,BountyProgressRecord}.cs`, `server/Carbon.Infrastructure/Persistence/**` (the table and its store)
> - Part 3: `server/Carbon.Application/Mail/**`, `server/Carbon.Application/Persistence/LostAnswerCommit.cs`, `server/Carbon.Abstractions/Mail/**`, `server/Carbon.Infrastructure/Persistence/Sql/SqlMailStore.cs` and new files beside it, `engine/Carbon.Economy/Mail/**`
> - Part 3, caller edits only: `server/Carbon.Application/Auction/AuctionService.cs`, `server/Carbon.Application/Social/Vault/VaultRecords.cs`, `server/Carbon.Application/World/Mail/**`, `server/Carbon.Host/Composition/**`, `tests/desktop/Carbon.Desktop.Tests/Live/LiveServer.cs`
> - All: `tests/server/Carbon.Host.Tests/**`, `tests/engine/Carbon.Economy.Tests/**`, `tests/shared/**`, `tests/architecture/Carbon.Architecture.Tests/WorldCompositionTests.cs`, `docs/persistence.md`, `docs/adr/{ADR-167,ADR-077,ADR-119}*.md`, `ARCHITECTURE.md`, `.claude/skills/carbon-repo-navigation/SKILL.md` (the lines that name the schema classes)

## Context

Prompt 195 gave every feature one store class for both databases. **The schema stayed double.** `SqliteSchema` (470 lines) and `PostgresSchema` (468) each hold a statement of 30 tables and 17 named indexes. Without comments and blank lines both have 312 lines in the same order, and 122 of them differ, nearly all only in the word for a type:

- Needed: an id is `TEXT` or `UUID`, a large number `INTEGER` or `BIGINT`, bytes `BLOB` or `BYTEA`, a yes or no `INTEGER` or `BOOLEAN`.
- Grown: a player's name is `VARCHAR(32)` in three tables and `TEXT` in the others; the flags of a letter are `BIGINT` on PostgreSQL, where every other flag is `BOOLEAN`; six small numbers are `SMALLINT`, so the stores cast to `short` and `CharacterColumns.SmallNumber` exists; two numbers of the terrain are `DOUBLE PRECISION`, though the server holds floats; `_utc` in a column's name means `TIMESTAMPTZ` in eleven columns and milliseconds in the others.

The check of the version, the creation and the mark stand twice too. The two differ in what must differ: SQLite looks through a read-only connection first, so that a refused file is not switched to WAL, and PostgreSQL takes an advisory lock and leaves out the tables of an extension.

**What the schema holds and nobody needs:**

- Times that are written and that no code uses: `trader_stock`, `gameplay_secret`, `world_settings`, `build_permissions`, `chat_moderation`, `character_bounties`, `friends`, `character_codex` and `world_chunk_deltas`. The last two are even read into a record, carried around and never asked. `mail_boxes.received` is a counter nobody reads; its row is there to be locked.
- 46 defaults. The stores' inserts name every column, except three of `guilds` (`vault_level`, `donated_gold`, `renown`). The defaults of a character repeat rules of the game (80 mana, `skyhaven`).
- `UNIQUE` on `characters.name` beside the unique index on its lower case, and `ix_character_bounties_char_day`, which is the start of the primary key.
- `mail_send_days` gains a row per sender and day and loses none; only today's is asked.

**The stores beside it:**

- `SqlSocialStore` (291 lines) keeps friends, guilds and applications, and deletes the vault of a guild with the vault's table names in its own SQL.
- One statement per row in a loop: `SaveGuildAsync` (all members, up to 50, at every change of a guild), the slots of a vault commit, and the removed plots, plots and chunks of a farm commit. `SqlDatabase.ExecuteRowsAsync` exists for this; only chunks, trader stock and characters use it. The parameters of a chunk are written out twice.
- The nine columns of a stored item stand in the auction and in the vault, each with its own reader and its own parameters.
- "Open, command, reader, loop" stands 27 times in 20 files. A number is read in four ways, parameters are added in two, `ExecuteAsync` exists three times. `SqlFarmPlotStore` inherits from `SqlCommitStore` only for its helpers; it has no operation id.

**The bounty board is stored as rows that are not contracts.** `character_bounties` has a row per hero, day and slot, and the slots 252 to 255 are the held target, its count, the stamp and the turns used (`BountyBoardRows`). So a board is up to eight rows written one at a time, each over its own connection. `BountyDay` orders them so that a stop between two does little harm, guesses the turns when their row is missing, and `BountyProgressBook` keeps single rows of left days. Which day a hero's board stands on is told in SQL, in the test double and in `BountyDay`. Yet a hero has one board and holds at most one contract.

**`MailService`** (376 lines and a partial file, 9 constructor parameters) checks requests, finds out who may be written to, runs the step between world and store, tells players and delivers the letters of the game. "Identify, refuse, sweep, act, answer a failure" stands three times in it, "now plus `KeepDays`" three times. "Commit, and when the answer is lost ask until it is known" stands in the mail, in `AuctionService` and in `VaultRecords`; only the asking is shared. `MailCommit` is one record for two things: a claim carries limits it does not use, and the store refuses four kinds nobody sends.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Three pull requests in a row: part 1 is D1 to D5, part 2 is D6, part 3 is D7 and D8.

- **D1, one text.** The schema is one statement with a word for each kind of column. A dialect per database gives the words, and only id, large number, bytes and yes-or-no differ. All other differences between the two go: names are text, small numbers are plain numbers, the terrain is `REAL`, a flag is a flag everywhere, and a time is Unix milliseconds in a column that ends in `_ms`. `SqlDatabase.TimeValue` and `ReadTime`, the casts to `short` and `SmallNumber` go with them. There is one version number.
- **D2, one way to start.** One class looks, creates, marks and refuses. The dialect says how to look, what to do first (the read-only look, the lock), what the database is called and what the operator can do. `SqliteSchema`, `PostgresSchema` and `IDatabaseSchema` go. The refusal keeps its words, and a refused file stays byte for byte what it was.
- **D3, a column has a reader.** What the context lists as unused goes from the schema, the stores and the records; the defaults go except the three of `guilds`. `accounts.created_at_utc` stays, as `created_at_ms`, because an operator asks for it. `mail_send_days` keeps one row per sender with the day it counts, still raised by one statement. `mail_boxes` keeps its row to lock. The version rises by one; nothing reads the old form (ADR-119).
- **D4, a store keeps one thing.** Friends, guilds with their members, and applications each get a store and an interface; the save queue takes a save that knows its store, and its order and what holds back what stay. A store owns the SQL of its tables: the end of a guild runs the statements of the vault and application stores in its own transaction, as a password change does with the tokens.
- **D5, one way to ask.** Reading rows, one value, and running a statement stand once, with one reader for numbers and one list of item columns with its reader and parameters for auction and vault. `SqlCommitStore` keeps only the lock and the look-up of an operation, for the three stores that have one. Every loop named in the context hands its rows over at once. Transactions, their isolation and the order of what they write stay.
- **D6, a board is one row.** Table `bounty_boards`, key the hero: day, stamp, turns used, and the held contract's slot, target, count and progress, empty without one. Finished is progress that reached the count; it is not stored a second time. `BountyDay` gives this state and takes it back, and it alone says whether a stored board still stands on today. The store loads one row, saves many boards at once, and at the start forgets the boards that hold no contract. `BountyBoardRows`, `BountyRow`, the guess of turns, the order of rows and the staged rows of left days go: a board that could not be written is still changed. A newer state is never covered by an older one, also not when a write fails. The version rises by one.
- **D7, the mail in parts**: the requests (their form, who asks, the sweep and the answer to a failure, each once); who may be written to (block, mute, own name); the step (prepare in the world, wait for prior writes, commit, complete in every case); what players are told (notice, unread count, arrival); the letters of the game, a class of its own for `ISystemMail`. At most seven parameters each. When a letter runs out is a rule of `MailRules`.
- **D8, a commit whose answer is lost** is one class for mail, auction and vault: it commits, reports the failure and asks until it is known. The mail store has a send and a claim, each with its own record that holds only what it needs; the switch over kinds and its impossible answers go. A block still answers byte for byte as a full mailbox does.

## Tasks

1. Part 1, first on the old code: `SchemaTests` already records both schemas from a real database (`Schema/sqlite.txt`, `Schema/postgres.txt`). Add to it a test that reads both files and lists each column whose kind, null rule or default differs beyond the four words of D1. The same default in another spelling (`0` and `false`, `X''` and `'\x'::bytea`, a cast) is no difference, nor is the null rule of a key, which SQLite does not record. Its list today is the list of grown differences; put it into the pull request. After D1 the list is empty and the test asserts that.
2. Beside it, for each loop of the context, a commit that fails at its last row and leaves nothing behind, and a guild of 50 members saved and read, on both databases, as far as `FeatureStoreRoundTripTests`, `SocialStoreTests`, `GuildVaultTests` and `SaveAtomicityTests` do not hold them yet.
3. D2 with the recorded files unchanged, then D1, then D3, each a commit whose change of the two files is exactly what it names; then D4 and D5 store by store. Write ADR-167 with the first of them.
4. Part 2, first on the old code: a recorded run over the board's answers to a player: accept, kills, give up, claim, a new day with and without a contract, a restart with and without one, a day number that comes round again, a changed pool under a held contract, a failed write during a claim, a journey between worlds. The answers stay; the rows do not.
5. D6 with table tests of `BountyDay` in the engine, and a round trip on both databases.
6. Part 3, first on the old code: a recorded run of every request of the mail with each of its answers, and the letters, wallets and bags after it, as far as `MailTests` and the market scene of the scripted run do not hold it. Then D8, then D7 part by part, each a commit that deletes what it replaces.
7. Take `MailService` out of the list of split types in `WorldCompositionTests`; bring `docs/persistence.md` (its sentence on `VARCHAR` too), the skill and `ARCHITECTURE.md` in line; put dated lines into ADR-077 and ADR-119.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No reader for an old database, no migration, no change on the wire, no ORM and no query builder. The schema stays a text one can read from top to bottom.
- A store never asks which database it has: a difference has a name on `SqlDatabase` or on the dialect of the schema.
- The PostgreSQL cases run where `CARBON_TEST_POSTGRES` is set, else only in CI. Without it, write the expected `postgres.txt` by hand and take CI's word before the pull request is ready. Npgsql is strict: a column whose type changed needs its reader and its literals looked at (`is_read = 0` is no question to a `BOOLEAN`).
- What a player sees or holds does not change. No allocation on the tick in steady state; a kill that counts allocates nothing.
- Native AOT: no reflection. Zero warnings, no suppression beyond the one that marks constant SQL, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `git grep -c "CREATE TABLE guilds" server` finds one file with one match; `git grep -n "IDatabaseSchema\|SqliteSchema\|PostgresSchema" -- server tests ARCHITECTURE.md .claude` finds nothing.
- [ ] The test of task 1 is green with an empty list, and the pull request shows the change of both recorded files, each line under the decision that names it.
- [ ] `git grep -n "TimeValue\|ReadTime\|SMALLINT\|TIMESTAMPTZ\|VARCHAR" server` finds nothing.
- [ ] No store runs a statement per row in a loop of its own; `git grep -c ExecuteReaderAsync server/Carbon.Infrastructure` finds one file.
- [ ] No type touched under `Persistence/Sql`, `Mail` or `World/Bounties` has more than 300 lines, and no constructor of a class there more than seven parameters (a record that only carries data does not count).
- [ ] `git grep -n "BountyBoardRows\|character_bounties" server engine tests` finds nothing, and one board is one row in a test on both databases.
- [ ] The recorded runs of tasks 4 and 6 did not change.
- [ ] CI's job for the PostgreSQL stores is green on the last commit of each pull request.
- [ ] No existing assertion got weaker, except that `Stores_StampTheTimeOfTheWrite` and the times of the codex and of a chunk go with their columns and the tests of bounty rows become tests of the board.
- [ ] Each pull request shows types and lines before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/stale_doc_refs.py --instructions
tools/ci/verify.sh --merge-master
```

## Out of scope

- The caches of `Persistence/Caching` beyond callers, `SqliteBackup`, how long the auction keeps closed listings, `AuctionService` and the vault beyond D8, `MailWorldService`, the odds, targets and pay of bounties, new indexes, new limits of the mail. Faults you find: list them in the pull request, do not repair them.
