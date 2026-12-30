# 367 — Slim AuthoritativeWorld lifecycle, transfer, cave portal and debug duties

> **Type:** refactor
> **Scope:** `server/world`
> **Depends on:** none (runs alongside open PRs `#834` / `359` and `#827` / `358`, which also touch `server/Carbon.Application/World/Hosting/Composition/*Parts.cs` and `WorldFeatures.cs`; merge `origin/master` before opening the PR)
> **Declared paths:**
> - `server/Carbon.Application/World/AuthoritativeWorld.cs`
> - `server/Carbon.Application/World/Admin/DebugSpawnResolver.cs`
> - `server/Carbon.Application/World/Caverns/*.cs`
> - `server/Carbon.Application/World/Hosting/*.cs`
> - `server/Carbon.Application/World/Hosting/Composition/*.cs`
> - `server/Carbon.Application/World/Persistence/*.cs`
> - `tests/server/Carbon.Host.Tests/*Tests.cs`

## Context

`AuthoritativeWorld` already delegates tick execution to `WorldTickOrder` (`ADR-111`, `ADR-130`), yet it still implements five multi-step lifecycle and coordination duties inline: store hydration (`InitializeFromStoreAsync`, `ADR-039`, `ADR-053`, `ADR-096`, `ADR-119`), cross-world transfer persistence (`FlushTransferredPlayerAsync`, `ADR-050`, `ADR-077`), cave portal lookup and reach (`TryResolveCavePortalAt`, `TryFindNearestCaveSite`, `IsNearPortalTile`), host-shutdown pending-command draining (`FailPendingCommands`, `ADR-017`), and developer debug override and furnace staging (`ApplyDebugOverrides`, `PlaceDebugFurnaceLocked`, `ADR-050`, `ADR-053`).

## Findings

- Verified: `AuthoritativeWorld.InitializeFromStoreAsync` (both overloads) reads `TraderSales` and `FarmFields.Import` outside `_gate`, then under `_gate` imports trader sales, deserializes matching `ChunkDeltaRecord` rows (dropping `FormatException` rows with a warning per `ADR-039` D4 / `ADR-119`, warning on `LeftOutStructureCount > 0`, and counting generator-version mismatches), primes spawn chunks (`StreamChunkRadius`, eviction radius `8`) and `WorldPopulation.PopulateAround`, runs `RaidRecovery.CancelSavedLocked` (`ADR-096` D8), imports farm plots, rebuilds furnaces and chest contents, closes auto-opened doorways, and restores sprinklers.
- Verified: `AuthoritativeWorld.FlushTransferredPlayerAsync` records `OwedCharacters.HoldTransfer` under `_gate` before the first `await`, then flushes `HuntFlush`, `RiftProgressSaves` (when present), `WorldSaveService.SaveTransferredAsync`, `BountyProgressBook.Writer` (when present), and `CodexSaver.FlushCharacterDirtyAsync`.
- Verified: `AuthoritativeWorld.TryResolveCavePortalAt`, `TryFindNearestCaveSite` (`maxCellRadius: 8`), and `IsNearPortalTile` (`InteractionReach.Of(StructureKind.CaveEntrance)` under `_gate`) resolve cave sites and reach over `Generator.Caves`, `PlayerRegistry`, `ChunkWorld2D.Hand`, and `WorldSimulation.Entities`.
- Verified: `AuthoritativeWorld.FailPendingCommands` drains and closes pending queues and commits in order across `WorldCommandQueue`, `TradeService`, `FurnaceService`, `ChestService`, locked `GuildVault`/`Auction`/`Mail` commits, `PlayerTradeService`, `DuelService`, `WarfieldService.War?.Inbox`, locked `TreasurePrize.CloseLocked`/`DuelService.CancelAllLocked`/`LingerService.CloseLocked`, `LuckyWheelQueue`, `TowerKeeperService`, `WorldChatService.FailNearbyLookups`, and `WorldAdminService.FailPending`.
- Verified: `AuthoritativeWorld.ApplyDebugOverrides` and `PlaceDebugFurnaceLocked` resolve debug spawn tiles (`DebugSpawnResolver.Resolve` for `ProceduralWorldGenerator` or explicit `SpawnTile` for hand-crafted worlds), populate `DebugArrival`, wind `WorldTickClock` for `StartHour`, stage `PropDebugScenes`, place and rebuild a loaded burning furnace two tiles east of spawn (`copper_ore` x12, `coal` x3, `copper_ingot` x2) when `UseFurnace` is set, stage `FarmFields.Debug`, `DebugMeeting`, and `SeasonSwitch`, and return the boot summary line.
- Verified: `WorldCompositionTests` enforces zero `AuthoritativeWorld` partial files, zero `AuthoritativeWorld` interfaces, zero `this` hand-offs from composition, `WorldLateCycles` at most `5`, `WorldClasses_ShouldNotHoldTheWorld`, and `FinishedParts_ShouldBeNamedOnlyByTheComposition` (only `s_compositionReaders` may reference `WorldFeatures` or types in `Hosting/Composition`). Existing callers across `server/` and `tests/` call `InitializeFromStoreAsync`, `FlushTransferredPlayerAsync`, `TryResolveCavePortalAt`, `TryFindNearestCaveSite`, `IsNearPortalTile`, `FailPendingCommands`, `ApplyDebugOverrides`, and `DebugSpawnPosition` directly on `AuthoritativeWorld`.
- Suspected: none.

## Tasks

1. Extract each of the five duties (store hydration, transferred-player persistence flush, cave portal lookup and reach, pending-command shutdown drain, and debug override / debug furnace staging) into focused single-responsibility collaborator classes under `server/Carbon.Application/World/{Persistence,Caverns,Hosting}/`, composed in `server/Carbon.Application/World/Hosting/Composition/` and exposed on `WorldFeatures`, leaving `AuthoritativeWorld`'s existing entry methods and `DebugSpawnPosition` as thin delegating members with identical signatures, locking, logging, ordering, and return values.
2. Add focused tests in `tests/server/Carbon.Host.Tests/` covering the extracted collaborators (including debug furnace staging with `UseFurnace = true` burning from the first tick, cave portal resolution and reach, transferred-player `OwedCharacters` hold before store awaits, shutdown draining, and store hydration recovery) that fail if a delegation or step in the collaborator is broken.

## Constraints

- Follow `ADR-111` and `ADR-130`: no `partial class AuthoritativeWorld`, no collaborator holding `AuthoritativeWorld` / `WorldDirectory` / `WorldSet`, no new `Late<T>` cycle, and no collaborator outside `s_compositionReaders` naming `WorldFeatures` or any `Hosting/Composition` type (`WorldCompositionTests` is outside `Declared paths` and must pass unchanged).
- Every production file declares exactly one top-level type matching its filename, with namespace matching its folder, no `Manager`/`Helper`/`Util`/`Utils` suffixes, no static mutable state, and every `Task`/`ValueTask`-returning method ending in `Async` (`NamingConventionTests`, `CodeHygieneTests`).
- Plausible wrong result: moving or renaming `AuthoritativeWorld`'s public/internal entry methods (`InitializeFromStoreAsync`, `FlushTransferredPlayerAsync`, `TryResolveCavePortalAt`, `TryFindNearestCaveSite`, `IsNearPortalTile`, `FailPendingCommands`, `ApplyDebugOverrides`) would break callers across `server/` and `tests/` and violate `ADR-039`'s living reference; keep those entry methods on `AuthoritativeWorld` as thin forwarders.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Store hydration, transferred-player persistence flush, cave portal resolution/reach, pending-command shutdown drain, and debug override/furnace staging each reside in their own composed collaborator class, and `AuthoritativeWorld` delegates `InitializeFromStoreAsync` (both overloads), `FlushTransferredPlayerAsync`, `TryResolveCavePortalAt`, `TryFindNearestCaveSite`, `IsNearPortalTile`, `FailPendingCommands`, and `ApplyDebugOverrides` to them without inline business logic or `PlaceDebugFurnaceLocked` remaining on `AuthoritativeWorld`.
- [ ] `ApplyDebugOverrides` with `UseFurnace = true` still places a burning `StructureKind.Furnace` two tiles east of the resolved spawn loaded with `12` `copper_ore`, `3` `coal`, and `2` `copper_ingot` and returns the formatted summary string.
- [ ] New tests in `tests/server/Carbon.Host.Tests/` covering the extracted duties pass and fail when their corresponding collaborator call is reverted.
- [ ] `WorldCompositionTests`, `NamingConventionTests`, and `CodeHygieneTests` pass without loosening any guard or allowlist, and every Verification command completes with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Changing `Carbon.Host` (`server/Carbon.Host/**`), `WorldDirectory`, `WorldTransfers`, `WorldLoader`, `WorldShutdown`, wire contracts, persistence schemas, or architecture test allowlists.
