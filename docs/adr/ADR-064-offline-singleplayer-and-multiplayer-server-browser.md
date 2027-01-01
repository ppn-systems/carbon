# ADR-064: Offline Singleplayer & Multiplayer Server Browser

- **Date**: 2026-12-07
- **Status**: Accepted
- **Scope**: `server/`, `desktop/`, `resources/localization/`, `docs/art/menu-ui.md`, `tests/`
- **Amended by**: [ADR-199](ADR-199-a-pause-that-pauses.md), which takes up the deferred pause; [ADR-203](ADR-203-friends-on-the-same-network.md), which lets the local network in and corrects that the host listens on every interface; [ADR-221](ADR-221-the-app-apart-from-the-machine.md), which also lets a machine without processes of its own run the server inside the app
- **Amends**: [ADR-037](ADR-037-login-flow-and-remember-me-tokens.md)

## Context

Previously, Carbon launched directly into `StartScene` framed strictly around an online account (`Continue`/`Log out`/`Server` or `Login`/`Register`/`Server`), which assumed an external dedicated server was already running and provided no offline singleplayer world management, no player-editable server list, and no title-screen Settings entry.

Players expect a familiar sandbox-RPG entry experience modeled on Minecraft Java Edition's title-screen hierarchy: **Singleplayer** (offline worlds saved locally, playable immediately without creating an online account or running a separate server terminal), **Multiplayer** (browse, add, edit, remove, and directly connect to servers with per-server remembered sign-in tokens), **Options** (shared settings accessible before entering a world), **Language** switcher, and **Quit Game**.

At the same time, Carbon's strict architecture boundaries (`LayerDependencyTests`) forbid `desktop/` from referencing `server/` or server persistence/hosting dependencies (`Microsoft.Data.Sqlite`, `Nalix.Hosting`, `Nalix.Network`), and `TreatWarningsAsErrors` / zero-allocation hot-path rules must hold without duplicating the authoritative simulation, terrain generator, combat, AI, persistence, or config systems inside the client.

## Decision

### 1. Option A — Integrated Local Server (`Carbon.Host` Sidecar over Loopback)

When the player launches a local world in **Singleplayer**, `Carbon.Desktop` spawns `Carbon.Host` as an unwindowed child process (`--singleplayer --parent-pid <pid>`) bound strictly to `127.0.0.1` over dynamically chosen free ephemeral ports (`CARBON_TCP_PORT`, `CARBON_UDP_PORT`), with WebSocket (`CARBON_WS_PORT=0`) and config hot-reload (`CARBON_CONFIG_HOT_RELOAD=0`) disabled. The client communicates with this local host through the existing `IWorldSession` / `Nalix` network stack with **zero wire-protocol changes** (`WireProtocol.Version` and all packet opcodes remain unchanged).

In-process hosting (Option B, embedding `Carbon.Application` inside `Carbon.Desktop`) is explicitly deferred because it would breach `desktop/ -> server/` layer boundaries and bypass `Carbon.Host`'s transport/dispatcher pipeline.

### 2. Singleplayer Security & Identity Isolation

- **Loopback-only gate**: When the launch is a singleplayer world (`ServerLaunch.Singleplayer`), `IdentityHandlers` rejects any connection whose remote IP address is not `IPAddress.IsLoopback` (`127.0.0.1` / `::1`) before processing authentication packets.
- **Per-launch ephemeral secret**: Before spawning `Carbon.Host`, `LocalWorld` generates a cryptographically random 32-byte hex secret (`CARBON_SINGLEPLAYER_SECRET`, held only in process memory and environment — never written to disk). `Carbon.Host` refuses to start in `--singleplayer` without a valid secret.
- **Auto-provisioned local account**: In singleplayer mode, `AuthService` accepts only `LoginAsync("local", secret)` verified via constant-time `SHA256` + `CryptographicOperations.FixedTimeEquals`, automatically creating the `"local"` account inside the world's SQLite database on first boot. Public registration (`RegisterAsync`) and remember-token sign-in (`SignInWithTokenAsync`) are rejected in singleplayer mode.

### 3. Lifecycle & Orphan Prevention

- `ParentProcessWatchdog` inside `Carbon.Host` monitors both parent process liveness (`--parent-pid <pid>`) and `stdin` EOF (`Console.IsInputRedirected`).
- When the player leaves the world (`ReturnToTitleAsync` / `CharacterSelectScene` Back) or `Carbon.Desktop` exits/crashes, closing stdin triggers `CancellationTokenSource.Cancel()`, letting `HostLifetime.RunAsync` stop the world tick loop cleanly and flush SQLite before exit. `LocalWorld.StopAsync()` falls back to killing the process tree only if graceful shutdown exceeds its timeout.

### 4. Local World & User Server Persistence

- **Local worlds**: `FileLocalWorldStore` manages worlds under `%LOCALAPPDATA%/Carbon/worlds/<slug>/` (override `CARBON_WORLDS_DIR`). Each world directory contains `world.ini` (`name`, `seed`, `created_utc`, `last_played_utc`, `generator_version`, read/written via `IniDocument`-compatible INI for Native AOT parity) and `world.db` (`CARBON_DB_CONNECTION`).
- **User multiplayer servers**: `FileUserServerStore` persists player-added/edited servers in `%LOCALAPPDATA%/Carbon/user_servers.ini` (override `CARBON_USER_SERVERS_FILE`), merged alongside shipped servers from `resources/client/servers.ini` in `ServerDirectory`.
- **Per-server remembered tokens**: `FileRememberedAccountStore` stores tokens keyed per `(host, port)` section in `account.ini` (preserving read compatibility with legacy single-`[account]` files) so switching between multiplayer servers keeps each server's remembered sign-in token separate.

### 5. Spacious Full-Screen Menu Hierarchy & Singleplayer HUD Gating

- **`BootSplashScene`**: Brief full-screen startup screen with smooth progress bar transitioning into the Title Screen (skipped automatically for `CARBON_AUTO_LOGIN` and `CARBON_CAPTURE_SCENE`).
- **`StartScene` (Frameless Title Screen)**: Floating wide controls directly over the edge-to-edge living `MenuBackdrop`: `Singleplayer`, `Multiplayer`, bottom utility row Globe icon (`LanguageScene`) + `Options...` (`MenuSettingsScene`) + `Quit`, plus version/copyright corners.
- **`SingleplayerWorldScene` (Full-Width 3-Band Select World)**: Top search bar, full-width dark middle band with procedural world-seed emblems (`Seed`, last played, world id) and scrollbar, plus spacious bottom rows (`Play Selected World` / `Create New World`; `Edit` / `Delete` / `Re-Create` / `Back`).
- **`ServerSelectScene` (Full-Width 3-Band Play Multiplayer)**: Full-width middle band of shipped + user servers with online/latency signal bars, double-click join, and two spacious bottom rows (`Join Server` / `Direct Connection` / `Add Server`; `Edit` / `Delete` / `Refresh` / `Back`), leading to `LoginScene` (per-server `Continue as <name>` / `Log out` / `Login` / `Register`).
- **`LanguageScene` & `MenuSettingsScene` (Full-Width Options Hub)**: Dedicated `LanguageScene` with search + live locale switching; spacious 2-column `MenuSettingsScene` Options hub (`Zoom`, `Graphics`, `Display & Interface...`, `Music & Sounds...`, `Controls...`, `Language...`, `UI Scale`, `Pixel Art`).
- **Singleplayer HUD scope**: `HudUiState.IsSingleplayer` hides multiplayer-only HUD interactions (Friends/Guilds Social panel and Player-to-Player Trade prompts) while keeping all world systems (NPC traders, crafting, repair, furnace, map, inventory, combat) active.
- **v2 deferral**: Pausing the authoritative simulation tick while `Esc` is open in singleplayer is deferred to a follow-up ADR so v1 requires zero wire-protocol changes.

## Consequences

- Players can create unlimited offline worlds and play immediately with no external server setup or account creation, while multiplayer remains a full-featured server browser with saved servers and per-server quick-continue.
- Authoritative combat, AI, chunk persistence, and anti-corruption guarantees stay 100% shared via `Carbon.Host`, with zero `desktop/ -> server/` coupling.
- Adding or publishing desktop builds packages `Carbon.Host` alongside `Carbon.Desktop` (or resolves it automatically from build artifacts during local development).
