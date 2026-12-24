# Persistence

A server keeps its data in SQLite or PostgreSQL, chosen by `CARBON_DB_PROVIDER` (`sqlite` or `postgres`) and `CARBON_DB_CONNECTION` ([ADR-003](adr/ADR-003-native-aot-backend-and-desktop-architecture.md)).

## Schema

Each engine has one statement that builds the whole schema, and one version number: `SqliteSchema` and `PostgresSchema` in `server/Carbon.Infrastructure/Persistence` ([ADR-119](adr/ADR-119-no-readers-for-old-data.md)).

- A database with nothing of Carbon's in it gets the schema and the version when the server starts. On PostgreSQL an advisory lock makes servers that start at once build it one after the other.
- A database with another version, or with tables and no version (an older build's, or another program's), stops the server with exit code 4 and a message that says so. The server changes and deletes nothing in it. To start anew, name a new SQLite file, or an empty PostgreSQL database.
- A change to the schema is a change to both statements, both version numbers and the recorded schemas in `tests/server/Carbon.Host.Tests/Schema`.

A chunk delta also carries the generator version of its world. When that number rises, the server skips the stored chunks of the earlier generator and logs one warning, and those chunks grow from the seed again. What players built or stored in them, buildings and chests included, does not come back (ADR-119).

## Backup

A backup holds everything the server keeps, the gameplay secret included ([ADR-026](adr/ADR-026-gameplay-entropy-and-server-only-data.md)): treat it like the database itself. It does not hold the world seed. Restore it on a server with the same `CARBON_WORLD_SEED` (a local world keeps its seed in `world.ini` beside the database), or the stored chunks and buildings land on other terrain.

### SQLite

`/backup` (the owner and the console) saves the world, then copies the database into `carbon-backup-<UTC time>.db` with `VACUUM INTO`, while the server runs. One backup is written at a time, under a temporary name until it is whole. A local world is backed up the same way: the host saves what it holds in memory into its one database file before the copy.

| Variable | Default | Meaning |
| :--- | :--- | :--- |
| `CARBON_BACKUP_DIR` | `backups` beside the database | Where the backups go. |
| `CARBON_BACKUP_INTERVAL_MINUTES` | `0` (off) | Writes one by itself this often. |
| `CARBON_BACKUP_KEEP` | `14` | How many are kept. Only files with the name pattern above are ever deleted. |

To restore: stop the server, move the database file and its `-wal` and `-shm` files aside, copy the backup to the database's name, and check it with the same environment before you open the server again:

```bash
cp backups/carbon-backup-<UTC time>.db carbon_world.db
./Carbon.Host --verify-boot
```

### PostgreSQL

The server does not back up PostgreSQL; `/backup` says so. Schedule `pg_dump`. With the compose file, the `backup` profile writes one dump a day into a `backups` folder beside the compose file, the first once the server is healthy. A failed dump is tried again after 10 minutes. Remove old ones yourself:

```bash
docker compose --profile backup up -d
```

Without compose, a cron line does the same (the password comes from `~/.pgpass`):

```cron
15 3 * * * pg_dump -Fc -h 127.0.0.1 -U carbon -f /var/backups/carbon-$(date -u +\%Y\%m\%d).dump carbon
```

To restore, stop the server, load the dump into a new, empty database and check it before you open the server again. Keep the old database until the check passes:

```bash
docker compose stop carbon-host
docker compose exec postgres psql -U carbon -d postgres -c 'ALTER DATABASE carbon RENAME TO carbon_before_restore'
docker compose exec postgres createdb -U carbon carbon
docker compose exec -T postgres pg_restore -U carbon -d carbon < backups/carbon-<UTC time>.dump
docker compose run --rm carbon-host --verify-boot
docker compose start carbon-host
```

## Running the tests on PostgreSQL

Without `CARBON_TEST_POSTGRES` the store tests run on SQLite only. With it they run on both providers. CI runs them on PostgreSQL in the job "Test PostgreSQL stores" when server paths change.

1. Start a PostgreSQL server. On Debian or Ubuntu the `postgresql` package is enough.
2. Create a login that may create databases: `createuser --createdb --pwprompt carbon_test`.
3. Put its connection string in the variable and run the suite:

```bash
export CARBON_TEST_POSTGRES='Host=127.0.0.1;Port=5432;Username=carbon_test;Password=<password>;Database=postgres'
dotnet test tests/Carbon.Host.Tests.slnx -c Release
```

Each test creates a database named `carbon_test_<id>` and drops it when it ends. A run that is killed can leave some behind. Do not commit the connection string.

## Writing a store test

`TestDatabase` in `tests/server/Carbon.Host.Tests` owns the choice of provider. Mark a test with `[Theory]` and `[OnEachProvider]`, take a `DatabaseProvider` as its first parameter, and get the database from `TestDatabase.Create(provider)`. Values that would have been `[InlineData]` go into the attribute: `[OnEachProvider(value)]`.

PostgreSQL enforces what SQLite does not, such as the length of a `VARCHAR` column, so seed data has to fit the schema.
