# ADR-014: Server-Authoritative Gameplay Config with Hash-Based Sync

- **Date**: 2026-11-26
- **Status**: Accepted
- **Scope**: `resources/config/`, `contracts/Carbon.Contracts.Config`, `engine/Carbon.Configuration`, `server/Carbon.Infrastructure.Config`, `tests/`

## Context

Gameplay tables (`items`, `monsters`, `loot`, `recipes`, `needs`, `structures`, `economy`) must live in one server-authoritative location and sync to clients by hash on mismatch so `desktop/` and `wasm/` never hardcode or bundle gameplay config.

## Decision

- **D1 — One Strict JSON per Domain:** Config lives in `resources/config/<name>.json` (`ConfigDocumentName` matching `[a-z0-9_-]{1,64}`), with no comments, trailing commas, or duplicate keys.
- **D2 — Canonical Server Snapshot:** Server loads and validates all files at startup (fail-fast), canonicalizes JSON, and builds an immutable manifest + `ConfigCatalog`.
- **D3 — Content Hash:** 64-bit FNV-1a (`Fnv1a64` via `ConfigContentHash.Compute`) over canonical UTF-8 bytes detects staleness and corruption.
- **D5 — Server Rejects Bad Requests:** Invalid, duplicate, unknown, or stale `ConfigRequest`s are rejected without sending data (stale manifests trigger resending the current manifest).
- **D6 — Client Hash Verification:** `ConfigSyncClient` checks metadata and contiguous offsets, accepts finished documents only on FNV-1a match (re-requesting up to 3 times before fault), and re-hashes `FileSystemConfigCacheStorage` reads on every load.
- **D7 / D9 — Host & Hot Reload:** Reads `CARBON_CONFIG_DIR` (fallback: local `config/` or `resources/config`). `ConfigHotReloadWatcher` debounces `*.json` edits by 500 ms (`CARBON_CONFIG_HOT_RELOAD=0` disables). `IdentityHandlers` sends manifest post-auth; `ConfigManifestBroadcaster` pushes reloads; `MultiplayerSession` blocks `EnterWorldAsync` until synced (15 s timeout).
- **D8 / D11 — Client Reads Synced Config Only:** Clients read via `IGameConfigSource` / `ConfigCatalog` (`SyncedItemCatalog` + `ItemRules`); no config is bundled in `desktop/` or `wasm/`.
- **D10 — Server-Only Documents:** `economy`, `loot`, and `spawning` are omitted from the manifest and rejected if requested.
- **D12 — Two-Phase Hot Reload:** Reload steps prepare from candidate snapshot without mutating live state (aborting on `InvalidDataException`), then commit under world lock (`AuthoritativeWorld.ApplyGameData`) before raising `ManifestChanged`. `structures`, `monsters`, and `spawning` require restart.

## Wire & Config

| Opcode | Packet | Notes |
| :--- | :--- | :--- |
| `0x0210` | `ConfigManifest` (S2C) | `ManifestVersion` + parallel `Names`, `ContentHashes`, `ByteLengths`, `Versions` |
| `0x0201` | `ConfigRequest` (C2S) | `ManifestVersion` + mismatched/missing `Names` |
| `0x0220` | `ConfigDocument` (S2C stream) | `Name`, `ContentHash`, `Version`, `TotalLength`, `Offset`, <= 16 KiB `Payload` + terminator |

- **Limits (`ConfigProtocolLimits`):** Max 64 documents, 64-character names, 4 MiB per document.
- **Client Cache Override:** `DesktopOptions.ConfigCacheDirectory` (`CARBON_CONFIG_CACHE`); writes use unique temp files.

## Note (prompt 229)

- A reload never throws: it answers taken, or refused with the file and the reason, and a refusal changes nothing. A failure while the prepared parts are swapped in is a fault of the program: it is logged with its stack and the server goes on.
- A `null` where a value is required, a list entry included, is refused at start and at a reload.
- Every document has a reload step or needs a restart. `worlds`, `achievements` and `chat` joined D12's restart list; `village_buildings` is refused with "needs a new build"; `roles` is a reload step and no mod overlays it.
