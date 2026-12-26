# 73 — Prove every store on a real PostgreSQL server

> **Type:** fix
> **Scope:** `server/persistence`
> **Depends on:** none; 70 to 72 and 74 to 78 run in parallel
> **Declared paths:**
> - `server/Carbon.Infrastructure/**`
> - `tests/server/**`
> - `docs/persistence.md` (new), `docs/README.md`, `deploy/**`
> - `server/Carbon.Application/Permissions/RoleCatalogCompiler.cs` (added by the coordinator for #387)

## Context

The game supports SQLite and PostgreSQL. Tests run on SQLite. Only the mail tests can use PostgreSQL, through `CARBON_TEST_POSTGRES` (`MailFixture`). Pets, rifts, guild war and most other stores never ran on it.

## Findings

- Verified: `MailFixture.Providers` adds PostgreSQL when `CARBON_TEST_POSTGRES` holds the connection string of a server whose user may create databases.
- Verified: each store has a shared `Sql*Store` base or its own SQL per provider, and `PostgresSchemaMigrator` lists migrations up to `0045_mail`.
- Suspected: differences hide in parameter types (`uuid`, `timestamptz`, unsigned integers), `INSERT ... ON CONFLICT`, case-insensitive names, and concurrent migrations.

## Tasks

1. Install PostgreSQL in the session (the Debian package is enough) and run a server for the tests.
2. Every store test runs on both providers through one shared way to choose the provider, reused from `MailFixture`. Without the variable the suite behaves as today.
3. All migrations run on an empty PostgreSQL database, twice, and from two servers starting at once.
4. The host starts on PostgreSQL, a character enters, changes gold, bag, pet, quest and guild, leaves, and finds everything after a restart.
5. Fix every defect found, each with a test that failed on PostgreSQL before.

## Constraints

- A schema that a released migration created is not edited; a needed change is a new migration `0046_...`, reported first as a blocker issue.
- No password or connection string is committed.
- CI stays as it is: `.github/workflows` belongs to the owner. Say in the PR what a CI job would need.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR lists each store, with its test count and result on PostgreSQL, and the server version.
- [ ] `docs/persistence.md` says how to run the tests on PostgreSQL.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
CARBON_TEST_POSTGRES='<local server>' dotnet test tests/Carbon.Host.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Databases made before carbon#313 (ADR-080).
- New stores.
