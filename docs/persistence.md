# Persistence

A server keeps its data in SQLite or PostgreSQL, chosen by `CARBON_DB_PROVIDER` (`sqlite` or `postgres`) and `CARBON_DB_CONNECTION` ([ADR-003](adr/ADR-003-native-aot-backend-and-desktop-architecture.md)). The schema migrations run when the server starts. On PostgreSQL an advisory lock makes servers that start at once apply them one after the other.

## Running the tests on PostgreSQL

Without `CARBON_TEST_POSTGRES` the store tests run on SQLite only. With it they run on both providers.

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
