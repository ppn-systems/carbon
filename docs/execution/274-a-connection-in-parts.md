# 274 — A connection, in parts

> **Type:** refactor
> **Scope:** desktop, tests
> **Depends on:** 166 part 2 (its second pull request)
> **ADR:** none (ADR-004, ADR-111, ADR-129 and ADR-138 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/Connection/**` (new)
> - `desktop/Carbon.Desktop.Networking/Session/SessionTransport.cs`, `Session/HandshakeRefusal.cs` (move or go)
> - `desktop/Carbon.Desktop.Networking/World/WorldEntrySession.cs` (`ReconnectAsync` and calls of the connection only)
> - Calls of the connection only: `desktop/Carbon.Desktop.Networking/Session/MultiplayerSession*.cs`, `Session/GameplayCommandSender.cs`, `Session/IGameplayPacketTransport.cs`, `Identity/SignInSession.cs`, and the other classes there that take the connection
> - `tests/desktop/Carbon.Desktop.Tests/**` (the tests of the connection; other tests only where they call it)

## Context

`SessionTransport` (720 lines) is everything between the client and the server. Prompt 166 left it whole on purpose. It holds:

- the TCP link: its options, connect with the handshake refusal, the time sync (2 s, best effort), the resume state, teardown. The heartbeat is Nalix's own, set in the options (15 s, 5 s, 3 misses);
- the UDP link: bind over TCP (3 s), teardown, and the fallback of a send to TCP;
- the remembered sign-in (host, port, and a user name with a password, or a token);
- what state the connection is in, spread over `IsSignedIn`, `_autoReconnectEnabled`, `_dismissed`, `_wasTcpConnectedLastFrame`, two timers, two attempt counters, two in-flight flags and whether the sessions are connected;
- the waits: TCP 1.0 s, then 1.5, 3, 5, 8; UDP the scheduled delay, then 1.5, 3, 6, 8; `MonitorHealth` counts them down in frame time, not while an attempt runs, and also reports a loss once;
- two async gates. Callers take the connect gate themselves (`AcquireConnectGateAsync`, `...Locked` methods), and `SignInSession.DropFailedConnectionAsync` tears down without it.

The other half of a reconnect is in `WorldEntrySession.ReconnectAsync`: the preconditions (they repeat what "there is a sign-in to use" means), the 6 s deadline, the gate, the choice of token or password (`SignInSession.ChangePasswordAsync` judges the same again), which `AuthStatus` ends the reconnect and which only asks for a full handshake, and the teardown when the hero did not get back in.

Threads today: the frame thread calls `MonitorHealth` and starts the gameplay sends; a reconnect starts on it and continues on the pool; sign-in, logout, fault handlers and UDP binds run on the pool; `Dismiss` comes from the network receive thread. The frame and the HUD read `Tcp`, `IsConnected` and `LinkState`. The timers and counters are plain fields written from several of these.

A fault that follows from this: nothing sets `IsSignedIn` to false when the server closes a link and no send failed. The next reconnect opens a new TCP session and counts as authenticated before the server answered the sign-in. A frame in that window resets the backoff, tries to bind UDP and arms the loss report again, so a refused answer says "connection lost" and clears the view a second time.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one state machine.** One class owns what state the connection is in: offline, connecting, linked and not signed in, signed in, lost and waiting, reconnect attempt running, dismissed, reconnect given up; beside it the UDP side: waiting, binding, bound. It takes events (linked, signed in, in the world, loss seen, attempt ended with its outcome, dismissed, sign-out, shut down, and so on) and the frame's question "what is due now", and it answers what to do. It has no socket, no `Task` and no callback, takes its time from a `TimeProvider`, and an event that does not fit the state changes nothing and says so. `LinkState` and `ConnectionLabel` follow from it. No second flag anywhere says the same; `_signedOutFlag` of `MultiplayerSession` goes too.
- **D2, signed in belongs to one link.** A new link is never signed in. A reconnect has succeeded only when the hero is back in the world: until then no frame resets the waits or binds UDP, and `LinkState` stays Reconnecting (today it says Online as soon as the new TCP link is up). A test of D1 shows: loss, attempt, new link, frames, refused answer; one loss report, and the waits keep growing.
- **D3, the waits are a thing of their own**, one rule used for TCP and UDP with their two tables. Durations and the cap stay; they are deadlines on the `TimeProvider` instead of frame time added up. A wait runs from the end of the attempt before it, as today, not from its start. `MultiplayerSession` is given the clock; tests that push frames through a wait (`MultiplayerSessionTests`, `KickedReconnectTests` and others) move a `ManualClock` by each frame's time, or they would prove nothing.
- **D4, the remembered sign-in is a class**: what is kept, what wipes what, whether a reconnect can sign in, which request it sends, and what a changed password replaces. The reconnect and the password change ask it; no other class of the client reads a password or token (`PasswordChangeLiveTests` does).
- **D5, the parts**: the TCP link (options, connect, time sync, resume state, teardown), the UDP link, the sender (UDP, else TCP; a failed send is a fault of that link only), and the reconnect. The reconnect takes the connection half out of `WorldEntrySession`: deadline, gate, open, sign in, what the answer means, teardown. `WorldEntrySession` keeps what gets the hero back into the world. The sender implements `IGameplayPacketTransport` itself; `MultiplayerSession` loses its forwarding send methods.
- **D6, locks stay inside.** No caller takes or releases one. Logout, shutdown, a failed sign-in and the two `...ForTestingAsync` cases are whole operations of the connection; the two test hooks leave `MultiplayerSession`, the tests call the connection. Every teardown of the TCP link runs under the connect gate, the failed sign-in's too, which drops only the link it used.
- **D7, each class says which thread calls it.** State changes are guarded by one lock that is never held over an `await` or a callback; what the frame reads costs no wait and no allocation. Kept: one connect, reconnect, logout or teardown at a time; one UDP bind at a time; one reconnect and one rebind in flight; the fault of an old link leaves the new one alone; a loss is reported once; a dismissal stands until the player's own sign-in opens a new link; after shutdown nothing connects; no background task faults unobserved.
- **D8, nothing else changes**: wire, send order, channels, waits, timeouts, transport options, resume and key pinning, texts.

## Tasks

1. Before the split, on the old code: tests that pin the waits of both links (extend `SessionTransportTests`; UDP's need a signed-in link to a live server, and the UDP subscribe callback counts the tries), and a recorded run with a live server over: sign-in, entry, UDP dropped, both links closed by the server, a closing server, a rejected sign-in, a password change and the reconnect after it, takeover by a second client, logout. Written down: notices, `LinkState` changes and the number of "connection lost" per step. It must give the same after, except where D2 says otherwise.
2. `git grep` what drives the connection in tests and tools; list it.
3. D1 and D3 with a table test: every event in every state, and the waits on `ManualClock`.
4. D4, then the parts of D5 one by one, each its own commit that deletes the old code. Deadlines that the client holds itself (6 s, 3 s) take the `TimeProvider`, so that `TimerClock` can end them. `TimerClock` ignores `Timer.Change`, so create the source with its delay; its `GetTimestamp` is the machine's, so the waits are tested on `ManualClock`.
5. D6 and D7. Test the fallback to TCP, a fault of an old link, a dismissal during an attempt and a shutdown during an attempt, without a socket where the split allows it.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. These rules are the client's alone and stay in `desktop/`.
- A constructor of a type this change makes has at most seven parameters (`WorldEntrySession` has far more and only must not grow). No interface with one implementation unless a test drives a class through it.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`.
- The frame's step allocates nothing in steady state, and the movement send no more than today.
- Nalix owns sockets, handshake and resume: do not rebuild them, and say what you could not confirm about them.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `SessionTransport` is gone, and no type under `Connection/` has more than 250 lines.
- [ ] `git grep -nE "AcquireConnectGate|ReleaseConnectGate|LockedAsync" desktop/Carbon.Desktop.Networking` finds nothing outside `Connection/`.
- [ ] The state machine's tests open no socket and wait on no real time.
- [ ] The D2 test fails when a new link keeps the old sign-in.
- [ ] The waits tests of task 1 pass with the same numbers, driven by the clock.
- [ ] The recorded run differs only as D2 says.
- [ ] The pull request shows types and lines before and after, the threads per class, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `TcpServerProbe`, the movement keepalive, `ServerClock`, config and mod asset sync, the server, what a lost connection clears (`SessionFeature`). Other waits, limits or notices. Faults you find: list them in the pull request, do not repair them.
