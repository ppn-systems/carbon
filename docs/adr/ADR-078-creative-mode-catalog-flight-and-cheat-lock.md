# ADR-078: Creative Mode, Minecraft-Style Item Catalog, Flight/No-Clip & Cheat-Lock Security

- **Status**: Accepted
- **Date**: 2026-12-13
- **Deciders**: Carbon Core Architecture

## Context

Players and builders testing worlds, structures, combat gear, and underground caverns need a full **Creative Mode** comparable to Minecraft: instant free access to all synced items (`360+` entries in `items.json`), free instant construction via `[B]`, invulnerability, infinite stamina/mana/needs, zero tool wear, one-hit zero-drop world breaking, monster aggro immunity, and unobstructed flight/no-clip traversal.

At the same time, Carbon supports both **offline Singleplayer** (`world.ini`, `world.db`) and **authoritative Multiplayer** servers:
1. A Singleplayer world created in **Survival** without cheats (`allow_cheats = false`) MUST lock the player to Survival and prevent switching to Creative Mode via UI, sidecar stdin, or `/gamemode`.
2. A Multiplayer server MUST enforce RBAC (`command.gamemode`) so ordinary players can never spoof Creative item spawn or flight packets.
3. Per pre-release protocol rules (`ADR-073`), `WireProtocol.Version` and `ProceduralWorldGenerator.GeneratorVersion` remain `1`, with zero database schema migrations or cleanup cruft.

## Decision

### 1. Domain State, Persistence & Wire Sync
- Add `GameMode : byte { Survival = 0, Creative = 1 }` in `Carbon.Contracts.Common`.
- Persist runtime Creative state and flight state using two new flags in `CharacterTraits` (`characters.character_flags`):
  - `CharacterTraits.CreativeMode = 1UL << 5`
  - `CharacterTraits.CreativeFlying = 1UL << 6`
- `CharacterTraits` is already replicated in `CharacterEnterWorld.Traits` and `PlayerStatsSync.Traits`, requiring **zero new S2C sync packets** and **zero DB migrations**.
- Persist per-world Singleplayer default mode in `<worldDir>/world.ini` via `default_game_mode = survival|creative` (`LocalWorldEntry.DefaultGameMode`).

### 2. Cheat-Lock & RBAC Security Invariants
- Add `CommandPermissions.GameMode = "command.gamemode"` (granted to `gm`, `admin`, and `owner` in `resources/config/roles.json`, and to `local` in Singleplayer only when `AllowCheats` is active).
- **Singleplayer Cheat-Lock**:
  - When `SingleplayerAllowCheats` is `false`, `PlayerEntryService` / `AuthoritativeWorld` forces entering characters to `SingleplayerDefaultGameMode` (`Survival` on Survival worlds, `Creative` on Creative worlds), strips unauthorized flags, and rejects `GAMEMODE 0|1` sidecar commands and `/gamemode` slash commands.
  - Toggling `AllowCheats` OFF (`CHEATS 0`) immediately reverts active Singleplayer sessions back to `SingleplayerDefaultGameMode`.
- **Multiplayer RBAC Guard**:
  - On world entry, if the session's resolved role lacks `command.gamemode`, `CreativeMode` and `CreativeFlying` are stripped.
  - On live `/deop` or `/role` demotion removing `command.gamemode`, any active player in Creative Mode is reverted to `Survival`.

### 3. Dedicated C2S Packets
- **`ItemOpCode.CreativeSpawnItem` (`0x400D`)**: Carries `(ushort ItemId, ushort Quantity, ushort TargetSlot, CreativeInventoryOp Operation)` (`AddToBag = 0`, `SetSlot = 1`, `ClearBackpack = 2`). Server rejects with `OpStatus.Forbidden` unless `state.IsCreative`, respects `IsBagFrozen` during P2P trade, bypasses `RequiredLevel`, and never drops overflow on the ground.
- **`EntityOpCode.CreativeFlightRequest` (`0x1208`)**: Carries `(bool IsFlying)`. Server rejects with `OpStatus.Forbidden` unless `state.IsCreative`.

### 4. Engine Physics, AI Immunity & Gameplay Rules
- **No-Clip Flight**: Add `CreativeModeComponent(bool IsFlying)` (`Carbon.Simulation`) and `CreativeColliders` (`Mask = 0U` no-clip collider + `FlightSpeedMultiplier = 1.45f`, `FlightSprintMultiplier = 1.85f`, `FlightVisualHeight = 14f`). Both `MovementSystem.StepSingle`, `SimulationCommandQueue.ApplyMoveInput`, and `PredictionReconciler.Reconcile` skip static obstacle collision and terrain speed multipliers when `collider.Mask == 0U`, keeping client prediction locked to server authority.
- **Total Monster Aggro Immunity**: `AiTargetSelector.IsValidLivingTarget` and `ThreatTable.SelectHighestThreatTarget` exclude any entity with `CreativeModeComponent`, so monsters ignore Creative players completely even if struck.
- **1-Hit Zero-Drop Breaking & Free Instant Build**: `PropHarvestService` destroys props, mature trees (without leaving stumps), and structures in one hit with zero drops and zero XP when `state.IsCreative`. `ConstructionService` places and completes structures immediately (`toolTier = byte.MaxValue`, `InfiniteCreativeMaterialSource`) and deconstructs in one click with zero drops.

### 5. Desktop UX (`[E]` Minecraft Tabbed 9×5 Catalog & Double-Tap `Space` Flight)
- **Minecraft-Style Tabbed Creative Inventory**: When `IsLocalPlayerCreative` is true and `[E]` is pressed, `InventoryModalWidget` renders a centered 9-column Creative window (`644×504` unscaled, fitting `1280×720` at `scale = 1.0` and scaling down cleanly on smaller viewports) with **8 protruding top icon tabs** (6 category tabs on the left, Search/All and 42-slot `SurvivalInventory` on the right), a `9 × 5` scrollable catalog grid aligned column-for-column above the `1 × 9` Hotbar, a draggable right scrollbar, and a `56 × 56` red Destroy-Item slot beside Hotbar slot 9. Clicking the `SurvivalInventory` tab switches the interior to the full Paper-Doll/Armor/3×9 Backpack/Hotbar view while keeping the protruding tabs and Destroy-Item slot active.
- **Double-Tap `Space`**: Toggles Creative Flight / No-Clip via `CreativeFlightRequest` (`<= 0.32s` tap window).
- **Middle-Click Pick Block**: Clones targeted structures or props into the active hotbar slot or selects the structure in `[B]` Build Palette.

## Consequences
- Zero `WireProtocol.Version` or `GeneratorVersion` bumps.
- Zero per-tick heap allocations (`CreativeModeComponent` is an unmanaged struct; `CreativeCatalogState` caches filtered lists).
- Full parity between Singleplayer cheat-lock UI, sidecar stdin control, and server-authoritative enforcement.
