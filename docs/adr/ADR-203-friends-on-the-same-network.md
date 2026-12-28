# ADR-203: Friends on the same network

- **Date**: 2026-12-28
- **Status**: Accepted (by delegation of the owner, prompt 375)
- **Scope**: `contracts/`, `server/`, `desktop/`, `engine/Carbon.Primitives/Net/`, `tools/`
- **Amends**: [ADR-064](ADR-064-offline-singleplayer-and-multiplayer-server-browser.md), [ADR-065](ADR-065-slash-commands-and-rbac.md), [ADR-199](ADR-199-a-pause-that-pauses.md), [ADR-200](ADR-200-the-world-keeps-its-hour.md) (D5)

## Context

A singleplayer world is a `Carbon.Host` of its own on the owner's machine (ADR-064). ADR-064 says that it is bound to `127.0.0.1`; it is not. Its sockets listen on every IPv4 interface, and what kept others out was the check of the address at sign-in. Friends on one home network, or on a network program such as Tailscale, Radmin VPN or Hamachi, can therefore reach it as soon as the sign-in lets them.

Two meanings had grown into "singleplayer": this is the owner's world (save and quit, cheats, game mode), and nobody else can be in it (no parties, trade, duels or friends). An open world is the first and not the second.

## Decision

- **D1 — Opening.** The menu of an own world has "Open to LAN", with a question first that says what it does. A line on the control channel (`LAN 1`, `LAN 0`) opens or shuts the door, and the host answers on `stdout` (`CARBON_LAN open a,b` or `CARBON_LAN closed`), so the menu shows what is. The door stays open until it is closed or the world is left; the next start has it shut.
- **D2 — Who may come.** While it is open: the machine itself, private and link-local addresses, `100.64.0.0/10` (Tailscale), `26.0.0.0/8` (Radmin VPN), `25.0.0.0/8` (Hamachi) and their IPv6 counterparts. Everyone else is refused, and so is an address that cannot be read. An IPv4 address mapped into IPv6 is judged as IPv4. The rule is `AddressOriginRule` and nothing else decides it. At most eight players, the owner among them.
- **D3 — Two ways to sign in.** `local` signs in only from the machine itself and with the secret of this start, which never leaves the machine and is never logged. Everyone else signs in with a name and a password, under every limit and with remembered sign-ins as on a server, and can neither register nor sign in as `local`. With the door shut nobody else registers or signs in.
- **D4 — Rights.** Cheats, the owner's role and the world's game mode belong to `local`. A guest has the ordinary role whatever is stored; in a creative world a guest plays creative. The place of arrival is protected while others may come.
- **D5 — Two answers.** `IsOwnWorld` says whose machine this is; `IsAlone` says that nobody else can be in it. While the world is open the owner has parties, trade, duels, friends, chat and rifts without signing in again, and closing takes them away. A test names every file that asks either question.
- **D6 — Addresses.** The host of a local world takes TCP `57210` (UDP `57211`) when free, so a saved connection goes on working, and a free pair otherwise. The menu shows this machine's addresses with the port and copies one on a press, through the game window's clipboard, which it only writes; a clipboard that fails is said on the page. A guest uses "Direct Connection".
- **D7 — Leaving.** Closing the door, leaving and quitting tell each guest why (`SystemNoticeKind.HostClosedWorld`), take the character out of the world so that it is saved, and close the connection. The owner can send a guest out (`SENDOUT name`, `SystemNoticeKind.SentOutByHost`); that account and address stay out until the door is opened anew. Nothing more holds them out: a new account from another address is not stopped, and among friends it need not be. The client shows the reason and does not reconnect. A full world answers `AuthStatus.WorldFull`.
- **D8 — No pause.** An open world is not paused (ADR-199), for the owner alone in it too, and the client does not hold its picture. A world that is paused when the door opens goes on.
- **D8b — Sleeping together** (amends ADR-200 D5; the owner's word of 2026-12-28). In the owner's world the night passes when every player in the host, over all its worlds, lies in an intact bed at night. One who is awake, dead, in a mine or in a rift holds it up; one who leaves or is sent out no longer counts, and that can itself complete the sleepers. With two or more players nobody presses anything: lying down is enough. Once the last one lies, five seconds pass in which anybody can still get up; then the screens darken together and it is morning for all. Alone, open or not, the button of ADR-200 stays as it is. The refusals of ADR-200 D5 (blood moon, frozen time, daytime) hold for all, and a sleeper who is hunted or hit wakes, which breaks the sleep of all with nothing skipped. Everyone gets ADR-200 D8, and the world gains the time once (D9), never once per sleeper. No count of sleepers is shown. A dedicated server skips no night. `NightPassing` stays the one owner of the time.
- **D9 — Characters stay.** A guest's character is in the world's database and is there the next time.

- **D10 — A call.** While the door is open the host sends one datagram at once and then every two seconds to UDP `57212`, to the broadcast address of every IPv4 network it is on that the door would admit, so never to a network with a public address. It holds a mark (`CRBL`), the wire version, the port, how many are in, how many may be, and the world's name in UTF-8 (at most 144 bytes). No secret, no seed, no name of a player, no path. Calls stop when the door shuts and when the host is told to stop; leaving the world ends the host. A socket or network that refuses a call is said once in the log, and the world plays on. The layout is fixed across wire versions; another layout needs another mark. `CARBON_SINGLEPLAYER_CALL_TO` sends the calls to a port of this machine instead, which is how tests stay off the network.
- **D11 — Listening.** The client listens only while the server screen shows. The worlds heard stand under "On the local network" after the listed servers, in the order first heard, and are forgotten seven seconds after their last call. The address joined is the sender's; the datagram holds none. A world of another version is listed, says so and is not joined. Nothing heard is saved.
- **D12 — Foreign data.** `LanCallCodec` in `contracts/` reads a whole, sound datagram or nothing: it never throws, takes no length before checking it, takes no room for more than eight players (`LanCall.MaxCapacity`, which `GuestSeats` holds too), and refuses control, format and direction characters in the name (`LanCallName`). The client looks at no more than 64 datagrams a second, keeps at most 16 worlds and 4 of one address, and ignores a sender the door would refuse (D2).
- **D13 — Honest words.** Tailscale carries no broadcasts, Radmin VPN does. The Local Network page, the empty group and [the document](../social/local-network.md) say when an address is typed and that the firewall must allow Carbon.

The wire gains one `AuthStatus` value and two notice kinds, all appended; no packet and no opcode changes.

## Alternatives considered

- **Binding to loopback and opening a second listener.** Rejected: a listener cannot be added to the running host, and a restart would end the owner's session.
- **Multicast, or mDNS.** Rejected: broadcast is what Radmin VPN and home routers carry without any setup, and mDNS would be a dependency or a second protocol.
- **A call as a Nalix packet.** Rejected: it arrives before any handshake from anyone on the network; a small reader of its own is easier to hold to D12.
- **A room password.** Rejected for now: accounts with passwords already say who is who.
- **Admitting every address while open.** Rejected: a machine with a public address would be open to the internet.

## Consequences

- A port that was forwarded to the machine makes no difference: a public address is refused.
- `100.64.0.0/10` is also what a provider's carrier-grade NAT hands out, and `25.0.0.0/8` and `26.0.0.0/8` are public ranges that the two programs took for themselves. A stranger from those ranges could reach the sign-in of an open world that the internet can reach; they still need to register and be seen in the guest list.
- The first time, the owner's computer may ask to allow Carbon through its firewall.
- A computer on two near networks with the owner's (home and Radmin VPN) lists the world once for each address; either works.
- A stranger on the same network can send calls of worlds that are not there, or with the name of a friend's. Joining one gives it the name and password typed there, as a typed address would. A flood can fill the list or hide real worlds while it lasts, and costs nothing else.
- Listening makes the guest's computer open UDP `57212`, which its firewall may ask about.
- Rules that hold in a local world (boss timetable, drops) hold for guests too.
