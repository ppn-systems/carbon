# ADR-060: Friend List and Guilds (with Guild Chat)

- **Date**: 2026-12-01
- **Status**: Accepted
- **Amended by**: [ADR-085](ADR-085-guild-vault-and-levels.md) (guild vault, guild levels, and no disband while the vault holds items)
- **Amends**: [ADR-058](ADR-058-chat.md) D6 (the Guild channel opens), [ADR-014](ADR-014-server-authoritative-config.md) D10 (one more server-only economy value)
- **Scope**: `contracts/Carbon.Contracts.Social/`, `server/Carbon.Abstractions/Social/`, `server/Carbon.Application/Social/`,
  `server/Carbon.Application/Chat/ChatService.cs`, `server/Carbon.Application/World/WorldChat/WorldChatService.cs`,
  `server/Carbon.Handlers/Social/SocialHandlers.cs`, `server/Carbon.Host/Networking/WorldOutboundSink.Social.cs`,
  `server/Carbon.Infrastructure/Persistence/` (`friends`, `guilds`, `guild_members`), `desktop/` (Social panel, target
  frame and chat name menu actions, guild tags on name plates), `resources/config/economy.json`, `resources/localization/`

## Context

Players could talk ([ADR-058](ADR-058-chat.md)) but had no lasting relations: no friend list and no guild ("Bang hội").
ADR-058 left the Guild chat channel disabled (D6) and the Accept/Decline system-line API (D9) ready for friend and
guild invites. The owner asked for a friend list with online status, guilds with ranks, guild chat and a compact,
visual-first UI reachable from the player target frame and the chat name menu. Owner decision: **friends see whether a
friend is online or offline, never where they are** (no world, zone, biome or position).

## Decision

- **D1 — Packets (Social band, `WireProtocol.Version` 19).** C2S `FriendCommand` (`0x5004`: `FriendAction` Request/Remove,
  name) and `GuildCommand` (`0x5005`: `GuildAction` Create/Invite/Leave/Kick/Promote/Demote/TransferLeader/Disband,
  target name, guild name, tag). S2C `FriendList` (`0x5013`: names and one online byte each), `FriendPresence`
  (`0x5014`: name, online), `GuildInfo` (`0x5015`: name, tag, the recipient's rank, member names, rank bytes, online
  bytes, the founding cost) and `GuildTagSync` (`0x5016`: replace flag, names, tags). Version 18 is player-to-player
  trade ([ADR-059](ADR-059-p2p-trade.md), merged first); this ADR takes the next free version, 19.
- **D2 — Limits (`SocialLimits`).** At most 100 friends per character and 50 members per guild. A guild name is cleaned
  like a chat line (NFC, one space between words) and is 3–20 letters, digits or spaces with at least one letter
  (Vietnamese letters allowed). A tag is 2–4 ASCII letters or digits, stored upper case. Names are unique
  case-insensitively, tags unique. A name or tag containing a word masked by `chat.json` (whole word, also with the
  spaces removed) is refused. Friend requests and guild invites share a limit of 5 per 60 s per player
  (`SocialRules`); an offer stays answerable for 60 s.
- **D3 — Friends.** A request needs the target online; the target gets an Accept/Decline system line
  (`SystemNoticeKind.FriendInvite`, ADR-058 D9). Accept adds the friendship on both sides; Remove deletes both sides.
  **Block integration:** a request or invite to a player who blocked the sender (ADR-058 D8) is never delivered, and the
  sender still sees "request sent", so blocking is not revealed. **Presence is online/offline only:** `FriendList` and
  `FriendPresence` carry a name and a flag and nothing else (`SocialPacketTests` pins the fields); a zone transfer is
  not a presence change and sends nothing. The Social panel's Whisper entry opens a whisper on the chat line.
- **D4 — Guild ranks.** Leader > Officer > Member (`GuildRank`). Permissions (`GuildPermissions`): invite — officers
  and the leader; kick — an officer or the leader, only a lower rank; promote a member / demote an officer, hand over
  the lead (the old leader becomes an officer) and disband — the leader. Members and officers may leave; the leader may
  leave only as the last member (which disbands). Invites need no proximity. An invite stands only while the guild
  exists and the inviter may still invite; accepting after it expired answers `OfferExpired` and joins nothing.
- **D5 — Founding costs gold.** `economy.json → guild.createGold` (default 10,000; server-only, ADR-014 D10). The
  service reserves the name, tag and founder, then charges through `IGoldFeeCollector`, which the world applies on its
  next tick under the world lock (all or nothing, `CurrencyReason.GuildCreate`, wallet synced and saved), like the World
  chat fee (ADR-058 D11). A short balance frees the reservation and answers `InsufficientGold`. The client learns the
  cost from `GuildInfo.CreateCostGold`.
- **D6 — Guild tags on names.** `GuildTagSync` is keyed by character name, not entity id, so it survives zone changes
  and needs no world-lock work: a player entering the world gets every online tagged player (`Replace`), and everyone
  online gets the changes (join, leave, kick, disband, a member coming online). The client draws `[TAG]` before player
  name plates (`IWorldReadModel.GetGuildTag`).
- **D7 — Guild chat.** `ChatService.GuildChannel` (`IGuildChannel`, implemented by `SocialService`) gives the sender's
  online guild members; block lists filter them like the other channels. A player in no guild gets
  `GuildUnavailable` ("you are not in a guild"). Guild lines stay free and share the chat rate limits.
- **D8 — Server design.** `SocialService` (Application) runs on network threads and never takes the world lock. One
  gate guards the online roster, friend lists and guilds. Friend, guild and tag packets are sent after the gate is
  released; system lines may be raised under it, since `ISystemNoticeService.Notify`/`Offer` only read the chat roster
  and queue the send, and take no lock the social gate also guards (no lock-order cycle). Guilds load
  once at boot and live in memory; a player's friend list loads when they enter the world. `WorldDirectory.Presence`
  becomes a `PlayerPresenceFanout` (chat, then social). Refusals and results are system lines (append-only
  `SystemNoticeKind` 16–37), localized on the client (ADR-023 D4); the only new S2C strings are character names and
  the guild name and tag a player chose (`ServerTextNeutralityTests`).
- **D9 — Persistence (migration `0029_friends_guilds`, SQLite and PostgreSQL).** `friends (character_id, friend_id,
  friend_name, created_at_utc)` with one row per side; `guilds (guild_id, name, name_key UNIQUE, tag UNIQUE,
  created_at_utc)`; `guild_members (character_id PRIMARY KEY, guild_id, character_name, rank)` — the primary key keeps
  a character in at most one guild. A guild change saves the guild row and replaces its member rows in one
  transaction; disband deletes both. Saves are queued under the gate and written in that order (`SqlSocialStore`, one
  ADO.NET implementation for both providers). `SocialStoreTests` round-trips SQLite; PostgreSQL runs the same SQL with
  `UUID`/`BIGINT` column types and has no automated test here (no server in CI), like the other Postgres stores.
- **D10 — Client.** One Social panel (hotkey **O**, Esc closes) with tabs Friends | Guild, placed left of the right HUD
  column and below the target frame. Rows are a presence dot, a rank mark (crown, chevron) and a name; clicking a row
  opens a menu with only what the player's rank allows. The Guild tab shows `[TAG] Name` and `n/50`, Leave and (leader)
  Disband — the last button needs a second click within 3 s — or, outside a guild, Create with the gold cost, which
  opens the chat line with `/gcreate ` (the chat line already handles IME and Vietnamese). The player target frame of
  ADR-059 (top left) gets its Whisper, Add friend and Invite to guild icons working next to Trade: Whisper opens the chat
  line, Add friend is lit while the player is not a friend, Invite while the local rank may invite and the player is in
  no guild (`HudOverlayRenderer.PlayerTargetActions`); a dimmed icon does nothing. The chat name menu reads Whisper,
  Block, Trade (by the line's sender id), Add friend and, for officers and the leader, Invite to guild. Chat commands `/friend`, `/unfriend`, `/gcreate name TAG`, `/ginvite`,
  `/gleave`. The Guild chat tab is dimmed while the player is in no guild. No explanatory text in the chrome.

## Consequences

- Clients on protocol 17 or 18 cannot connect to a protocol 19 server.
- Saves gain three tables; no existing table changes.
- All guilds are held in memory (≤ 50 members each); fine for one server, revisit before sharding worlds across
  processes.
- A friend request or guild invite to an offline or unknown name answers `PlayerNotFound`, so a player can tell whether
  a name is online — the same as a whisper (ADR-058); accepted as intended.
- Friend names are stored with the friendship; a character rename (not supported today) would need to update them.

## Alternatives considered

- **Guild tag in `EntitySpawn`.** Rejected: it would change the hot AoI spawn packet and need the world lock to learn
  guild changes; the name-keyed `GuildTagSync` is small and changes rarely.
- **Show a friend's zone.** Rejected by the owner: presence only.
- **A dedicated text field in the Social panel for guild creation.** Rejected for now: the chat line already handles
  IME, Vietnamese and NFC; the panel's Create button opens it with `/gcreate `.
- **Store guild membership on the character row.** Rejected: a separate `guild_members` table keeps character saves
  untouched and enforces one guild per character with its primary key.
