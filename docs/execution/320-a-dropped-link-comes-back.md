# 320 — A dropped link comes back

> **Type:** fix
> **Scope:** desktop, server
> **Depends on:** none
> **ADR:** none (ADR-037, ADR-129 and the other reconnect rules keep standing; correct a sentence that proves untrue with a dated line)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/Connection/**`
> - `desktop/Carbon.Desktop.Networking/World/WorldEntrySession.cs`
> - `server/Carbon.Host/**` and `server/Carbon.Application/World/Players/**` (only what the cause demands)
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/server/Carbon.Host.Tests/**`
> - `docs/` (the document that holds the rules of a reconnect, a sentence each)

## Context

While prompt 314 was worked on, a test that was not committed cut a live link: `LiveHero` against a real host through the loopback relay. For ten seconds the client stayed in `Reconnecting`. Its own retry was running; the server saw `SessionResume` and `TimeSync` twice, and no sign-in and no rejoin after them. Nobody knows whether the harness or the game is at fault. No committed test cuts a link and waits for the hero to be back: `KickedReconnectTests`, `ConnectionStateTests` and `ServerConnectionTests` stand on doubles.

What the code gives, read on master 9f7e8db3:

- `LinkReconnect.AttemptAsync` opens a link with `allowResume: true`, repeats the remembered sign-in with a wait of 5 s, then `HeroRejoin.RejoinAsync`, all within 6 s. When it does not get in, it closes with `keepResume: !refused`: only an answer other than Ok makes the next try start with a full handshake.
- A comment there and ADR-129 D3 say that a transport resumed after a refusal gets no reply to its next sign-in. If the same is true of a transport resumed after a cut, each try resumes, asks, hears nothing, keeps the resume and does it again: the player never comes back.

This is a guess, not a finding. Check each statement about existing code before you act on it. Where the code differs, say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, first the proof.** A live test cuts the TCP link in the middle of a world and asks that the hero is back in the same world, at the same place, with the bag as it was, and that acts work again. It is committed whatever the cause is. The kinds of cut: both directions closed at once; a link that goes silent without closing; a server that has not noticed the loss yet; a cut in the second after the first return; UDP lost with it.
- **D2, then the cause**, named with the packets both sides saw. If it is the relay or the fake, repair that and say so; nothing in the game changes then.
- **D3, if the game is at fault, repair the cause and not the clock.** A try that was not answered never repeats the way that was not answered: the next one starts with a full handshake. If a resumed transport can never sign in again, resuming goes, with everything that only it used, instead of staying as a way that fails first. If the reason lies inside a Nalix package, whose source is not here, show it with the smallest test, take the way that works, and describe the fault in the pull request.
- **D4, safety stays.** A reconnect signs in with the remembered sign-in, is counted by the limits of the server, reads a ban fresh, and the newest connection wins. No limit is loosened for a reconnect. A server that closes answers "try again" as today.
- **D5, the player is told the truth**: "Reconnecting" as long as the hero is not back, the success once, and after the last try the words that exist for it.

## Tasks

1. The live tests of D1 on today's code. Write down which fail, how long each return takes, and what each side saw.
2. The cause, with the smallest test that shows it.
3. The repair, if one is due, and the deletion of what it makes needless.
4. The same tests 20 times in a row, half of them with the machine busy. Each waits for an event, never for a fixed time.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111); constructors of at most seven parameters; no partial file as a split.
- No `Obsolete`, no fallback, no setting kept for an older version. No new package and no new packet.
- Zero warnings, no suppression, no allocation in the frame while the link is up.
- The live tests together add at most 20 s to the desktop suite.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] A live test cuts the link and sees the hero back, for every kind of cut in D1.
- [ ] The pull request says what the cause was, what the server and the client saw, and how long a return takes before and after.
- [ ] A test you added fails when the repair is taken back; say how you tried it.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The banner's look, the world the hero stands in while the link is down, and a host that restarts. Faults you find on the way: list them in the pull request.
