# Persistence

A server keeps its data in SQLite or PostgreSQL, chosen by `CARBON_DB_PROVIDER` (`sqlite` or `postgres`) and `CARBON_DB_CONNECTION` ([ADR-003](adr/ADR-003-native-aot-backend-and-desktop-architecture.md)).

## Schema

Each engine has one statement that builds the whole schema, and one version number: `SqliteSchema` and `PostgresSchema` in `server/Carbon.Infrastructure/Persistence` ([ADR-119](adr/ADR-119-no-readers-for-old-data.md)).

- A database with nothing of Carbon's in it gets the schema and the version when the server starts. On PostgreSQL an advisory lock makes servers that start at once build it one after the other.
- A database with another version, or with tables and no version (an older build's, or another program's), stops the server with exit code 4 and a message that says so. The server changes and deletes nothing in it. To start anew, name a new SQLite file, or an empty PostgreSQL database.
- A change to the schema is a change to both statements, both version numbers and the recorded schemas in `tests/server/Carbon.Host.Tests/Schema`.

A chunk delta also carries the generator version of its world. When that number rises, the server skips the stored chunks of the earlier generator and logs one warning, and those chunks grow from the seed again. What players built or stored in them, buildings and chests included, does not come back (ADR-119).

## The terrain of a world

The database keeps the world seed, the frequency and the tile size it was first started with ([ADR-128](adr/ADR-128-server-keeps-its-terrain-and-its-last-save.md)). A server started with others stops with exit code 5 and a message that names both values; nothing is changed. A numeric `CARBON_*` variable that is set and cannot be read stops the start too, instead of leaving the default in its place.

## The last save

At shutdown the server tries to save up to four times within 15 seconds. A periodic save still running is waited for at most 5 of them. If that fails, the log says how many characters and chunks were not saved and the exit code is 6. Keep the container's stop timeout well above 15 seconds; `deploy/docker-compose.yml` gives 30.

## Exit codes

| Code | Meaning |
| :--- | :--- |
| 0 | Orderly stop, the world saved. A friend, guild, codex, achievement, tower or rift row that could not be written is only logged |
| 1 | A world tick failed |
| 2 | Singleplayer mode without a secret |
| 3 | The local world is open in another game |
| 4 | The database has another schema version |
| 5 | The database holds a world with another seed, frequency or tile size |
| 6 | The final save failed |

## Docker

`deploy/docker-compose.yml` runs the server with PostgreSQL. The image works in `/data`, a volume: `server.ini`, the server's handshake key and, without `CARBON_DB_PROVIDER`, the SQLite database are written there.

```bash
docker compose -f deploy/docker-compose.yml up --build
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

PostgreSQL enforces what SQLite does not, such as the length of a `VARCHAR` column, so seed data has to fit the schema.
