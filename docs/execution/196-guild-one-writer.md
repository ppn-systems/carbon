# 196 — A guild has one writer

> **Type:** refactor
> **Scope:** server, contracts
> **Depends on:** 157, 192
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `server/Carbon.Application/Social/**`
> - `contracts/Carbon.Contracts.Social/GuildPermissions.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/contracts/Carbon.Contracts.Tests/**`

## Context

`Guild` in `server/Carbon.Application/Social` only holds data: a public `List<GuildMemberRecord> Members` and settable `Notice` and `Renown`. Fourteen lines in four files write it: `GuildCommands.cs` (866 lines), `GuildApplicationCommands.cs` (462), `SocialService.cs` (464) and `SocialService.GuildWar.cs`. Joining a guild is written three times: in `CreateGuildAsync`, in `CompleteGuildInviteAsync` and in `GuildApplicationCommands.AcceptAsync`. Each copy adds the member, sets `GuildOf`, counts the achievement, clears the open applications and queues the save. 'Find me, find my guild, check my right' is written seven times. `GuildCommands` founds guilds, changes members, builds every view and sends every message. It learns about `GuildApplicationCommands` through `AttachApplications`, a setter, and therefore has branches for the time before it is called. What a rank may do stands as pure rules in `GuildPermissions` on the server. The client cannot see that class and compares ranks by hand, most of all in `SocialGuildTab` (23 uses of `GuildRank`), and in `SocialInvitesTab`, `SocialFriendsTab`, `PlayerTargetElement` and `SocialWindow`.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- `Guild` writes itself. It gets `Seat`, `Remove`, `SetRank`, `TransferLead`, `Refresh` (what `SocialService` writes today when a member enters, grows or leaves), `SetNotice` and `AddRenown`. Outside the class `Members`, `Notice` and `Renown` can only be read.
- `GuildRegistry` holds the guilds, the used names and tags, who is in which guild, and who is founding one (today `Guilds`, `GuildByTag`, `GuildOf`, `GuildNames`, `GuildTags` and `Founding` of `SocialState`). Its method `JoinLocked` is the only place where a character becomes a member. It keeps the five steps in today's order: add the member, set the guild of the character, count the achievement, clear the open applications, queue the save. Founding, an accepted invitation and an accepted application call it.
- `GuildApplicationBook` holds the open applications (today `ApplicationsByGuild`, `ApplicationsByCharacter` and the four methods of `SocialState` that change them). It is made before `GuildCommands`, so `AttachApplications` and the branches for null go.
- `GuildFounding` takes `CreateGuildAsync` with the price, the name and the tag. `GuildCommands` keeps invite, leave, notice, kick, change of rank, change of lead and disband. `GuildApplicationCommands` keeps apply, cancel, accept and decline.
- `GuildBroadcast` is the only class that builds and sends guild info, tags, application views and notices to a guild.
- One method `TryGetActorLocked` replaces the seven copies of 'find me, my guild, my right' (invite, leave, set notice, change member, disband, accept, decline). The notice for each refusal stays the same.
- `GuildPermissions` moves to `contracts/Carbon.Contracts.Social` beside `GuildRank`. `CharacterNameRules` stands in the contracts for the same reason: both sides ask it. It gets `CanPromote(actor, target)` and `CanDemote(actor, target)`. The windows of the client start to use it in prompt 178, not here.
- The parts are made inside the constructor of `SocialService`. Its constructor, `ISocialService` and `Program.cs` do not change. No new lock: the lock of `SocialState`, the semaphore per guild and the order of saves stay.
- Order of messages, part one. Founding: notice GuildCreated, guild info, tags to everyone, application updates, saves. Accepted invitation: notice GuildJoined to all, guild info, tags, application updates, saves. Leaving: notice to all (GuildLeft or GuildDisbanded), guild info if the guild stays, empty applications and then empty guild info to the one who left, tags, saves.
- Order of messages, part two. Kick: notice to all, guild info, empty info and then empty applications to the one who was kicked, tags, saves. Promote, demote and new lead: notice to all, guild info, application view to the target, saves. Disband: notice to all, for each member empty info and then empty applications, tags of all names, saves. Accepted application: notice GuildJoined to all, notice GuildApplicationAccepted to the applicant, guild info, tags, applications to the officers, applications to the officers of the other guilds, saves.
- Prompt 192 repairs `SocialService.OnPlayerLeft` and the last online time of an applicant who is offline. Keep its tests green and do not repair them again.

## Tasks

1. Write tests on the old code that record, for each case of the two decisions about order, the calls of the message sink and the saved records. Test an accepted application with the applicant online and offline.
2. Move the writes of members, notice and renown into `Guild` and close its lists.
3. Make `GuildRegistry` with `JoinLocked` and `GuildApplicationBook`; delete `AttachApplications`.
4. Make `GuildBroadcast`, `GuildFounding` and `TryGetActorLocked`; delete the copies.
5. Move `GuildPermissions` to the contracts and add `CanPromote` and `CanDemote` with a table test over all pairs of ranks.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `SocialServiceTests`, `GuildVaultTests`, `GuildWarWorldTests`, `SocialStoreTests`. No test holds the order of messages today; the tests of task 1 come first and are green on the old code.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Chat, parties, mail, the handlers, every file of the client, the stores, `Program.cs`.
- Beside this prompt may run: Every other prompt of this list and 164 to 181. Prompt 178 uses `GuildPermissions` after this one.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
