# ADR-131: A password that knows its cost

- **Date**: 2026-12-25
- **Status**: Accepted (delegated by the owner to the coordinating session, prompt 190)
- **Amends**: [ADR-127](ADR-127-change-password-and-sign-out-other-devices.md) (D4, D5: the verifier takes the place of the salt)
- **Scope**: `server/`, `tests/`, `docs/technical/server-settings.md`

## Context

An account stored 32 bytes of hash and 32 bytes of salt. The number of PBKDF2 rounds was stored nowhere: it is one
setting of the process, `Pbkdf2Iterations`. A change of the setting locked every account out, so the cost could never be
raised. The Nalix package has a form that carries its cost, `Pbkdf2.Encoded`. No world has to be kept, so the stored form
may change without a conversion.

Beside it, the account cache held an account twice, by name and by id, each with its own sliding ten minutes. A ban or a
change of role dropped the name entry only while the id entry was still there, so a banned account that was used by name
alone went on signing in with the old row.

## Decision

- **D1 — One value.** `PasswordVerifier` (`Carbon.Abstractions.Security`) is what an account stores. Only the hasher makes
  one and reads one. It is equal to another by content, and its text form never shows the content. A store gets the text
  it writes from `Stored` and builds the value back from a column; it looks into neither.
- **D2 — Three answers.** `IPasswordHasher.Verify` answers `Wrong`, `Right` or `RightButCheap` (right, with fewer rounds
  than the setting asks for today). Accepted is only the package's version with rounds, with 1 to 10 000 000 of them (the
  most the setting allows: a damaged count beyond it would hold a hashing slot for hours). Anything else, the package's
  older form without rounds included, is `Wrong`; it is never checked with the setting instead and never throws.
- **D3 — One column.** `password_verifier TEXT NOT NULL` replaces `password_hash` and `password_salt`. The schema version
  is 5; an older database is refused with the message that exists.
- **D4 — Renewal.** After a right sign-in at a cost below the setting, the server hashes the password again beside the
  answer, behind the gate that limits hashing, once at a time for an account. It writes only while the checked value is
  still stored (`TryRenewPasswordAsync`) and leaves the remember-me tokens alone. A failure is logged with the account id;
  the next sign-in tries again. A cost above the setting stays.
- **D5 — A value that changed during a sign-in** is checked again, so a renewal does not refuse a second sign-in that ran
  beside it, and a changed password still does (ADR-127 D5). A change of password (ADR-127) compares the verifier; when its write is refused because the
  value changed and the current password still opens the new one, it writes once more over that, without another try.
- **D6 — An account is in the cache once**, by id; the entry by name only names the id, so one row and one time hold for
  both keys. A sign-in asks the database for the account again at the moment of its answer (`FindStoredByIdAsync`): ban,
  role and verifier are taken from that row, for a password, a remember-me token and the singleplayer account.
- **D7 — One setting per process.** The package reads `Pbkdf2Iterations` from the process's configuration at each call
  and has no parameter for it, so two hashers cannot have two settings. A value made under one setting is checked with its
  own rounds under any other.

## Alternatives considered

- **A column for the rounds beside hash and salt.** Rejected: three values that only make sense together, and the package
  already writes them as one.
- **An own PBKDF2 encoding with a cost per hasher.** Rejected: the package's derivation is internal; it would take another
  implementation or a new package.
- **Renewing all accounts at start.** Impossible: the server has no password to hash again.
- **A sign-in that waits for the renewal.** Rejected: it would answer twice as slowly, and a failed write would fail a
  right password.

## Consequences

- An operator raises the cost at any time.
- Until an account with an old cost has signed in once, a wrong password for it answers faster than an unknown name does:
  the unknown name is checked against a verifier made at today's setting.
- Each sign-in reads the account from the database once more.
- Every existing database is refused; a new one is created (ADR-119).
