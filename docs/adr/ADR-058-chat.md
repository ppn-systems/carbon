# ADR-058: Chat (World, Nearby, Whisper, Guild, System) and System Notices

- **Date**: 2026-12-01
- **Status**: Accepted
- **Amends**: [ADR-023](ADR-023-client-localization-and-vietnamese-font.md) D4 (three S2C string fields that are player text, not server prose), [ADR-017](ADR-017-tick-queued-world-commands.md) (a Nearby lookup queue drained on the world tick)
- **Scope**: `contracts/Carbon.Contracts.Social/`, `server/Carbon.Abstractions/Chat/`, `server/Carbon.Application/Chat/`, `server/Carbon.Application/World/WorldChat/WorldChatService.cs`, `server/Carbon.Handlers/Social/`, `server/Carbon.Host/Networking/Sinks/ChatOutboundSink.cs`, `server/Carbon.Infrastructure/Persistence/` (`chat_moderation`), `desktop/` (chat panel, input, session), `resources/config/chat.json`, `resources/localization/`

## Context

Carbon had no way for players to talk, and no place to show server events (level ups, bosses, announcements) other
than short-lived toasts. Upcoming features need one too: player-to-player trade (prompt #30), friends and guilds
(prompt #31) all send invitations that the player answers. The owner asked for a bottom-left chat panel that is always
visible, scrolls continuously, switches channels with tabs, fades when idle and never breaks the layout with long text.

## Decision

- **D1 — Channels.** `ChatChannel` (byte, append-only): `World` (every player online, every zone), `Nearby` (players
  within `nearbyRadius`, 640 world units by default, in the sender's zone), `Whisper` (one player by character name,
  case-insensitive), `Guild` (D6) and `System` (server only; a player line on it is refused).
- **D2 — Packets (Social band `0x5000–0x50FF`, new module `Carbon.Contracts.Social`).** C2S `ChatSend` (`0x5001`:
  channel, target name, text), `ChatBlockRequest` (`0x5002`: name, block/unblock), `SystemNoticeAnswer` (`0x5003`:
  notice id, accept). S2C `ChatMessage` (`0x5010`: channel, sender entity id, sender name, text, server tick, and
  `IsOutgoing` for the sender's copy of a whisper) and `SystemNotice` (`0x5011`: `SystemNoticeKind`, string args,
  notice id, server tick), and `ChatSettings` (`0x5012`: the World line's diamond fee, sent on world entry). Outbound packets are pooled and shared by every recipient of one send (ADR-043).
  `WireProtocol.Version` becomes **17**. Prompts #28 (audio) and #30 (P2P trade) run concurrently: whichever merges
  later takes the next free version in its own ADR.
- **D3 — Server text stays language-neutral (amends ADR-023 D4).** System lines are a `SystemNoticeKind` plus
  arguments (names, numbers, monster ids); the client picks the localized sentence (`chat.notice.*`). The only S2C
  strings added are player text: `ChatMessage.SenderName`, `ChatMessage.Text` (what a player typed) and
  `SystemNotice.Args` (names, numbers, ids and the operator's announcement text). `ServerTextNeutralityTests` lists
  them.
- **D4 — Validation.** The server cleans every line (`ChatTextSanitizer`): lone surrogates dropped, Unicode NFC (so
  Vietnamese typed with combining marks becomes the precomposed letters the font draws), control and format characters
  removed (newlines, bidi overrides, zero-width characters), whitespace collapsed, trimmed. An empty line or one longer
  than 160 UTF-16 code units (`ChatLimits.MaxTextLength`) is refused with `MessageRejected`. Listed words in
  `chat.json` are masked with asterisks, whole words only, case-insensitive (`ChatProfanityMask`).
- **D5 — Rate limit and mutes (data).** Each player has a token bucket shared by every channel (5 lines / 10 s) and a
  stricter World bucket (1 line / 5 s). A line over a limit is dropped (`RateLimited`) and counts as a violation. Three
  violations within 30 s mute the player for the next step of 30 s, 2 min, 10 min, 1 h; the steps start over once a mute
  has been over for an hour. A muted player's lines answer `Muted` with the seconds left. All values are in the
  server-only `chat.json`. The handlers' `[PacketRateLimit]` is only a coarse flood guard above this.
- **D6 — Guild ships disabled.** A Guild line answers `GuildUnavailable` until guilds exist (prompt #31 wires the
  member list; done by [ADR-060](ADR-060-friends-guilds.md) D7, where `GuildUnavailable` now means "you are in no guild"). The tab is shown dimmed. The name context menu offers Whisper and Block; Trade and Add Friend / Invite
  to Guild are added by prompts #30 and #31.
- **D7 — Routing outside the world lock.** `ChatService` (Application) runs on network threads. It keeps the roster of
  online players (`IPlayerPresenceObserver`, fed by `WorldDirectory` on enter, zone transfer and leave) in concurrent
  maps, and each member's rate state and block list behind the member's own lock. World, Whisper and System routing
  never touch the simulation. Nearby needs positions: `INearbyPlayerQuery.CollectNearbyPlayersAsync` queues a lookup
  that the next world tick answers under the world lock (`AuthoritativeWorld.DrainNearbyLookupsLocked`, no allocation
  on the tick), then the service filters and sends after the lock. Shutdown completes pending lookups with `false`.
- **D8 — Block list and mute persistence.** `/block name` and `/unblock name` (or the name menu) change the blocker's
  list; a blocked player's World, Nearby and Whisper lines never reach the blocker (a whisper still echoes to its
  sender, so blocking is not revealed). Blocks are one-way. Only an online player can be newly blocked. The list and the
  current mute are saved per character in `chat_moderation` (migration `0028_chat_moderation`, SQLite and PostgreSQL)
  and restored on the next login. Chat lines are never stored.
- **D9 — System-line API.** `ISystemNoticeService` (implemented by `ChatService`): `Notify` (one player), `Announce`
  (everyone; operator text) and `Offer` (a line with Accept/Decline; the callback runs once with the answer, an offer not
  answered within its lifetime is dropped, an answer from anyone but the offered player is ignored). The world stages the
  lines its tick produces in the outbound batch: `LevelUp` (the player who levelled) and `BossSpawned` (players within
  1600 world units of a newly spawned `MonsterRank.Boss`).
- **D10 — Client panel.** Bottom-left on the UI canvas, left of the centred hotbar / vitals cluster; when that gap is
  narrower than 220 units the panel moves above the oxygen bar instead (`ChatPanelLayout`), so it never overlaps the
  hotbar, vitals, skill bar or oxygen bar at any common resolution (`ChatPanelLayoutTests`). Tabs All, World, Nearby,
  Whisper, Guild, System with unread counts; channel colours; the background fades 8 s after the last activity and
  returns on hover, a new line or Enter (text stays readable). Enter opens the input line and sends; Esc cancels;
  `/w name [text]`, `/n`, `/world`, `/g`, `/block`, `/unblock`; a command without text switches the input channel.
  Long lines wrap inside the panel at spaces, or inside a word wider than a row (`ChatTextWrapper`). Wrapped rows are
  rebuilt only when the log, tab, width, font or language change; scrollback is a 200-line ring buffer (`ChatLog`).
  While the input line is open the keyboard types: movement, hotkeys and skills are off. IME commits arrive as
  characters and are normalized to NFC as they are typed. No explanatory text in the chrome.

- **D11 — World lines cost diamonds (owner decision; a diamond sink).** Each World line costs `worldFeeDiamonds`
  (`chat.json`, default 1; 0 makes World free). Nearby, Whisper and Guild are free. `ChatService` charges the fee
  last, after cleaning, the whisper/channel checks, the rate limit and the mute, so a refused line never costs
  anything, and sends the line only once the charge succeeded: one charge per line that goes out. The charge goes
  through `IDiamondFeeCollector.TryChargeDiamondsAsync`, which the world applies on its next tick under the world lock
  (all or nothing, `CurrencyReason.ChatFee`, wallet synced to the client and saved with the character). A short balance
  answers `SystemNoticeKind.InsufficientDiamonds` with the fee and sends nothing; it is not a rate-limit violation. The
  client learns the fee from `ChatSettings` and shows a diamond icon and the number at the right of the input line
  while it sends on World (or the World tab is open). The number turns red when the balance cannot pay; a line the
  client knows it cannot pay stays in the input, and a server refusal flashes the badge red. No sentence is shown.
  The World rate limit (D5) still applies and runs first: an unpaid attempt spends a World token like any other, so
  spamming unpaid lines is rate-limited (and can mute) like spamming paid ones. Without a fee collector (tests, tools)
  the fee is 0 and the client hides the badge.

## Consequences

- Clients on protocol 16 cannot connect to a protocol 17 server.
- A new contracts module (`Carbon.Contracts.Social`) joins the solution files, the contract guard tests and the opcode
  wiring test; later social packets (trade invites, friends, guilds) go in the same band.
- `IWorldOutboundSink` gains `IChatOutboundSink`; test sinks implement two more methods.
- Saves gain one table; no existing table changes.

## Alternatives considered

- **Route every chat line through the world command queue.** Rejected: World and Whisper need no world state, and a
  chat flood would sit in the same queue as gameplay commands. Only the Nearby lookup goes to the tick.
- **Send localized system sentences from the server.** Rejected by ADR-023 D4: the client owns the language.
- **Client-side profanity filter.** Rejected: the server is authoritative; a modified client could skip it.
