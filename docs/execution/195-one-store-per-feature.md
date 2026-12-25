# 195 — One store class per feature for both databases

> **Type:** refactor
> **Scope:** server
> **Depends on:** Pull requests 1 and 2: none, they can start now. Pull requests 3 and 4: 129, 137, 140, 173 and 190.
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `server/Carbon.Infrastructure/Persistence/**`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tests/shared/Persistence/**`
> - `tests/Directory.Build.props`
> - `docs/adr/**`

## Context

The server keeps its data in SQLite or PostgreSQL. Every feature has one store class per database: 21 pairs, 42 classes, in `Persistence/Sqlite` and `Persistence/Postgres` of `server/Carbon.Infrastructure`. Without the provider names the two classes of a pair differ in 13 to 69 lines: how a connection opens, how an id, a time or a flag is written, `MAX` or `GREATEST`, and one command per row or one `NpgsqlBatch`. Seven features (mail, auction, guild vault, farm plots, social, guild war, achievements) already have an abstract `Sql...Store`; their subclasses only fill in `OpenAsync`, `IdValue`, `OperationLockSql`, a time value and `WriteCharacterAsync`. The other fourteen write every query and every reader twice, so a change must be made twice and can be forgotten once. The 42 columns of a character are named in seven places. `PersistenceStoreFactory` lists all stores two times, and the constructor of `PersistenceStores` has 25 parameters. `CachedMailStore`, `CachedAuctionStore`, `CachedGuildVaultStore` and `CachedFarmPlotStore` only pass calls on; just their `CommitAsync` does something. Eleven in-memory stores stand in the product, and only tests use them. `CharacterStoreSql` still puts a default in place of a null that the schema forbids (`WorldId`, `ReturnWorldId`, `StatusEffects`, `ProgressionBlob`, the role).

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Delivery.** Every pull request named below is the work of one session on one branch. The first message of your session names your part; the other parts are out of scope for you, and so are their paths. The coordinator starts the next part when the one before is merged. Without a named part do the first one that is not on master yet.
- `SqlDatabase` (abstract, `Persistence/Sql/SqlDatabase.cs`) is the only class that knows which database runs. It opens a connection, writes an id, a time and a flag, gives the text of the operation lock (`SELECT pg_advisory_xact_lock(@lockClass, @lockKey);` or none), names the larger of two values, and runs many rows (one command per row or one `NpgsqlBatch`). `SqliteDatabase` and `PostgresDatabase` are its two sealed subclasses. It knows no table.
- Every feature gets one sealed class `Sql<Feature>Store` in `Persistence/Sql`. It takes a `SqlDatabase` in its constructor and holds its own SQL text. The two provider classes go in the commit that replaces them. A store never asks which database it has: where two texts differ, the difference gets a name on `SqlDatabase`.
- Four pull requests in a row. (1) `SqlDatabase` and the seven features that have a base class. (2) Chunk deltas, trader stock, build permissions, gameplay secret, world settings, chat moderation, bounties, codex, tower, treasure hunts, rift. (3) Accounts, remember tokens, characters. (4) The factory, the caches and the in-memory stores.
- Pull requests 1 and 2 do not edit `PersistenceStoreSql.cs`, `CharacterStoreSql.cs`, the schemas, or the stores of accounts, tokens and characters, because prompts 129, 137 and 190 edit them. Until pull request 3 a new store may still read its text from `PersistenceStoreSql`. In pull request 3 the texts move into the stores, and `PersistenceStoreSql` and `CharacterStoreSql` go.
- `SqlCommitStore` stays as the base of the stores that commit under an operation id. It keeps the lock, the question whether an operation is already committed, and the scalar read. Its abstract members go to `SqlDatabase`. `SqlStatements` stays.
- What stays the same: tables, schema version, SQL text, the explicit parameter types of PostgreSQL, the order of statements and the borders of transactions. `SqliteSchema`, `PostgresSchema`, `SqliteBackup`, `SqliteConnectionFactory` and `PostgresDataSourceFactory` stay as they are.
- One list `CharacterColumns` names the columns of a character once. Insert, update, select and the reader use it. One list `StoredItemColumns` does the same for the item columns of auction and guild vault. Do not call it `ItemColumns`: prompt 171 uses that name in the host. The defaults in `CharacterStoreSql` for columns that are NOT NULL go.
- `CharacterRowCommit` writes the row of a character inside a commit. It puts the character into the cache when the commit succeeded and drops the cached entry when it did not. It replaces `CachedCharacterStore.CommitThroughAsync` and the four caches for mail, auction, guild vault and farm plots. A missing character row fails the commit for mail, auction and vault, and does not for farm plots, as today.
- The gameplay secret is inserted and read back in one transaction on both databases.
- `PersistenceStores` gets required properties in place of its 25 constructor parameters. `PersistenceStoreFactory` chooses the database once and then builds one list of stores.
- The eleven in-memory stores move to `tests/shared/Persistence` in the last commit of pull request 4. `tests/Directory.Build.props` links `tests/shared` into every test project, so give this folder a condition: only the Host and Desktop test projects compile it.
- No ORM, no reflection, no new package, no new setting. The cached account and the ban are repaired by prompt 190: keep its tests green and do not repair them again.

## Tasks

1. Run all store tests on SQLite and on PostgreSQL (`CARBON_TEST_POSTGRES`, `tools/ci/postgres_tests.py`) with the old code and write the result into the pull request. Add the missing round trips, so that each of the 21 features is written and read on both databases with every column filled.
2. Pull request 1: `SqlDatabase`, its two subclasses, and the seven features that have a base class, one commit per feature.
3. Pull request 2: the six world stores, then the five progress stores, one commit per feature.
4. Pull request 3: accounts, remember tokens and characters, with `CharacterColumns` and `CharacterRowCommit`. `PersistenceStoreSql` and `CharacterStoreSql` go.
5. Pull request 4: `PersistenceStores`, the factory, the four caches that only pass calls on, and last the move of the in-memory stores to the tests.
6. Correct the ADRs that name a class that is gone (ADR-015, 074, 077, 079, 110) with a dated line. Put a table of the classes before and after into each pull request.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. On both databases today: `StoreRoundTripTests`, `SocialStoreTests`, `TowerStoreTests`, `RiftStoreTests`, `WorldSettingsTests`, `PetStoreTests`, `GuildVaultTests`, `AuctionTests`, `MailTests`, `SystemMailTests`, `GuildWarWorldTests`, `AchievementLedgerTests`, `GameplayEntropyTests`, `RememberTokenTests`, `PasswordChangeTests`, `PasswordHashStorageTests`, `CodexAndWardrobeServerTests`, `FarmingWorldTests`, `SchemaTests`. Also `PersistenceStoreFactoryTests`, `PersistenceCacheTests`, `SaveAtomicityTests`, `OperatorBackupTests`, `ChatModerationStoreTests`. `CommitOperationLockTests` makes subclasses of today's stores and reads `OperationLockSql`, and `TestDatabase` builds stores: both change with the classes, but what they assert does not. Write first: the missing round trips; a character whose every column differs from its default; a commit of mail, auction, vault and farm plots that fails half way and leaves no changed character in the cache.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: `server/Carbon.Host/Program.cs`, the store interfaces in `server/Carbon.Abstractions`, the schema texts, `server/Carbon.Application/Identity/**`.
- Beside this prompt may run: Every prompt of this list and 164 to 181. Pull requests 3 and 4 never beside 190.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
