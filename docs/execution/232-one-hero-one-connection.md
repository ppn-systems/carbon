# 232 — One hero, one connection

> **Type:** fix
> **Scope:** contracts, server, desktop
> **Depends on:** 154 (approved; this branch starts on top of it)
> **ADR:** ADR-138 (new, part of this change; accepted on the owner's delegation), a note in ADR-103
> **Declared paths:**
> - `contracts/Carbon.Contracts.Social/SystemNoticeKind.cs`
> - `server/Carbon.Abstractions/World/**`
> - `server/Carbon.Application/World/WorldSessions.cs`
> - `server/Carbon.Application/World/WorldTransfers.cs`
> - `server/Carbon.Application/World/WorldDirectory.cs`
> - `server/Carbon.Application/World/Sessions/**` (new)
> - `server/Carbon.Application/World/AuthoritativeWorld*.cs` (only `Admit`, `EndSessionsOf` and `RefreshPlayerVisibility`)
> - `server/Carbon.Application/World/Arenas/ArenaReturn.cs`
> - `server/Carbon.Application/World/War/GuildWarMoves.cs`
> - `server/Carbon.Application/World/Seasons/SeasonService.cs`
> - `server/Carbon.Application/World/Treasure/TreasureService.cs`
> - `server/Carbon.Application/Chat/ChatEvidenceLog.cs`
> - `server/Carbon.Handlers/Identity/IdentityHandlers.cs`
> - `server/Carbon.Handlers/Maps/MapHandlers.cs`
> - `server/Carbon.Host/Networking/**`
> - `server/Carbon.Host/Startup*.cs`
> - `desktop/Carbon.Desktop.Abstractions/Singleplayer/**`
> - `desktop/Carbon.Desktop.Networking/Session/**`
> - `desktop/Carbon.Desktop.Networking/World/WorldEntrySession.cs`
> - `desktop/Carbon.Desktop.Networking/Player/InventorySession.cs`
> - `desktop/Carbon.Desktop.Networking/Singleplayer/**`
> - `desktop/Carbon.Desktop.Hud/Banners/ConnectionBannerWidget.cs`
> - `desktop/Carbon.Desktop/Menu/MenuFlow.cs`
> - `desktop/Carbon.Desktop/Scenes/**` (only where a scene leaves a world)
> - `resources/localization/en.ini`
> - `resources/localization/vi.ini`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/adr/ADR-138-one-hero-one-connection.md`
> - `docs/adr/ADR-103-*.md`
> - `docs/server-settings.md`

## Context

Read in master at 2cc58615 and in prompt 154's branch, and confirmed by a second reader. Nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **A second sign-in freezes the first client.** `WorldSessions.EnterNewestLocked` ends the older session of the character with `EndSessionsOf`, which only removes the player from the world. The older connection stays open, gets no message, and the presence observers (chat, friends, guild, party, achievements) are not told. The first computer shows "ONLINE" while nothing moves. While both are open, a party invitation finds the older connection first and gives the seat to the dead session.
- **"Entered" and "left" can swap.** `WorldSessions.Leave` tells the observers that a player left and only then waits for the gate. `TravelAsync` and `TryEnter` tell them that the player entered after they let the gate go. A connection that closes in between is told as left, then as entered, and nobody says "left" again: the player stays online for friends, party and `/list` until the server restarts.
- **A failed save swallows the journey.** `WorldTransfers.TravelAsync` moves the player, then waits for the save, and throws when the save fails. `WorldZoneTransfer` is never sent: the server has the player in the new world while the client draws the old one. `GuildWarMoves` and `ArenaReturn` catch the exception with the comment that the player has arrived, and send nothing either.
- **What belongs to a visit can arrive too early.** The world tells a newcomer about the running treasure hunt and the season on its next tick. The answer to a portal leaves only after five saves. The client then clears hunt and season when `WorldZoneTransfer` arrives, and nobody sends them again.
- **Goods that were lost between two locks.** `EnterNewestLocked` reads the record that waits to be saved, and `Admit` takes the lock of the world again. A vault, auction or mail commit that ends between the two puts the goods into the waiting record only; `Admit` enters with the older copy and saves it.
- **`/report` without the insult.** `ChatEvidenceLog.Entered` takes earlier lines over only from the list of those who left. A player who signs in again while the old connection is still open starts empty, and the old lines are lost.
- **An empty bag after a slow reconnect.** `ReconnectAsync` has six seconds for everything. `FetchSnapshotAsync` clears the bag first; when the time runs out the exception is dropped with a comment about a retry that no code does. The player sees an empty bag, hotbar and no worn gear.
- **A singleplayer world that was not saved, and nobody says so.** `LocalWorld.StopAsync` waits five seconds, then kills the host, while the host may try the last save four times within fifteen seconds. The exit code for a failed save (`WorldTickStopReason.SaveFailed`) is never read. `Dispose` waits three seconds.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **D1 — The newest connection wins, and the older one is told.** Entering a world ends the older session of the same character as today. The entry hands back the connections it ended. For each of them the presence observers hear "left" before they hear "entered" for the new one, the older client gets a `SystemNotice` of the new kind `EnteredElsewhere = 108` (no arguments), and its connection is closed after that notice has been sent. One class on the host side owns this ("tell, then close"); it does not block the tick or the gate. The older client stops reconnecting on that notice, keeps its remembered sign-in, and its connection banner says in both languages that this hero is now played from another place and that the way on is back to the title screen. The chat line of the notice says the same. The two clients never throw each other out in turn.
2. **D2 — Presence is told in the order of the gate.** Who entered and who left is written down while the gate is held and told to the observers after it, in that order, by one class of its own. An arrival is told only when the connection is still bound to a world at that moment. No observer is called while the gate is held.
3. **D3 — A journey that happened is always told.** When the save of the traveller fails or its time runs out after they have moved, the player is marked as unsaved, the failure is logged once with character and world, and the journey answers `Ok` like any other. The transfer packet does not depend on a cancellation token that has run out. `GuildWarMoves` and `ArenaReturn` lose the catch blocks that only covered this. The order of the saves (ADR-103 D9) stays; the two tests in `WorldDirectoryLeftoverTests` that expect the exception now expect `Ok` and keep their assertions about the order.
4. **D4 — What belongs to a visit is told after the client knows the world.** `RefreshPlayerVisibility` is the moment at which the client knows it. The running hunt of the player and the season of the world are queued there, for a portal, an announced journey and an entry alike. They are not told twice in the ordinary case: whoever queues them earlier today stops doing so.
5. **D5 — A waiting record is taken under one lock.** `Admit` compares the record it was given with the one that waits in its world at that moment. When a newer one waits, the entry answers `Conflict`, which already makes the caller read again. No goods are copied by hand.
6. **D6 — Evidence follows the character.** `ChatEvidenceLog.Entered` also takes over the lines of the entry that holds the name now when it is the same character, and an entry whose lines were taken over never comes back to the list of those who left.
7. **D7 — The bag is asked for until it is complete.** The request for the bag has its own time limit. The list is read into a new container; changes that are pushed while it is on its way go in as they arrive, as today. Only a complete list replaces the bag on the screen. When it fails and the connection still stands, the client asks again after two seconds, and so on until it is complete or the connection is gone. The first entry into a world keeps its present rule (an incomplete bag is a refused entry).
8. **D8 — A singleplayer world says whether it was saved.** `ILocalWorld.StopAsync` waits a little longer than the host's own budget for the last save, reads the exit code, and returns whether the world was saved, was not saved, or had to be killed. The menu says "saving the world" while it waits longer than a second, and shows a dialog in both languages when the world was not saved, with the path of a file that holds the last lines of the host's output. `Dispose` waits as long. The budget of the host is a constant that both sides read from one place, or a client constant with a test that compares the two.

ADR-138 records D1 to D4 in at most sixty lines: why the newest connection wins, what the older one is told, and why a journey that happened is never taken back by a failed save. ADR-103 gets one line that points to it for D3 and D5.

## Tasks

1. Tests first, each red on the old code:
   - the same character on two connections: the first one gets the notice and is closed, the observers hear left before entered, and a party invitation accepted afterwards seats the new connection (with the live server of `tests/desktop/Carbon.Desktop.Tests/Live` for the two clients, so that the notice is proven to arrive before the close, and the older client does not come back);
   - an observer that lets the connection leave at the moment of "entered" ends with nobody online;
   - a journey whose save throws, and one whose token is cancelled after the move: the transfer is sent, the player is unsaved, the next flush saves them;
   - a portal whose saves take longer than several ticks: hunt and season arrive after the transfer packet, once;
   - the steps of D5 by hand, with a store that waits;
   - D6 in both orders of closing;
   - a reconnect whose bag request is held back once: the old bag stays, the second request fills it;
   - `LocalWorld` with a host that ends with the exit code of a failed save, one that needs eight seconds, and one that never ends (use a small script as the host and a time limit that the test sets).
2. Server: the class for the order of presence, the ended connections in the outcome of an entry, the host class that tells and closes, D3, D4, D5, D6.
3. Client: the reason of the closed link, D7, D8 and the texts.
4. ADR-138, the line in ADR-103, and `docs/server-settings.md` where it describes sessions.

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111): `WorldSessions` and `WorldTransfers` do not grow a second job. No interface with one implementation unless a port already stands there. No partial file as a split.
- Nothing on the tick allocates in steady state. Nothing waits for the network or a store under the gate of the sessions or the lock of a world.
- `SystemNoticeKind` 108 is this prompt's number. No other wire change.
- No compatibility with older clients.
- Beside this prompt may run 164 part 2 (`AuthoritativeWorld*`: change only the three named members), 190 (`IdentityHandlers`, sign-in), 178 (chat windows) and 230 (`/kick`, `/ban`, the disconnect port): keep your edits there small.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, and the pull request lists fault, test and fix in one table.
- `/list`, friends and party show a player once, and nobody who is gone.
- Both languages hold every new text; no text is cut at 1280x720 in Vietnamese.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~WorldDirectory|FullyQualifiedName~Session|FullyQualifiedName~ChatEvidence|FullyQualifiedName~Presence"
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Asking before a second sign-in takes a hero over.
- Two different characters of one account at the same time (ADR-124 D6 stays).
- The reasons a kicked or banned player reads (prompt 230 and later).
- Saving a journey before the player moves.
