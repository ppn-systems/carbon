# Persistence

A server keeps its data in `Nalix.Database`, stored in the directory named by `CARBON_DB_DIR` (default `carbon_db`, `/data/db` in Docker) ([ADR-218](../adr/ADR-218-nalix-database-and-server-consolidation.md)).

## Schema

`CarbonDatabaseContext` (`server/Carbon.Application/Data/CarbonDatabaseContext.cs`) registers 29 `[Table]` structs under `server/Carbon.Application/Data/Tables` with one version number in `DatabaseGuard` ([ADR-119](../adr/ADR-119-no-readers-for-old-data.md)). Timestamps are stored as Unix milliseconds.

- An empty directory (or one with no `SchemaVersion` yet, or with only the `db.lock` that a start left behind before its first commit) is initialized with the current schema version when the server opens it.
- A directory with another version, corrupt database files, or foreign files that are not a `Nalix.Database` store stops the server with exit code 4 and a message that says so. The server changes and deletes nothing in it. To start anew, name a new `CARBON_DB_DIR`. A store written by a `Nalix.Database` whose file format this build cannot read, such as 14.4.6, is refused the same way.
- One process at a time opens a directory (`db.lock`). A second one stops with exit code 1 and says the directory is already open.
- A character's row holds, among the rest, the bed it calls home: world and tile ([ADR-139](../adr/ADR-139-home-is-where-you-slept.md)).

When a build raises the version of the world generator, a server refuses the database that another version wrote (exit code 5, see [The terrain of a world](#the-terrain-of-a-world)): a new world is needed (ADR-175 D1).

## Memory

Every row of every table stays in memory while the server runs. Whoever opens a directory says how much room the tables take (`DatabaseMemory`); no setting does. The rows, the schema and durability are the same for both, and a directory written by one opens with the other.

| Value | Chosen for | Page size |
| :--- | :--- | :--- |
| `DatabaseMemory.DedicatedServer` | A dedicated server | The engine's default |
| `DatabaseMemory.LocalWorld` | A local world, which shares the machine with the client | The engine's smallest |

A table with a row takes at least one whole page, so the small page saves the unused slots of small tables. It does not shrink the rows: chunk changes are most of what a long-lived world holds. No table is tiered, because the eviction policy belongs to the table and would make a dedicated server read its disk in play.

## What is written together

The world is saved every few seconds, at shutdown, and before a commit that depends on it. One transaction carries the rows that belong to each other: farm plots, the chunks holding chests and plots, the characters that exchanged something with them ([ADR-103](../adr/ADR-103-farming.md) D9), and the bounty board of a hero who claimed a reward ([ADR-175](../adr/ADR-175-what-a-server-keeps-and-how-it-ends.md) D7). A server that stops before it loses the claim and the reward together, and the contract can be claimed again.

Finished auctions are deleted 7 days after they ended ([auction house](../social/auction-house.md)), and expired mail is settled on access ([mail](../social/mail.md)). A failed sweep is one warning and is tried again 6 hours later.

If the database cannot undo a failed transaction completely, it refuses every read, write and checkpoint until it is opened again: saves fail from then on, and the server has to be restarted.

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

The server image is published at `ghcr.io/ppn-systems/carbon-host` (`linux/amd64` and `linux/arm64`). `deploy/docker-compose.yml` pulls it (pinned with `CARBON_IMAGE_TAG` when set, otherwise `latest`) and runs the server with `CARBON_DB_DIR=/data/db` and `CARBON_BACKUP_DIR=/data/backups`. The image works in `/data/`, a volume: `server.ini`, the server's handshake key, the database directory, and backups are written there.

```bash
cp deploy/.env.example deploy/.env
docker compose -f deploy/docker-compose.yml up -d
```

To build the image from a local checkout instead of pulling it, use `deploy/Dockerfile.host` from the repository root (`docker build -f deploy/Dockerfile.host -t carbon-host:local .`).

## Backup

A backup holds everything the server keeps, the gameplay secret included ([ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)): treat it like the database itself. It also holds the terrain it was built on, so restore it on a server with the same seed and `worlds.json` values (a local world keeps its seed in `world.ini` beside `db/`): others are refused, see [The terrain of a world](#the-terrain-of-a-world).

### Online snapshots

`/backup` (the owner and the console) saves the world, then writes an LZ4 snapshot via `DatabaseDataSource.CreateSnapshot` into `carbon-backup-<UTC time>-<sequence number, 20 digits>.snap` while the server runs. One backup is written at a time, under a temporary name until it is whole. A stop waits for one that has begun, scheduled or asked for, for 10 seconds, and begins none; one that needs longer is named in a warning ([ADR-175](../adr/ADR-175-what-a-server-keeps-and-how-it-ends.md) D4).

| Variable | Default | Meaning |
| :--- | :--- | :--- |
| `CARBON_BACKUP_DIR` | `backups` beside `CARBON_DB_DIR` | Where the backups go. |
| `CARBON_BACKUP_INTERVAL_MINUTES` | `0` (off) | Writes one by itself this often. |
| `CARBON_BACKUP_KEEP` | `14` | How many are kept. Only files with the name pattern above are ever deleted. |

To restore: stop the server, move the database directory aside, copy the backup into an empty directory as `snap_<sequence number>.dat`, and check it with the same environment before you open the server again. The number is the one the backup's name ends in, with all its digits: the database refuses a snapshot under another number.

```bash
cp carbon-backup-20261224T100000000Z-00000000000000000281.snap /data/restored/snap_00000000000000000281.dat
CARBON_DB_DIR=/data/restored ./Carbon.Host --verify-boot
```

### Local worlds

`LocalWorldBackup` writes a zip archive into `world-backups/<world id>/` beside the `worlds` folder (so deleting a world keeps its backups). Each archive holds `<world id>/world.ini` and the files under `<world id>/db/` (when present); lock files and `.tmp` files are excluded. Archives are written under a temporary `.tmp` name and renamed once complete, and are refused while `world.lock` is held.

- **Manual (`manual-<UTC time>.zip`)**: created from **Back Up** on the world list and never removed by the game.
- **Automatic (`auto-<UTC time>.zip`)**: created when a running local world saves and exits cleanly (`LocalWorldSave.Saved`), whether by returning to the title or closing the application; the newest 5 automatic backups are kept. A world that was not saved, was killed, or never started makes none and pushes none out.

To restore: make sure the world is not open, move or delete the existing `worlds/<world id>/` folder if present, and unpack the zip into the `worlds` folder so `world.ini` and `db/` sit in `worlds/<world id>/`.

## Writing a store test

`TestDatabase` in `tests/server/Carbon.Host.Tests` wraps `CarbonDatabase`. Fast unit tests call `TestDatabase.CreateInMemory()` (`CarbonDatabase.CreateInMemory()`), while WAL replay, backup, and lock tests call `TestDatabase.Create()` (`CarbonDatabase.OpenDirectory(...)` on a temporary directory).
