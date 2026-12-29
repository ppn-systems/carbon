# 375 — Friends on the same network

> **Type:** `feat`
> **Scope:** opening a singleplayer world to the local network
> **Depends on:** part 2 on part 1
> **ADR:** 203, amends ADR-064 and ADR-065; written in part 1 (D1 to D9), completed in part 2 (D10 to D13)
> **Parts:** two pull requests, each on its own branch and by its own session
>
> 1. `feat/375-friends-on-the-same-network`: D1 to D9
> 2. `feat/375-2-worlds-one-can-see`: D10 to D13
>
> **Declared paths:** `contracts/`, `server/`, `desktop/`, `resources/`, `tests/`, `tools/`, `docs/`, `deploy/`

## Context

A singleplayer world is a full server that lets nobody else in. The owner of the world wants one press in the Esc menu that lets two to four friends in, with everything players do together.

What the code says:

- **The sockets most likely listen on every interface already.** ADR-064 says they are bound to 127.0.0.1, but nothing binds them there, the settings have no address, and the port probe looks at all interfaces. `LoopbackRule` in the sign-in handlers is the only barrier. Check it first and write what is true.
- Lifting `LoopbackRule` is not enough: `SingleplayerAuthOptions` sends every sign-in to the one account `local`, refuses registration and remembered sign-ins, and answers "locked" to the profile check. Switching it off locks the owner out, because `local` has no password.
- With cheats on, `ConnectionRoleTracker` gives **every** connection the owner's role. `CreativeAccess` and `EnforceSingleplayerGameModePolicy` act on every player too.
- `HudUiState.IsSingleplayer` is set once per scene and means two things: "this world is mine" (save and quit, cheats, no account page) and "I am alone" (no party, trade, duel, guild, auction, invitations, ping line). About twenty places ask it.
- Ports are random at each start. The ground where players arrive is open to building in a local world. A world stops without a word to others.

## Decisions

**Part 1, the door**

- **D1, opening.** "Mở mạng LAN" in the menu of a singleplayer world, with a question first that says what it does. A line on the control channel opens the door at run time and is answered, so that the menu shows what is, not what was asked. It holds until "Đóng" or until the world is left; the next start is closed again.
- **D2, who may knock.** While open, addresses of the machine itself, of private and link-local networks and of the ranges Tailscale (100.64.0.0/10), Radmin (26.0.0.0/8) and Hamachi (25.0.0.0/8) use, for IPv4 and their IPv6 counterparts. Everyone else is refused as today, and an unknown address is refused. At most eight players, the owner included.
- **D3, two ways in.** The account `local` is reached only from the machine itself with the secret of the start, whatever else is open. Everyone else goes the ordinary way with name, password, all its limits and remembered sign-ins, and can neither register nor sign in as `local`. The secret never leaves the machine.
- **D4, rights.** Cheats, the owner's role and the world's mode belong to `local` alone. A guest has the ordinary role; in a creative world a guest plays creative. The place of arrival is protected while the door is open.
- **D5, the owner's own screen.** The two meanings of `IsSingleplayer` become two answers. While others may come, everything players do together is there for the owner as for the guest, without a new sign-in: party, trade, duel, friends, chat, rift together. Closing takes it away again.
- **D6, the address.** A singleplayer host takes a fixed port of its own when it is free, else a free one. The menu shows the addresses to tell a friend, with the port, and copies one on a press. The guest uses "Direct connection", which exists.
- **D7, the end.** Closing the door, leaving and quitting tell the guests why, save their characters and let them go; they see a sentence, not a lost connection that tries again. The owner can send a guest out from the list of players; who was sent out cannot return until the door is opened anew.
- **D8, no pause.** An open world does not pause (prompt 371). It does skip the night when everybody sleeps (amended by the owner's word of 2026-12-28): the night passes when every player in the host, over all its worlds, lies in an intact bed at night. One who is awake, dead, in a mine or in a rift holds it up; one who leaves or is sent out no longer counts, and that can itself complete the sleepers. With two or more players nobody presses anything, and no count of sleepers is shown: lying down is enough. Once the last one lies, five seconds pass in which anybody can still get up; then the screens darken together and it is morning for all. Alone, open or not, the button of 372 stays. The refusals of 372 D5 hold for all, a sleeper who is hunted or hit wakes and breaks the sleep of all, everyone gets 372 D8, and the world gains the time once (372 D9). A dedicated server skips no night.
- **D9, coming back.** Guests' characters stay in the world and are there when it is next opened.

**Part 2, seen without an address**

- **D10, a call.** While open, the host sends a small datagram to the local network every two seconds on a fixed port: a mark, the wire version, the world's name, the port, how many are in and how many may be. No secret, no seed, no name of a player.
- **D11, listening.** The client listens only while the page of servers is shown. Worlds stand in a group of their own, "Trong mạng LAN", appear within some seconds and go when the calls stop. The address is the sender's, never one from the content. A world of another version is shown and says why it cannot be entered.
- **D12, foreign data.** Everything in the datagram is checked: length, version, characters, number of entries. A flood of calls costs neither memory nor frames.
- **D13, honest words.** Tailscale carries no broadcasts, Radmin does; the menu's text and the document say when an address must be typed, and what to allow when Windows' firewall asks.

## Definition of done

- [ ] Part 1: tests against the real handlers for every kind of address with the door closed, open and closed again; for `local` from outside, with and without the secret; for a guest with cheats on using a command; for the owner reconnecting while open.
- [ ] A scenario with two real clients: open, join, party, trade, close; the guest reads the reason and is saved. It runs in CI like the two-client scenarios that exist.
- [ ] A test names every place that asked `IsSingleplayer` by which of the two answers it now uses, or the type makes a wrong use impossible.
- [ ] Part 2: tests with hostile datagrams, and one with two processes on the loopback interface.
- [ ] Captures of the menu closed and open, and of the list of servers.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Playing over the internet, port forwarding, moving the world to another owner, a password for the room.
