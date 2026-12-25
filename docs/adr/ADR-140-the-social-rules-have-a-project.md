# ADR-140: The social rules have a project of their own

- **Date**: 2026-12-25
- **Status**: Accepted on the owner's delegation
- **Builds on**: [ADR-060](ADR-060-friends-guilds.md), [ADR-066](ADR-066-social-hub-guild-directory-and-presence-metadata.md), [ADR-085](ADR-085-guild-vault-and-levels.md), [ADR-111](ADR-111-world-features-as-classes.md), [ADR-130](ADR-130-the-world-lends-itself-to-nobody.md). Their rules stand.
- **Scope**: `engine/Carbon.Social/` (new), `engine/Carbon.Combat/`, `engine/Carbon.Economy/`, `contracts/Carbon.Contracts.Social/`, `server/`, `desktop/Carbon.Desktop.Hud/`

## Context

Who may do what in a guild or with a friend was decided inside the server's command classes, and part of it was asked again elsewhere: the war rules and the vault had their own answers for "is this an officer". The list of rights lived in `contracts/`, which describes the wire and should not decide anything. The client could not ask the server's rules at all.

## Decision

- **D1 — `engine/Carbon.Social` holds the social rules.** It depends only on `contracts/`. `Carbon.Combat`, `Carbon.Economy`, the server's abstractions and application and the desktop HUD may reference it; it references none of them. `GuildPermissions` lives there and names every right, including starting and answering a war and withdrawing from the vault without limits; the war rules and the vault rules ask it. Beside it are friendship, filing an application, the power floor, the leaderboard order and directory sorts, the lengths of a guild's name and tag, and the request budget. It has its own tests.
- **D2 — A guild keeps its own members.** `Guild` joins, leaves, kicks, changes a rank, hands over the lead, sets the notice and takes renown, and answers either that it did or which refusal comes first. Nothing outside seats a member or sets these values. A guild is made with its founder, who leads it, or from what was saved. `GuildMember` is its member and the only type for one; the stored `GuildRecord` and the database rows are unchanged. It knows ids, names, ranks and the times passed in: no connection, lock, store, system line or clock.

The server still decides what is said to whom, what is written and under which lock.

## Alternatives considered

- **Keep the rules in the server.** The client and the other engine rules could not ask them, and a second copy would appear.
- **Put them in `contracts/`.** The wire description would carry behaviour.
- **Put them in `Carbon.Economy` or `Carbon.Combat`.** Friends and guild membership are neither, and each would depend on the other for the rights.

## Consequences

- One new engine project and test project. No wire, database or package change.
- `GuildPermissions` moved out of `Carbon.Contracts.Social`; nothing of the old place remains.
