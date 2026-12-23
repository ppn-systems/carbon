# ADR-066: Social Hub Modal, Presence Metadata, Guild Notice, Synced Block List, Guild Directory & Join Applications

- **Date**: 2026-12-08
- **Status**: Accepted
- **Amended by**: [ADR-085](ADR-085-guild-vault-and-levels.md) (guild level and vault packets)
- **Amends**: [ADR-060](ADR-060-friends-guilds.md) (`WireProtocol.Version` 19 → 21), [ADR-065](ADR-065-slash-commands-and-rbac.md) (`WireProtocol.Version` 20 → 21)
- **Scope**: `contracts/Carbon.Contracts.Common/WireProtocol.cs`, `contracts/Carbon.Contracts.Social/`, `server/Carbon.Abstractions/`, `server/Carbon.Infrastructure/Persistence/`, `server/Carbon.Application/` (`Social/`, `Chat/`, `World/`), `server/Carbon.Handlers/Social/`, `server/Carbon.Host/`, `desktop/` (`Abstractions`, `Networking`, `Hud`, `Input`, `Scenes`), `resources/localization/`

## Context

The initial Friends & Guilds UI ([ADR-060](ADR-060-friends-guilds.md) D10) shipped as a narrow `296×364` side panel with tight font scaling (`0.75f`–`0.88f`), minimal row information (name + online dot only), no blocked-player list, no guild notice/creation date, no guild browser or leaderboard (BXH) for guildless players, and no join-application workflow.

Owner decision:
1. Replace the cramped docked card with a spacious, centered 2-column HUD modal (`HudModalKind.Social`, hotkey **O**, `Esc` closes) matching Carbon's Craft/Skills modals (`Ui` `1.0f`/`0.875f`, natively baked `Caption`/`NumericCaption` at `1.0f`, Vietnamese NFC text input, confirmation dialogs).
2. Add the 5 server/protocol extensions:
   - Friend and guild member `Level` & `ClassId` (`HeroArchetypeClass`), updated live on world entry and level-up.
   - Guild creation timestamp (`CreatedUnixSeconds`) surfaced in guild info and directory entries.
   - Editable Guild Notice / MOTD (`GuildAction.SetNotice`), persisted in `guilds.notice`.
   - Server-synced Blocked List (`BlockedList` `0x5019`), pushed on world entry and whenever `/block` or `/unblock` mutates the list.
   - Offline `LastOnlineUnixSeconds`, stored in `characters.last_online_utc` and stamped immediately in memory when a player leaves.
3. Add a searchable **Guild Directory & Leaderboard (BXH)** plus **Join Applications** (`Apply`, `CancelApplication`, `AcceptApplication`, `DeclineApplication`) so players not yet in a guild can browse ranked guilds, inspect guild stats/notice, apply to join, or create a guild directly inside the modal.
4. **Preserve ADR-060 Privacy Invariant**: neither `FriendList`, `FriendPresence`, `GuildInfo`, `GuildDirectorySync`, nor `GuildApplicationsSync` ever carries world, zone, biome, or position coordinates.

## Decision

- **D1 — Wire Protocol (`WireProtocol.Version = 21`).**
  - New C2S opcode: `GuildDirectoryRequest` (`0x5007`: `SearchQuery`, `Sort`, `Page`).
  - New S2C opcodes: `BlockedList` (`0x5019`: `Names`), `GuildDirectorySync` (`0x501A`: pagination, sorted/ranked parallel arrays of guild stats, notice, and `AppliedGuildTags`), `GuildApplicationsSync` (`0x501B`: applicant names, levels, class ids, online bytes, applied timestamps).
  - Extended packets:
    - `GuildCommand` (`0x5005`): adds `[SerializeOrder(4)] Notice`.
    - `FriendList` (`0x5013`): adds `Levels`, `ClassIds`, `LastOnlineUnixSeconds`.
    - `FriendPresence` (`0x5014`): adds `Level`, `ClassId`, `LastOnlineUnixSeconds`.
    - `GuildInfo` (`0x5015`): adds `MemberLevels`, `MemberClassIds`, `MemberLastOnlineUnixSeconds`, `CreatedUnixSeconds`, `Notice`, `LeaderboardRank`, `TotalPower`.
  - Append-only enums:
    - `GuildAction` `9..13`: `SetNotice`, `Apply`, `CancelApplication`, `AcceptApplication`, `DeclineApplication`.
    - `GuildDirectorySort`: `Rank`, `Members`, `Online`, `Newest`.
    - `SystemNoticeKind` `38..47`: `GuildNoticeUpdated`, `GuildNoticeInvalid`, `GuildApplicationSent`, `GuildApplicationCancelled`, `GuildApplicationReceived`, `GuildApplicationAccepted`, `GuildApplicationDeclined`, `GuildApplicationExists`, `GuildApplicationLimitReached`, `GuildApplicationNotFound`.
  - `SocialLimits` additions: `MaxGuildNoticeLength = 160`, `MaxGuildApplicationsPerGuild = 30`, `MaxPendingApplicationsPerPlayer = 5`, `GuildDirectoryPageSize = 20`, `MaxGuildSearchLength = 24`.

- **D2 — Deterministic BXH Guild Ranking & Search.**
  - All guilds stay in `SocialState` memory under `_state.Gate` (world-lock-free, ADR-060 D8).
  - Global BXH rank is computed deterministically across all existing guilds before filtering or pagination:
    `TotalLevels desc` (sum of all member levels, representing guild power) → `OnlineCount desc` → `MemberCount desc` → `CreatedUtc asc` → `Name` (`StringComparison.OrdinalIgnoreCase`) asc.
  - `GuildDirectoryRequest` filters case-insensitively on `Name` or `Tag`, sorts by the requested `GuildDirectorySort` (`Rank`, `Members`, `Online`, `Newest`), and returns one page (`GuildDirectoryPageSize = 20`) plus `AppliedGuildTags` for the requester.

- **D3 — Guild Join Applications & Persistence (`0031_social_hub_extensions`).**
  - SQLite and PostgreSQL migration `0031_social_hub_extensions`:
    - `characters.last_online_utc` (`INTEGER` / `BIGINT NOT NULL DEFAULT 0`, Unix ms).
    - `guilds.notice` (`TEXT NOT NULL DEFAULT ''`).
    - `guild_applications (guild_id, character_id, character_name, created_at_utc)` with composite primary key `(guild_id, character_id)` and secondary index `ix_guild_applications_character (character_id)`.
  - `SqlSocialStore` uses `LEFT JOIN characters` on `FriendsLoadSql`, `MembersLoadSql`, and `LoadGuildApplicationsAsync` so offline progression metadata loads at boot/enter without taking the world lock, while remaining null-safe when unit tests omit character rows (`Level = 1`, `ClassId = 255`, `LastOnlineUnixSeconds = 0`).
  - Joining any guild (via create, invite accept, or application accept) deletes all pending applications for that character; disbanding a guild deletes all pending applications for that guild. Accepting an application works even when the applicant is offline.
  - Leader and Officers (`GuildRank >= Officer`) may edit the guild notice (`CanEditNotice`) and accept/decline join applications (`CanManageApplications`).

- **D4 — Level-Up & Last-Online Synchronization Without World-Lock Cycles.**
  - `WorldDirectory` forwards `Level` and `ClassId` in `IPlayerPresenceObserver.OnPlayerEntered` and propagates `Presence` to each `AuthoritativeWorld`.
  - In-tick level changes (`GrantExperienceLocked`, `SetLevelLocked`, progression clamp) stage pending `(ConnectionId, CharacterId, Level)` events under the world lock and dispatch them to `IPlayerPresenceObserver.OnPlayerLevelChanged` outside the world lock in `DispatchPendingTickOutputs()`.
  - `SocialService.OnPlayerLeft` immediately records `_time.GetUtcNow().ToUnixTimeSeconds()` on guild member & cached friend metadata so offline timestamps update immediately before async character batch saves flush.

- **D5 — Synced Block List Ownership.**
  - Block lists remain in `ChatService` (`chat_moderation` table). `IChatOutboundSink.SendBlockedList` sends `BlockedList` (`0x5019`) after `LoadModerationAsync` and after every `SetBlockedAsync` mutation so client and server stay synchronized.

- **D6 — Centered 2-Column Desktop Modal.**
  - `HudModalKind.Social` renders as a centered `680×504` modal in `HudModalRenderDispatch` with dim backdrop, 4 tabs (`Friends`, `Guild`, `Invites`, `Blocked`), confirmation dialogs rendered in the top overlay pass, and Vietnamese FormC text input capture integrated into `HudUiState.IsCapturingText`, `WorldGameplayScene.OnCharacterReceived`, and `GameplayHotkeyRouter.RouteEscape`.

## Consequences

- Clients on protocol ≤ 20 cannot connect to a protocol 21 server.
- Existing offline characters begin with `last_online_utc = 0` (displayed as neutral "Offline" until their next logout/save populates it).
- All social packets remain privacy-compliant (`SocialPacketTests` pins fields and explicitly forbids location fields; `ServerTextNeutralityTests` allowlists only user-chosen names, tags, and notices).
