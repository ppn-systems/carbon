# ADR-071: Server-to-Client Mod Asset Sync, Transactional Script Hot-Reload, and Settings Mods UI

- **Date**: 2026-12-09
- **Status**: Accepted
- **Scope**: `contracts/` (`WireProtocol`, `Carbon.Contracts.Config`), `engine/Carbon.Configuration/` (`Modding`, `Modding/Assets`, `Modding/Scripting`), `server/` (`Carbon.Abstractions`, `Carbon.Infrastructure.Config`, `Carbon.Application`, `Carbon.Handlers`, `Carbon.Host`), `desktop/` (`Carbon.Desktop.Abstractions`, `Carbon.Desktop.Audio`, `Carbon.Desktop.Networking`, `Carbon.Desktop.Rendering`, `Carbon.Desktop.Hud`, `Carbon.Desktop`), `resources/localization/`

## Context

[ADR-069](ADR-069-community-modding-platform.md) established Carbon's Native-AOT 3-tier modding architecture:
1. Tier 1 (`config/*.json`) merged on the server and automatically streamed to clients via `ConfigManifest` / `ConfigDocument`.
2. Tier 2 (`assets/{art,audio,vfx,localization}`) loaded locally by the desktop client.
3. Tier 3 (`scripts/*.script.json`) executed in a sandboxed `ScriptRuntime` on the authoritative server.

However, three gaps prevented a Vanilla-Minecraft-grade multiplayer experience without forcing mods to declare `side` metadata or forcing players to manually install server mods:
1. **No Server → Client Asset Sync**: Server-installed mods with `assets/*` (custom `.cvg.json` sprites/icons, `.ogg` sound cues, `.png` VFX sheets, `.ini` localization strings) were not synced to connecting clients. Clients without the local mod installed received item/skill/NPC data from `ConfigManifest` but fell back on placeholder visuals/text.
2. **Incomplete `/reload`**: Reloading updated `GameConfigStore` (`config/*.json`), but did not atomically recompile `ScriptRuntime`, refresh dynamically registered mod slash commands (`CommandRegistry` + `CommandTreeSync`), or push updated server mod asset manifests to online clients.
3. **No In-Client Mods UI**: Players had to hand-edit `mods/mods.json` and restart the client to inspect active server/local mods, toggle local packs, reorder load priority, or reload local resource packs.

## Decision

- **D1 — Zero-Side-Declaration Automatic Separation (Vanilla Minecraft Model)**:
  - Keep `mod.json` free of mandatory `side` declarations. The mod folder structure itself partitions execution safely: `config/` and `scripts/` remain server-authoritative (or LocalHost in singleplayer), while `assets/` is presentation-only for clients.
- **D2 — Server → Client Mod Asset Sync (`0x0202`, `0x0211`, `0x0221`, WireProtocol v26)**:
  - Reserve three packets under `Carbon.Contracts.Config` (`0x0200–0x02FF` pre-world band) and bump `WireProtocol.Version` to `26`:
    - `0x0211` `ModAssetManifest` (S2C): parallel arrays of active server mods (`ModIds`, `ModNames`, `ModVersions`) and validated `assets/*` files (`Paths` encoded as `<modId>/<category>/<relativePath>`, FNV-1a `ContentHashes`, `ByteLengths`), pushed alongside `ConfigManifest` after sign-in and on hot-reload changes.
    - `0x0202` `ModAssetRequest` (C2S): requests missing/un-cached asset paths for a given `ManifestVersion`.
    - `0x0221` `ModAssetChunk` (S2C stream): 16 KiB chunks ending in a stream terminator.
  - Enforce strict validation (`ModAssetPath`) and limits (`ConfigProtocolLimits`: max `64` server mods, `512` assets, `4 MiB` per file, `32 MiB` total per server snapshot) on both server and client.
  - Client caches verified content blobs under `cache/server-packs/blobs/<hash:x16>.bin`, materializes temporary session directories `<cacheRoot>/sessions/<sessionGuid>/<modId>/assets/...`, mounts them underneath local mods (`resources/` → server-synced assets → local client mods), and deletes the temporary session directory cleanly on disconnect/world exit.
- **D3 — Transactional Full Server `/reload`**:
  - Expose `ReloadableScriptRuntime` and `CommandDispatcher.ReplaceExtensionCommands` so `GameConfigStore.Reload()` transactionally prepares both config updates and compiled mod scripts (`AddModReloadStep`) before committing.
  - Broadcast `ModAssetManifest` to authenticated clients whenever server mod metadata or `assets/*` hashes change.
- **D4 — Settings → Mods UI & Live Client Hot-Reload**:
  - Extend `mods/mods.json` (`ModToggleDocument`) with optional `loadOrder` (list of mod IDs overriding default priority while respecting dependency topology in `ModDependencySorter`).
  - Add a compact 2-column **Mods...** page in Settings (`MenuSettingsScene` and in-game `SettingsModalWidget`): Server Synced Mods (read-only) alongside Local Mods/Resource Packs (`[ON]`/`[OFF]` toggle + priority `[▲]`/`[▼]` + scroll), persisting `mods/mods.json` and hot-reloading `GameText`, `GameAudio`, `VectorArtLibrary`, and `SpriteVfxLibrary` on the main thread without restarting the client.

## Consequences

- Server admins drop mod folders or `.zip`/`.cpack` archives into server `mods/` and clients receive gameplay rules + visuals + audio + translations automatically, scoped strictly to the active server session.
- Players install personal client resource packs in client `mods/`, toggle/reorder them directly in Settings, and override server visuals/audio cleanly.
- Native AOT compatibility, zero runtime reflection/DLL loading, and strict layer boundaries remain preserved.

## Note (prompt 229)

The transactional `/reload` of D3 and the file watcher share one answer: taken, or refused with the file and the reason. A script that no longer compiles refuses the whole reload.

## Note (2026-12-26, prompt 329)

Whoever chose a pack has it. A pack is on when `mods.json` does not disable it and either its manifest leaves it on or `loadOrder` names it, so a pack that ships with `"enabled": false` loads once a player, or a server admin, has named it in the order. The file keeps its form; `ModToggleDocument.IsOn` is the one place that says it.
