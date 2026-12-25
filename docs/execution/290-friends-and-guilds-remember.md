# 290 — Friends and guilds remember, and always answer

> **Type:** fix
> **Scope:** server, contracts
> **Depends on:** none (271 divides the social code later and keeps what this adds)
> **ADR:** none (ADR-058, ADR-060, ADR-110 and ADR-111 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/Social/**`
> - `server/Carbon.Application/Chat/**`
> - `server/Carbon.Application/Mail/**`
> - `contracts/Carbon.Contracts.Social/SystemNoticeKind.cs`
> - `tests/server/Carbon.Host.Tests/**` (new files where possible), `tests/desktop/Carbon.Desktop.Tests/**`
> - Small edits only: `server/Carbon.Application/World/Bounties/WorldBountyCoordinator.cs` (the catch and its answer; another branch changes this file, so nothing else there), `server/Carbon.Host/Program.cs` (what mail is given), `desktop/Carbon.Desktop.Abstractions/Chat/ChatTabs.cs`, `desktop/Carbon.Desktop.Hud/Chat/ChatLineFormatter.cs`, `resources/localization/en.ini` and `vi.ini`

## Context

Two kinds of fault, found by reading; nothing was run.

**A read overtakes a write that is still waiting.**

- Friend changes are applied in memory, queued in `SocialSaveQueue` and written afterwards. `SocialService.LoadAndAnnounceAsync` reads `LoadFriendsAsync` from the store without asking the queue. After a quick sign-out and sign-in a removed friend is back and a new friend is missing. It need not be quick: a save that failed stays queued until the next flush, up to `GiveUpAfter`, and the drain after a command does not retry it.
- The same read is overtaken while it runs: a friend who removes the player while the player's list is loading finds an empty list to remove from, and the rows read before the removal are then applied.
- `ChatModerationBook.SaveAsync` (block list and mute) writes once, logs a failure and never tries again. `Close` forgets the entry even while a write of a loaded entry is running or after one failed, so the next entry reads the old row: a block or an operator's mute is gone. Two saves of one character can also run at once and land in the wrong order.
- `MailService.CheckRecipientAsync` reads `IChatModerationStore` itself, so a letter passes a block or a mute that chat already applies and the store does not hold yet.

**A store that fails leaves a request with no answer.**

- `GuildCommands.ChangeMembershipAsync` awaits `IGuildVaultStore.HasItemsAsync` with no catch: the last member who leaves, or the leader who disbands, hears nothing.
- `WorldBountyCoordinator.SubmitBountyActionAsync` awaits `EnsureHydratedAsync` with no catch: the bounty board request is never answered. `BountySession.OnStatus` already keeps the board and names a refusal when the status is not `Ok` and there are no contracts.

Looked at and left alone, because what waits already counts over the store there: codex, achievements, treasure hunts, tower and rift bests, bounty progress, the character row. Guilds and applications are read at boot only. Mail, auction, the guild vault, tower, rift and slash commands answer a failing store already.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, what was read is never older than what the server did.** A list taken from the store counts only together with every change made and not yet stored, those made while the read ran included. The class that owns a feature's unwritten changes answers for them; nobody else reads those rows and takes them as they come.
- **D2, friends.** One class of `Application/Social` owns the friendship changes until the store holds them, or the queue gives them up, and gives the list of a character as D1 says. `SocialSaveQueue` stays the one place that orders and retries writes. The list, the presence sent to friends and the achievement count all come from that one answer. A sign-in does not wait for a save that fails, and a slow read holds up no other character's save. Draining the queue before the read is not enough: a failed save stays in it. A list that could not be read is not an empty list: it stays unread, is read again at the next request or after the pause the other reads use, and until then no check counts friends against it and the client is not told that there are none.
- **D3, block lists and mutes belong to `ChatModerationBook`.** It keeps a character's entry until the store holds its newest state, so a new entry never reads an older row. One write per character runs at a time, and a failed one is tried again after the pause the reads use. No command, chat line or packet handler waits for a retry.
- **D4, mail judges as chat does.** `MailService` gets a character's block list and mute from what D3 owns: the unwritten state if there is one, changes made before the row was read included, else the store. A public class of `Application/Chat` that `ChatParts` makes takes the place of the store in its constructor, so there is no further parameter. A store that cannot be read still answers `StorageFailed`.
- **D5, whoever reads for a request answers it.** The class that awaits the store for a player's request catches the failure, logs it (`StoreFailureLog`) and answers in that request's own reply. Nothing changes when it could not be read. No catch-all in the handlers and no shared wrapper.
- **D6, guild.** When the vault cannot be asked (catch around that one call, not around the change itself), the guild stays as it is and the player gets the system line `SystemNoticeKind.GuildStoreFailed = 109`, this prompt's number: in words, the server could not check it and nothing changed, in both languages, as an answer in `ChatTabs.IsAnswer`, like `GuildVaultNotEmpty`. No other wire change.
- **D7, bounty.** The answer is `OpStatus.NotFound` with no contracts, as the class answers today when it has no board; the client keeps its board and shows "not possible". No action runs, and the next request reads again.

## Tasks

1. Red tests first, each failing on today's code for the reason named, with stores that can hold or fail one call:
   - a friendship removed, and one added, with its write held or failed: sign out, sign in, read the list;
   - the other side removes the friendship while the list is being read;
   - a block and a mute whose write fails or is still running: leave, enter again; then the store recovers and holds them;
   - two blocks in a row with the first write held: the store ends with both;
   - a letter to someone whose block, and from someone whose mute, is not stored yet;
   - leave as the only member, and disband, with `HasItemsAsync` throwing;
   - a board query and an accept with the bounty store's load throwing, then the same after it recovers.
2. D2, with its tests green.
3. D3, then D4.
4. D6 with the client's line and its tab, then D7.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Constructors take at most seven parameters; one that takes more today does not grow.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no compatibility with old versions, no interface with one implementation.
- The social gate and the world lock are held where they are held today; no store call runs under either.
- No schema change, no change to a store's interface, no new package or project. Messages and writes of the successful paths keep their order (`GuildMessageOrderTests`).
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every test of task 1 failed before its fix and passes after it; the pull request says how each failed.
- [ ] `git grep -n "LoadFriendsAsync" -- server/Carbon.Application` finds one caller, the class of D2.
- [ ] `git grep -n "IChatModerationStore" -- server/Carbon.Application/Mail` finds nothing.
- [ ] With a store that fails every write, a sign-in still gets its friend list, and a block, an unblock and an operator's mute still return at once.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The division of the social code (271), the account doors and `Carbon.Handlers/Identity`.
- A friend list whose load failed (today it counts as empty), and writes still waiting when the server stops.
- New commands, limits or rights. Faults you find: list them in the pull request, do not repair them.
