# Persistence

A server keeps its data in SQLite or PostgreSQL, chosen by `CARBON_DB_PROVIDER` (`sqlite` or `postgres`) and `CARBON_DB_CONNECTION` ([ADR-003](../adr/ADR-003-native-aot-backend-and-desktop-architecture.md)).

## Schema

One text builds the whole schema on both databases, with one version number: `SchemaText` and `DatabaseSchema` in `server/Carbon.Infrastructure/Persistence/Schema` ([ADR-119](../adr/ADR-119-no-readers-for-old-data.md), [ADR-167](../adr/ADR-167-one-schema-text-for-both-databases.md)). The two differ only in the word for an id, a large number, bytes and yes-or-no. A column whose name ends in `_ms` holds Unix milliseconds.

- A database with nothing of Carbon's in it gets the schema and the version when the server starts. On PostgreSQL an advisory lock makes servers that start at once build it one after the other.
- A database with another version, or with tables and no version (an older build's, or another program's), stops the server with exit code 4 and a message that says so. The server changes and deletes nothing in it. To start anew, name a new SQLite file, or an empty PostgreSQL database.
- A change to the schema is a change to that text, the version number and the recorded schemas in `tests/server/Carbon.Host.Tests/Schema`.
- A character's row holds, among the rest, the bed it calls home: world and tile ([ADR-139](../adr/ADR-139-home-is-where-you-slept.md)).

When a build raises the version of the world generator, a server refuses the database that another version wrote (exit code 5, see [The terrain of a world](#the-terrain-of-a-world)): a new world is needed (ADR-175 D1).

## What is written together

The world is saved every few seconds, at shutdown, and before a commit that depends on it. One transaction carries the rows that belong to each other: farm plots, the chunks holding chests and plots, the characters that exchanged something with them ([ADR-103](../adr/ADR-103-farming.md) D9), and the bounty board of a hero who claimed a reward ([ADR-175](../adr/ADR-175-what-a-server-keeps-and-how-it-ends.md) D7). A server that stops before it loses the claim and the reward together, and the contract can be claimed again.

Finished auctions are deleted 7 days after they ended ([auction house](../social/auction-house.md)), and mail operations 7 days after they were made ([mail](../social/mail.md)). A failed sweep is one warning and is tried again 6 hours later.

## The clock of a world

Each world of a server keeps its own hour and day, whether time is frozen and at which hour, what it remembers of blood moons with the one going on, and its weather with the time that had left ([ADR-200](../adr/ADR-200-the-world-keeps-its-hour.md)). They are written with every save and the last one, so a crash loses at most the time since the last save. A world with no row begins on day 1 at 10:00.

## The terrain of a world

The database keeps, for each world whose changes it stores (Skyhaven, the overworld and the caverns), the seed, frequency, tile size and generator the world was first built with ([ADR-175](../adr/ADR-175-what-a-server-keeps-and-how-it-ends.md)). The frequency and tile size come from `worlds.json`; the seed is the one `worlds.json` gives the world, or else the server's (`CARBON_WORLD_SEED`). A server that would build one of them from other values stops with exit code 5 and one line that names the world, both values and where to set them; nothing is changed. A world that has a row is compared even when `worlds.json` now builds it anew at every start. A world the database does not know yet is added to it. A cavern must have the `worldSeed` of the surface world, or neither has one: otherwise `worlds.json` is refused. A `CARBON_*` variable that is set and cannot be read stops the start too, instead of leaving the default in its place ([server settings](server-settings.md#what-stops-the-start)).

## The last save

At shutdown the server tries to save up to four times within 15 seconds. A periodic save still running is waited for at most 5 of them. If that fails, the log says how many characters and chunks were not saved and the exit code is 6. A stop takes more than the last save: keep the container's stop timeout above the sum in [server-operations.md](server-operations.md#stopping); `deploy/docker-compose.yml` gives 60 seconds.

## Exit codes

| Code | Meaning |
| :--- | :--- |
| 0 | Orderly stop, the world saved. A friend, guild, codex, achievement, tower or rift row that could not be written is only logged |
| 1 | A world tick failed, or anything else went wrong at the start or while listening |
| 2 | A setting, an argument or a config file the server does not accept; the message names it |
| 3 | The local world is open in another game |
| 4 | The database has another schema version |
| 5 | The database holds a world with another seed, frequency, tile size, generator or generator version |
| 6 | The final save failed |
| 7 | A TCP, UDP or WebSocket port is taken; the log names it and its setting |

Code 5 also answers a world that another version of the generator wrote.

## Docker

The server image is published at `ghcr.io/ppn-systems/carbon-host` (`linux/amd64` and `linux/arm64`). `deploy/docker-compose.yml` pulls it (pinned with `CARBON_IMAGE_TAG` when set, otherwise `latest`) and runs the server with PostgreSQL. The image works in `/data/`, a volume: `server.ini`, the server's handshake key and, without `CARBON_DB_PROVIDER`, the SQLite database are written there.

```bash
cp deploy/.env.example deploy/.env   # set POSTGRES_PASSWORD
docker compose -f deploy/docker-compose.yml up -d
```

To build the image from a local checkout instead of pulling it, use `deploy/Dockerfile.host` from the repository root (`docker build -f deploy/Dockerfile.host -t carbon-host:local .`).

## Backup

A backup holds everything the server keeps, the gameplay secret included ([ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)): treat it like the database itself. It also holds the terrain it was built on, so restore it on a server with the same seed and `worlds.json` values (a local world keeps its seed in `world.ini` beside the database): others are refused, see [The terrain of a world](#the-terrain-of-a-world).

### SQLite

`/backup` (the owner and the console) saves the world, then copies the database into `carbon-backup-<UTC time>.db` with `VACUUM INTO`, while the server runs. One backup is written at a time, under a temporary name until it is whole. A stop waits for one that has begun, scheduled or asked for, for 10 seconds, and begins none; one that needs longer is named in a warning ([ADR-175](../adr/ADR-175-what-a-server-keeps-and-how-it-ends.md) D4). A local world is backed up the same way: the host saves what it holds in memory into its one database file before the copy.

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

### Local worlds

`LocalWorldBackup` writes a zip archive into `world-backups/<world id>/` beside the `worlds` folder (so deleting a world keeps its backups). Each archive holds `<world id>/world.ini`, `<world id>/world.db` (when present), and `<world id>/world.db-wal` (when present); lock files, `-shm` files, and host logs are excluded. Archives are written under a temporary `.tmp` name and renamed once complete, and are refused while the world's lock file is held.

- **Manual (`manual-<UTC time>.zip`)**: created from **Back Up** on the world list and never removed by the game.
- **Automatic (`auto-<UTC time>.zip`)**: created when a running local world saves and exits cleanly (`LocalWorldSave.Saved`), whether by returning to the title or closing the application; the newest 5 automatic backups are kept. A world that was not saved, was killed, or never started makes none and pushes none out.

To restore: make sure the world is not open, move or delete the existing `worlds/<world id>/` folder if present, and unpack the zip into the `worlds` folder so `world.ini`, `world.db`, and `world.db-wal` sit in `worlds/<world id>/`.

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

Without `CARBON_TEST_POSTGRES` the store tests run on SQLite only. With it they run on both providers. CI runs the PostgreSQL cases alone in the job "Test PostgreSQL stores" when server paths change; their SQLite cases run in the server shards.

1. Start a PostgreSQL server. On Debian or Ubuntu the `postgresql` package is enough.
2. Create a login that may create databases: `createuser --createdb --pwprompt carbon_test`.
3. Put its connection string in the variable and run the suite:

```bash
export CARBON_TEST_POSTGRES='Host=127.0.0.1;Port=5432;Username=carbon_test;Password=<password>;Database=postgres'
dotnet test tests/Carbon.Host.Tests.slnx -c Release
```

Each test creates a database named `carbon_test_<id>` and drops it when it ends. A test that opens its database with the schema gets a copy of a template, `carbon_test_template_<id>`, which a run builds once and drops when its process ends; any other test starts from an empty database. A run that is killed can leave some behind. Do not commit the connection string.

On a throwaway server, `fsync`, `full_page_writes` and `synchronous_commit` off make the run much faster, as CI does. Never on a server that holds data.

## Writing a store test

`TestDatabase` in `tests/server/Carbon.Host.Tests` owns the choice of provider. Mark a test with `[Theory]` and `[OnEachProvider]`, take a `DatabaseProvider` as its first parameter, and get the database from `TestDatabase.Create(provider)`. Values that would have been `[InlineData]` go into the attribute: `[OnEachProvider(value)]`.

PostgreSQL enforces what SQLite does not, such as the type of a column, so seed data has to fit the schema.
