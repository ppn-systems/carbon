# 190 — A password that knows its cost: an operator may raise the hashing cost without locking anybody out

> **Type:** feat
> **Scope:** `server`
> **Depends on:** 129, 137, 153, 157 (on master)
> **ADR:** ADR-131 (new)
> **Declared paths:**
> - `server/Carbon.Abstractions/Security/**`
> - `server/Carbon.Abstractions/Persistence/AccountRecord.cs`
> - `server/Carbon.Abstractions/Persistence/IAccountStore.cs`
> - `server/Carbon.Application/Identity/**`
> - `server/Carbon.Infrastructure/Security/**`
> - `server/Carbon.Infrastructure/Persistence/**`
> - `server/Carbon.Host/Startup.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tests/shared/**`
> - `docs/adr/ADR-131-*.md`
> - `docs/server-settings.md`

## Context

A password is stored as 32 bytes of hash and 32 bytes of salt. The number of rounds it was hashed with is stored nowhere: it is the setting `Pbkdf2Iterations` of `config/server.ini`, one value for the whole process. Read on master and on the branches of prompts 137 and 153; check before you act:

- Whoever changes the setting locks every account out. Prompt 153 writes a warning beside it, because nothing better was in its scope.
- The cost can therefore never be raised, although what counts as enough grows every year.
- The hash and its salt travel as two values through `IPasswordHasher`, `AccountRecord`, both stores and `PasswordChangeService`, and "has the password changed meanwhile" is asked of the salt.
- The Nalix package already has a form that carries its cost: `Pbkdf2.Encoded` writes version, rounds, salt and hash into one text and checks a password with the rounds it finds there.

Nobody runs a world that must be kept, so the stored form may change without a conversion.

One fault stands beside it in the same classes, found by reading. `CachedAccountStore` keeps an account twice, by name and by id, each with its own ten minutes that start again at every use. `SetBannedAsync` and `SetRoleAsync` drop the entry by name only when the entry by id is still there. Wrong passwords and the status of a profile use only the name; after ten minutes the entry by id is gone, the one by name lives on, and somebody who was banned signs in with the old row. `AuthService` looks at `IsBanned` and the role of that row.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Write them into ADR-131 with the reasons.

- **One value.** `PasswordVerifier` in `Carbon.Abstractions.Security` is what an account stores in place of hash and salt. Only the hasher makes one and reads one; for everybody else it is opaque, equal to another by its content, and its text form never shows the content, so that it cannot reach a log.
- **The hasher answers three things.** `Verify` returns whether the password is wrong, right, or right but hashed with fewer rounds than the setting asks for today. A stored value that is damaged, foreign or carries no number of rounds is wrong, never an exception, and never checked with the setting instead.
- **One column.** `password_verifier` replaces `password_hash` and `password_salt` in both schemas, the schema version goes up by one, and an older database is refused with the message that exists. `PasswordHashColumn` goes.
- **A right sign-in renews an old one.** When the password was right but its cost is below the setting, the server hashes it again and stores the new value, behind the same gate that limits hashing, after the player has got the answer. The write happens only while the value that was checked is still the stored one, and it leaves the remember-me tokens alone. When it fails, the log names the account id, and the next sign-in tries again. A cost above the setting is left as it is.
- **Changing a password** (ADR-127) compares the verifier instead of the salt. Nothing else about it changes.
- **The unknown name** is checked against a verifier made at the setting of today, as now. Until an old account has signed in once, it answers faster than an unknown name does; ADR-131 says so.
- The comment that the first start writes beside the setting (`Startup.WarnAboutPasswordHashing`) now says that the count may be raised at any time, and what happens then. `docs/server-settings.md` says the same.
- **An account is in the cache once.** The entry by name leads to the entry by id, and there is one time for both: whatever changes the account is seen by the next sign-in under either key. A ban and a change of role also ask the store again at the moment of the sign-in's answer, not only the cache.
- No new package, no wire change, no setting for the old form.

## Tasks

1. ADR-131, then the value, the hasher and their tests.
2. Stores and schemas for both databases, with the schema snapshots.
3. `AuthService` and `PasswordChangeService`; the renewal is a class of its own.
4. Texts, documents, and every test that built a hash and a salt by hand.

## Tests

- A password hashed at one cost signs in after the setting went up, and after it went down; after the first the stored value carries the new cost and the remember-me token still works.
- The renewal does not delay the answer, does not run twice for two sign-ins at once, and does not overwrite a password that was changed between the check and the write.
- Damaged, shortened, foreign and empty stored values refuse the sign-in on both databases.
- An account that was used only by name for longer than the time of the cache is banned: the next sign-in is refused. The same for a change of role.
- Two hashers with different settings work side by side in one process, or, where the package allows only one setting for a process, the test says so and the value made under one is right under the other.
- The text form of a verifier and of `AccountRecord` holds neither hash nor salt.
- The store tests run on SQLite and PostgreSQL (`CARBON_TEST_POSTGRES`; say in the pull request whether you could run them).

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A rule stands in one place; no forwarding member, no fallback for the old form.
- Hashing never runs on the thread of the tick or of a packet handler, and the number of hashes at once stays limited as it is.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when its rule is broken; say how you tried it.
- [ ] No member outside the hasher reads rounds, salt or hash.
- [ ] The native build of the server signs in once with a new account (`dotnet publish` of the host as the image does it), or the pull request says that it could not be run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Another algorithm, password rules, two-factor sign-in, a password reset by mail.
- The limits of sign-in attempts (prompt 153) and the password dialog (prompt 137).
