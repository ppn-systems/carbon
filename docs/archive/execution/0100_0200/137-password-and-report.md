# 137 — Change the password, sign out other devices, report a player

> **Type:** feat
> **Scope:** `contracts`
> **Depends on:** none
> **ADR:** ADR-127
> **Declared paths:**
> - `contracts/**`
> - `server/**`
> - `desktop/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

A player whose password is known to somebody cannot take the account back, and abuse cannot be reported.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Two parts.

Part 1, password, ADR-127 (wire change).
- One C2S request in the identity band with the current and the new password. Encrypted like AuthLogin, only while signed in, cleared from memory in the same way as there. One S2C result with a code.
- The current password goes through the same login throttle as sign-in. Rules for the new one: 6 to 128 characters as in AuthService, and different from the old one.
- On success, in one store operation: new hash and new salt, and every remember token of the account revoked (RevokeAccountAsync exists). Then close every other session of the account. The device that made the change stays signed in and gets a new remember token if it had one.
- Same flow without a password change: a 'Sign out other devices' button that asks for the current password.
- At most 5 tries per account in 15 minutes. Log the event with the account id, never a password or token.
- Store method for SQLite and PostgreSQL. Client: a form with three masked fields on the account part of the settings, vi and en texts, not shown in local single-player worlds.
- Tests: wrong current password, throttle, old remember token refused afterwards, other session closed, sign-in with new and refused with old password, both stores.
- Stays out: reset by mail (there is no mail service), two-factor.

Part 2, /report, no ADR: it uses the slash-command path and adds no store and no packet.
- Keep the last 10 chat lines of each online player in memory with UTC time and channel; whispers only as evidence when the reporter was the receiver. Drop them when the player has been gone for 10 minutes. No allocation on the tick path.
- '/report <player> <reason>', reason up to 200 characters, 3 reports in 10 minutes per reporter, not oneself, target online or gone less than 10 minutes.
- Write one structured warning to the server log: reporter, target, account ids, reason, lines, with control characters escaped. Tell online players who hold the mute permission in one line. The reporter gets a confirmation; the target gets nothing.
- 'Report' in the chat name menu fills the command in and leaves the reason to type.
- Say in docs/chat.md that recent lines are kept in memory and written to the log when somebody reports.

- Prompt 113 changes the sign-in throttle at the same time; use the throttle as it is on master when you merge.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.
3. Write ADR-127 before the code it covers and mark it Accepted (the owner delegated the decision).

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each rule and limit in the decisions has a test that fails when it is broken; what no test can show (look, sound) is described with captures or figures.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the decisions leave out, and the monster spawner of prompt 110.
