# 271 — A guild has rules of its own

> **Type:** refactor
> **Scope:** server, engine, desktop
> **Depends on:** 266 (it owns the war's use of a member's rank)
> **ADR:** ADR-140 (new, short: a project for the social rules, D1 and D2; accepted on the owner's delegation). ADR-060, ADR-066, ADR-085, ADR-111 and ADR-130 keep their rules
> **Declared paths:**
> - `server/Carbon.Application/Social/**`
> - `engine/Carbon.Social/**` (new), `tests/engine/Carbon.Social.Tests/**` (new)
> - `engine/Carbon.Economy/Vault/**`, `tests/engine/Carbon.Economy.Tests/**`
> - `contracts/Carbon.Contracts.Social/GuildPermissions.cs`, `tests/contracts/Carbon.Contracts.Tests/GuildPermissionsTests.cs` (both move)
> - `server/Carbon.Abstractions/Social/**`, `server/Carbon.Infrastructure/Persistence/Sql/SqlSocialStore.cs`, `tests/shared/Persistence/InMemorySocialStore.cs` (the member type)
> - `desktop/Carbon.Desktop.Hud/Social/GuildMemberRights.cs`, `Social/Tabs/SocialFriendsTab.cs`, `Social/Tabs/SocialGuildTab.cs`, `Social/Tabs/SocialGuildCreatePage.cs`, `Chat/ChatPanelState.cs`, `Elements/PlayerTargetElement.cs`
> - `desktop/Carbon.Desktop/Gameplay/GuildWars/GuildWarInteraction.cs` (the war flag)
> - `tests/server/Carbon.Host.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**`
> - Caller and listing edits only: `server/Carbon.Host/Program.cs`, `Startup.cs` and `Composition/**`; `server/Carbon.Application/World/War/**`, `engine/Carbon.Combat/War/**`; `server/Carbon.Application/Chat/**` (it calls `SocialState.ShortName`); `desktop/Carbon.Desktop.Hud/Windows/SocialWindow.cs`, `Social/Tabs/SocialInvitesTab.cs`; the solution and project files that must name the new projects (`Carbon.slnx`, `engine/Carbon.Engine.slnx`, `tests/Carbon.Engine.Tests.slnx`, `tests/Carbon.Architecture.Tests.slnx`, `Carbon.Architecture.Tests.csproj` and the projects that use them); `tests/architecture/Carbon.Architecture.Tests/WorldCompositionTests.cs`; `ARCHITECTURE.md`, `docs/architecture.md`, `docs/adr/ADR-140-*.md`

## Context

`server/Carbon.Application/Social` is already cut into files, but not yet into duties:

- `SocialService` (two partial files, listed in `WorldCompositionTests`) takes 14 constructor parameters. It builds the whole social side, **and** is four ports: commands (`ISocialService`), presence (`IPlayerPresenceObserver`), guild chat (`IGuildChannel`), the war's roster (`IGuildWarRoster`), and it also boots, flushes and shuts down.
- `GuildCommands` (490 lines, 9 parameters) is seven use cases (invite, leave, notice, kick, rank, lead, disband); `GuildApplicationCommands` (357, 10) is four; `FriendCommands` is three plus the friend list view. `GuildVaultCommands` (370) is the gate that lets one operation run per guild, the withdrawal rule, the commit whose answer may be lost, and telling the viewers.
- `Guild` is a seat list with public mutators (`Seat`, `Remove`, `SetRank`, `TransferLead`): every rule about it stands in whoever calls it.

Rules that stand twice or more:

- **joining** (not bound, not full, the `GuildMemberRecord`, `JoinLocked`, then notice, info, tag, application lists): `CompleteGuildInviteAsync` and `AcceptAsync`; "bound" and "full" again in `InviteAsync` and `ApplyAsync`;
- **friendship** (already friends, whose list is full): the request and its completion, in different shapes;
- **the online member with guild, rank and join time**: `GuildActorGate`, `GuildVaultCommands.TryGetMember`, `TryBuildMemberLocked` of the war, `FindApplicantId`;
- **what a character is shown as** (live values when online, else the last known ones): friend list, guild info, applications, directory, accepting an application. `Math.Max(100, power)` stands in `OnPlayerEntered`, `OnPlayerLevelChanged` and three times in the directory;
- **officer**: `GuildPermissions` has it in four rules (invite, kick, notice, applications), and still `GuildWarService` tests `Leader or Officer` two times (266 moves that into the engine), `GuildVaultCommands` compares a rank with `Officer` five times, `PlayerTargetElement` and `SocialWindow` test `>= Officer`; the client's war buttons (`GuildWarInteraction.Press`) read the chat's flag `CanInviteToGuild` to mean "may answer a war";
- **may invite this player** (rank, no tag, not a member): `SocialFriendsTab.CanInviteToGuild` and `PlayerTargetElement.Actions`;
- **an offer to someone who blocked the sender is not delivered and looks sent**: friend request and guild invite.

`GuildPermissions` is a rule living in `contracts/`. No module of `engine/` is about social matters. Name cleaning and masking need `ChatTextSanitizer` and `ChatProfanityMask` of the server; block lists live in `Chat`. `GuildMessageOrderTests` pins the order of packets and writes for the successful changes, not the refusals.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, `engine/Carbon.Social` holds the rules**, depending only on `contracts/`: a new project with its own tests. `Carbon.Economy`, `Carbon.Combat`, `Carbon.Abstractions` and the HUD may reference it, never the other way. `GuildPermissions` moves there and gains the rights that are asked by another name today (answering and starting a war, withdrawing without limits); the war rules of 266 and the vault rules ask them there. No second copy stays.
- **D2, a guild keeps its own members.** A `Guild` entity there joins, leaves, kicks, changes a rank, hands over the lead, sets the notice and takes renown; each answers whether it was possible or **which** refusal comes first, and nobody outside seats or sets: a guild is made with its founder or from what was saved. `GuildMemberRecord` moves there as the guild's member (one type, not two); `GuildRecord` and the rows stay as they are. It knows ids, names, ranks and times passed in; no connection, lock, store, system line or clock.
- **D3, the other rules are values or pure functions beside it**: friendship; filing an application (duplicate, the player's and the guild's limit); the power floor; the order of the leaderboard and of the directory sorts with its totals; the lengths of a name and a tag (the server's cleaner and the client's create form both ask; character and mask checks stay on the server, and the form accepts and rejects what it does today); the request budget (`SocialRateLimiter`, with its two limits passed in). A member's withdrawal rule (wait, daily count, what is left, officers free) goes to `GuildVaultRules`, which holds the vault's rules already.
- **D4, one use case, one class**, in folders for friends, membership, applications, vault and presence. An accepted invitation and an accepted application join through the same class; each keeps its own messages and their order. The blocked-sender offer is one class. The guild lock around leave, kick, promote, demote, hand-over and disband (and the vault-not-empty check) stands once; invite, join and notice still do not take it.
- **D5, one answer to "who is this, and in which guild"**, asked by the use cases, the vault and the war roster. One answer to "what is this character shown as".
- **D6, what others are told stands in one place per subject** (friends; guild info and tags; application lists; vault). Use cases hand over what happened; nothing is sent under the gate that is sent outside it today (ADR-060 D8).
- **D7, ports are implemented by whoever owns the subject**, and a composition class like `PartyParts` builds the parts, loads at boot, flushes and disposes. The achievement recorder is still handed over after it is built, because the recorder's announcer asks the guild channel. `SocialService` goes: no facade that forwards. The class behind `ISocialService` only chooses the use case. No new interface for a single implementation. A server without a vault has no vault parts, decided once at composition.
- **D8, nothing a player sees or a store holds changes**: notices and their arguments, which refusal wins, packets and their order, writes and their order, silence where there is silence.
- **Two pull requests**: the first is tasks 1 to 3 (the recorded answers, D1 to D3), the second D4 to D9.
- **D9, the client asks the engine.** "May invite this player" is one method beside `GuildMemberRights`; the chat menu keeps asking the rank only. The war buttons get a flag of their own, set from and named after the war right; the chat's flag stays the chat's.

## Tasks

1. Before any change, on the old code, a table test through the public ports that records the answer (notices, packets, writes) of **every** friend and guild action, unknown values included: sender without a guild, member, officer, leader, leader alone; target empty, unknown, oneself, an online stranger, someone in another guild, member, officer, leader, an applicant online and offline, one who blocked the sender; plus full guild, full lists, application limits and the request budget. At the end only the way it builds the social side has changed. Note that today a bad name or notice is answered before membership is looked at, a kick of an unknown name answers `NotInGuild` to any member, and a blocked invite still spends the budget: keep all of it.
2. The same for the vault by rank and membership age where `GuildVaultTests` leaves a gap.
3. ADR-140, then D1 to D3 with engine tests (the permission matrix moves; each guild change × each rank of actor and target).
4. D5 and D6, then the use cases one by one, each commit deleting the old code.
5. D7, then D9 with tests of the two client callers. Lower `s_splitTypes`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Constructors take at most seven parameters; no bag of dependencies in their place. Only the composition class of D7 takes more: what the host gives `SocialService` today.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no compatibility with old versions.
- One gate guards the social state, no store call runs under it, and no world lock is taken; say where a class expects the gate.
- No wire change, no schema change, no new package. The only new projects are those of D1.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The recorded answers of tasks 1 and 2 did not change.
- [ ] `git grep -nE "class (SocialService|GuildCommands|GuildApplicationCommands|FriendCommands)\b"` finds nothing.
- [ ] No type under `Application/Social` or `engine/Carbon.Social` has more than 250 lines or a constructor of more than seven parameters (the composition class of D7 excepted); no `partial` there except for source generators.
- [ ] `git grep -nE "GuildRank\.(Officer|Leader)" -- server desktop` finds only seating a founder, changing a rank and choosing a label or picture.
- [ ] `engine/Carbon.Social` is in the engine and repository solutions, its tests run in CI, and `ARCHITECTURE.md` lists it.
- [ ] `WorldCompositionTests` passes without a `SocialService` row.
- [ ] The pull request shows types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Parties, chat and its block lists, the guild war beyond the calls named above, the social windows' layout and sessions.
- New rights, limits, commands or texts. Faults you find: list them in the pull request, do not repair them.
