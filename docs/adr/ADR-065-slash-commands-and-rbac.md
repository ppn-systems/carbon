# ADR-065: Server-Authoritative Slash Commands, Config-Driven RBAC & World Environment Sync

- **Date**: 2026-12-07
- **Status**: Accepted
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/config/`, `resources/localization/`, `tests/`
- **Amends**: [ADR-017](ADR-017-tick-queued-world-commands.md), [ADR-023](ADR-023-client-localization-and-vietnamese-font.md) (D4), [ADR-058](ADR-058-chat.md), [ADR-064](ADR-064-offline-singleplayer-and-multiplayer-server-browser.md)

## Context

Prior to this ADR, Carbon handled all slash commands (`/w`, `/n`, `/world`, `/g`, `/block`, `/friend`, `/gcreate`, `/ginvite`, `/gleave`) purely on the client via `ChatCommand.Parse` into specialized social packets. Unknown `/...` commands were rejected locally without reaching the server, dedicated hosts had no interactive `stdin` console or role-based command permission system, singleplayer worlds had no per-world cheats toggle, and online day-time/weather could not be adjusted safely without mutating the monotonic simulation tick `_currentTick`.

Both singleplayer sandbox testing and live MMO server operations require a clean, Native-AOT-safe, zero-allocation slash command pipeline with role-based access control (RBAC) that supports future game modes without database schema bloat.

## Decision

### 1. Config-Driven RBAC (`roles.json` + Single `accounts.role_id` Column)
- **Server-only config**: `resources/config/roles.json` defines named roles (`player`, `moderator`, `event_host`, `gm`, `admin`, `owner`) with numeric `priority`, optional `inherits` chains, and permission nodes supporting exact matches (`"command.tp"`), wildcard prefixes (`"command.time.*"`), and super-admin (`"*"`).
- **AOT-safe compilation**: `RoleCatalog` compiles `roles.json` using `JsonDocument` into an immutable `FrozenDictionary<string, CompiledRole>` with cycle detection and hot-reload support via `/reload`.
- **Persistence**: Migration `0030_account_roles` adds a single `role_id` column (default `'player'`) to `accounts` in both SQLite and PostgreSQL. `HostRuntimeOptions.OwnerAccounts` (`CARBON_OWNER_ACCOUNTS`) allows bootstrapping initial owners via config, and any role or ban mutation immediately evicts `CachedAccountStore`, revokes remember-me tokens (on ban), and updates active `IConnection.Level` and filtered command trees live.
- **Anti-escalation**: Players cannot grant/revoke roles equal to or higher than their own `Priority`, nor promote any role above their own priority. Only the dedicated server console (`IsConsole = true`) or higher-priority roles may modify operators.
- **Amended by [ADR-137](ADR-137-an-owner-is-never-a-stranger.md)**: one strict rank rule for every command that changes somebody's standing, listed owner accounts are created by the server at start, and a name means an account first.
- **Amended by [ADR-203](ADR-203-friends-on-the-same-network.md)**: in a local world only the owner's account has cheats and the owner's role.
- **Amended by [ADR-219](ADR-219-nalix-rbac.md)**: `Nalix.Rbac 14.4.6` replaces the hand-rolled catalog compiler, `CompiledRole`, `IRoleCatalog`, `ICommandAuthorization`, and `IConnectionPrivilegeSink` directly without wrapper adapters, and `resources/config/roles.json` uses the native `Nalix.Rbac` schema.

### 2. Singleplayer `allow_cheats` Isolation (`ADR-064`)
- Singleplayer metadata (`world.ini`, `LocalWorldEntry.AllowCheats`) stores `allow_cheats = true|false` (default `false`, configurable when creating/editing/re-creating a world in `SingleplayerWorldScene`).
- `LocalWorld` forwards `CARBON_SINGLEPLAYER_ALLOW_CHEATS=1` to the loopback sidecar only when `allow_cheats` is enabled. The launch keeps nothing of this flag unless it is a singleplayer world (`ServerLaunch.Singleplayer`).
- On sign-in in singleplayer mode, the `"local"` session receives `roles.SingleplayerCheatsRole` (`"owner"`) when `AllowCheats` is enabled, or `roles.DefaultRole` (`"player"`) when disabled.

### 3. Wire Protocol (`WireProtocol.Version = 20`)
- **`SocialOpCode` (`contracts/Carbon.Contracts.Social`)**:
  - `CommandExecute = 0x5006` (C2S): sends trimmed slash command text (up to `ChatLimits.MaxCommandLength = 256`). Client-local chat/social commands (`/w`, `/n`, `/world`, `/g`, `/block`, `/unblock`, `/friend`, `/unfriend`, `/gcreate`, `/ginvite`, `/gleave`) remain client-parsed for diamond-fee pre-checks and immediate tab switching; `/world` remains the World chat alias so zone transfers use `/zone` (alias `/warp`).
  - `CommandTreeSync = 0x5017` (S2C): non-prose command specs (`"name|aliases|syntax"`) filtered to the caller's current RBAC permissions, sent on sign-in, role changes, and `/reload`. Allows `ServerTextNeutralityTests` allowlist for `CommandTreeSync.Entries`.
  - `CommandFeedback = 0x5018` (S2C): language-neutral `CommandFeedbackCode` + `bool IsError` + `string[] Args` + `ServerTick` (amends ADR-023 D4 non-prose `Args` allowlist on `CommandFeedback.Args`). Client formats all localized prose in EN/VI via `[command]` localization keys.
- **`MapOpCode` (`contracts/Carbon.Contracts.Maps`)**:
  - `WorldEnvironmentSync = 0x1135` (S2C): replicates server-authoritative `TimeOffsetTicks`, `IsTimeFrozen`, `FrozenHour`, `WeatherKind` (`Clear`, `Rain`, `Thunder`), `RainIntensity`, and `ServerTick` without mutating the monotonic simulation tick `_currentTick`.

### 4. Thread-Safety, Zero-Allocation & Dedicated Console
- **3-tier execution**:
  - Tier 1 (off world lock): `/help`, `/list`, `/say`, `/seed`, `/mute`, `/unmute`, `/kick`, `/ban`, `/unban`, `/role`, `/op`, `/deop`, `/reload`, `/save` (serialized via `SemaphoreSlim`), `/stop`, `/time query`, and deterministic `/locate` scans after snapshotting tile coordinates.
  - Tier 2 (tick-queued `ConcurrentQueue<AdminWorldAction>` on `AuthoritativeWorld`): drained once per tick only when `!IsEmpty` (literally zero overhead on normal 30 Hz ticks), handling `/tp`, `/spawn`, `/pos`, `/give`, `/clear`, `/gold`, `/diamond`, `/repair`, `/enchant`, `/summon` (capped at 20), `/kill`, `/heal`, `/feed`, `/effect`, `/xp`, `/level`, `/god`, `/time set|add|freeze`, and `/weather`. All packets stage into `_outbound.Pending` and dispatch via pooled `PacketFactory<T>.Acquire()`.
  - Tier 3 (cross-world `WorldDirectory` coordinator): `/zone` and cross-world `/tp`, using atomic single-lock transfers and `WorldZoneTransfer` + `WorldEnvironmentSync`.
- **Dedicated server console**: When the launch is no singleplayer world, a non-blocking `Console.In` loop dispatches console commands as `Owner` without competing with singleplayer's `ParentProcessWatchdog`.

### 5. Client Chat UX (Minecraft Brigadier-Style)
- Pressing `/` in-world (`WorldGameplayScene.OnCharacterReceived`) opens chat pre-filled with `/`.
- `Up`/`Down` navigate a 50-entry command/chat history buffer when autocomplete is closed, or navigate suggestions when open.
- `Tab`/`Shift+Tab` and clickable suggestions drive `ChatAutocompleteOverlay`, showing live syntax/argument hints and filtered completions from `CommandTreeSync` + online player names + synced item codes (`SyncedItemCatalog`) + world/biome/weather literals.
- Long-distance `/tp` snaps camera visual smoothing immediately when drift exceeds 2 tiles.
