// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading.Tasks;
using System;
using Carbon.Abstractions.World;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps.S2C;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Networking;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Microsoft.Extensions.Logging;
using Carbon.Abstractions.World.Sinks;
using Carbon.Items.Catalog.Tools;
using Carbon.Maps.Props.Growth;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitHarvestPropAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.HarvestProp, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlaceStructureAsync(ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North) =>
        _commands.SubmitAsync(WorldCommandKind.PlaceStructure, connectionId, tileX, tileY, structureType, rotation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlaceStructureBatchAsync(ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        return _commands.SubmitStructureBatchAsync(WorldCommandKind.PlaceStructureBatch, connectionId, structureType, rotation, tiles);
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDemolishStructureAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.DemolishStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairStructureAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.RepairStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitUninstallStructureAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.UninstallStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitToggleDoorAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.ToggleDoor, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitToggleNoRoofAsync(ulong connectionId, int tileX, int tileY, bool noRoof) =>
        _commands.SubmitTileFlagAsync(WorldCommandKind.ToggleNoRoof, connectionId, tileX, tileY, noRoof);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(ulong connectionId, string targetCharacterName, bool allow)
    {
        ArgumentNullException.ThrowIfNull(targetCharacterName);
        return _commands.SubmitPayloadFlagAsync(WorldCommandKind.UpdateBuildPermission, connectionId, targetCharacterName, allow);
    }

    /// <inheritdoc/>
    public void FailPendingCommands()
    {
        _commands.FailAll(OpStatus.Conflict);
        _trade.FailPendingCommands();
        _furnaces.FailPendingCommands();
        _chests.FailPendingCommands();
        lock (_gate)
        {
            _guildVault.CloseLocked();
            _auction.CloseLocked();
            _mail.CloseLocked();
        }

        _playerTrade.FailPendingCommands();
        _duels.FailPendingCommands();
        lock (_gate)
        {
            // No more ticks: end duels so the final flush saves restored players.
            _duels.CancelAllLocked();
        }

        this.FailPendingLuckyWheelSpins();
        this.FailPendingTowerPayments();
        this.FailNearbyLookups();
        this.FailPendingAdminActions();
    }

    /// <summary>
    /// Harvests or damages the natural prop on the tile. Runs synchronously; packet handlers go through
    /// <see cref="SubmitHarvestPropAsync"/> so it executes inside the tick (ADR-017).
    /// </summary>
    public WorldMutationOutcome TryHarvestProp(ulong connectionId, int tileX, int tileY)
    {
        if (this.IsBuildingForbidden)
        {
            return new WorldMutationOutcome(OpStatus.Forbidden, 0);
        }

        OpStatus outcomeStatus = OpStatus.Ok;
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[StackRecipientCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[StackSlotCap]);
        uint revision;
        float durability;
        bool isDestroyed = false;
        TreeGrowthStage stage;
        bool dispatchImmediate = false;

        try
        {
            lock (_gate)
            {
                // The "harvest nearby" key deliberately reaches the interact range (the client searches +/-2 tiles).
                // Audit SA-8: that reach is 4 tiles, so it must not reach through a wall. A tool swing on the tick path needs
                // no such check: its 52 px reach cannot span a solid tile and the player's body.
                if (!this.TryResolveAlivePlayerInTileSightLocked(connectionId, tileX, tileY, out PlayerState? state, out WorldMutationOutcome failure))
                {
                    return failure;
                }

                if (this.IsRidingLocked(state))
                {
                    return new WorldMutationOutcome(OpStatus.Forbidden, 0); // ADR-105 D3
                }

                // Shares the attack cooldown with the tick-path tool swing, so the packet path cannot strike faster
                // than a normal swing (previously only the global per-connection packet limit applied).
                if (!state.IsCreative &&
                    (!this.IsCooldownReadyLocked(state.Entity, AttackAbilityId) ||
                     !this.IsCooldownReadyLocked(state.Entity, PlayerActionService.ActionLockAbilityId)))
                {
                    return new WorldMutationOutcome(OpStatus.RateLimited, 0);
                }

                if (!_chunkWorld.TryGetPropAt(tileX, tileY, out MapProp existing) ||
                    existing.Type == MapPropKind.None ||
                    existing.Destructibility.IsDestroyed)
                {
                    return new WorldMutationOutcome(OpStatus.NotFound, 0);
                }

                if (!existing.Destructibility.IsDestructible)
                {
                    return new WorldMutationOutcome(OpStatus.Forbidden, 0);
                }

                ItemSlot activeSlot = ToolUsagePolicy.GetWieldable(
                    _itemRules,
                    state.Session.SelectedHotbarSlot < state.Inventory.Capacity
                        ? state.Inventory.GetSlot(state.Session.SelectedHotbarSlot)
                        : ItemSlot.Empty,
                    ushort.MaxValue);

                // ADR-033: the harvest key swings the held tool, so it pays the same stamina as a tick-path swing.
                if (!state.IsCreative && !_stamina.TrySpend(state, _stamina.GetSwingCost(state, _itemRules, in activeSlot)))
                {
                    return new WorldMutationOutcome(OpStatus.RateLimited, 0);
                }

                this.StartCooldownLocked(state.Entity, AttackAbilityId, _needs.ScaleAttackCooldown(state.Entity, PlayerActionService.GetAttackCooldownTicks(this.TickRate, state.Stats.AttackSpeedMultiplier)));

                _mutationSlotScratch.Clear();
                PropStrikeOutcome strike = _props.Strike(state, tileX, tileY, in existing, in activeSlot, replicateToolWear: false, out ItemSlot? toolWear);
                if (toolWear.HasValue)
                {
                    _mutationSlotScratch.Add((state.Session.SelectedHotbarSlot, toolWear.Value));
                }

                revision = strike.Revision;
                durability = strike.Prop.Destructibility.CurrentDurability;
                stage = strike.Prop.GrowthStage;
                isDestroyed = strike.Damaged && strike.Prop.Destructibility.IsDestroyed;
                outcomeStatus = strike.Damaged ? OpStatus.Ok : OpStatus.Forbidden;

                if (_isTickDraining)
                {
                    (int offset, int count) = this.AppendTileRecipientsLocked(tileX, tileY);
                    if (count > 0)
                    {
                        _outbound.Pending.PropChanges.Add(new OutboundPropChange(
                            offset,
                            count,
                            tileX,
                            tileY,
                            durability,
                            isDestroyed,
                            stage));
                    }

                    this.StageMutationSlotsLocked(connectionId);
                    if (!strike.Damaged && count == 0 && _mutationSlotScratch.Count == 0)
                    {
                        return new WorldMutationOutcome(OpStatus.Forbidden, 0);
                    }
                }
                else
                {
                    this.CollectNearbyConnectionsLocked(tileX, tileY, _aoiRecipientsScratch);
                    recipientBuffer.CopyFrom(_aoiRecipientsScratch);
                    slotBuffer.CopyFrom(_mutationSlotScratch);
                    if (!strike.Damaged && recipientBuffer.Count == 0 && slotBuffer.Count == 0)
                    {
                        return new WorldMutationOutcome(OpStatus.Forbidden, 0);
                    }

                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                if (recipientBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                    IWorldMutationSink mutationSink = _outboundSink;
                    mutationSink.SendPropChanged(recipients, tileX, tileY, durability, isDestroyed, (byte)stage);
                }

                if (slotBuffer.Count > 0)
                {
                    ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotBuffer.Items;
                    SendSlotsOutbound(_outboundSink, connectionId, slots);
                }
            }

            return new WorldMutationOutcome(outcomeStatus, outcomeStatus == OpStatus.Ok ? revision : 0);
        }
        finally
        {
            recipientBuffer.Dispose();
            slotBuffer.Dispose();
        }
    }

    /// <summary>Synchronous form used by the tick and tests; handlers use the matching <c>Submit*Async</c> (ADR-017).</summary>
    public WorldMutationOutcome TryPlaceStructure(
        ulong connectionId,
        int tileX,
        int tileY,
        StructureKind structureType,
        StructureRotation rotation = StructureRotation.North,
        bool requireBuildTool = false)
    {
        if (this.IsBuildingForbidden)
        {
            return new WorldMutationOutcome(OpStatus.Forbidden, 0);
        }

        if (structureType == StructureKind.None)
        {
            return new WorldMutationOutcome(OpStatus.Invalid, 0);
        }

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_simulation.Entities.HasTransform(state.Entity))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0);
            }

            if (requireBuildTool && !this.HasBuildToolForLocked(state, structureType))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0);
            }

            if (!this.IsTileInInteractSightLocked(state.Entity, tileX, tileY))
            {
                return new WorldMutationOutcome(OpStatus.OutOfRange, 0);
            }

            BuildMutationOutcome result = this.PlaceBlueprintLocked(state, tileX, tileY, structureType, rotation);
            return ConstructionService.ToOutcome(result, _construction.ChunkRevision(tileX, tileY));
        }
    }

    /// <summary>Places up to 32 blueprints of one type/rotation; accepted sites queue into <see cref="BuildJob"/> for auto-continuation (ADR-046).</summary>
    public WorldMutationOutcome TryPlaceStructureBatch(
        ulong connectionId,
        (int X, int Y)[] tiles,
        StructureKind structureType,
        StructureRotation rotation = StructureRotation.North,
        bool requireBuildTool = false)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (this.IsBuildingForbidden)
        {
            return new WorldMutationOutcome(OpStatus.Forbidden, 0);
        }

        if (structureType == StructureKind.None || tiles.Length == 0 || tiles.Length > 32)
        {
            return new WorldMutationOutcome(OpStatus.Invalid, 0);
        }

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_simulation.Entities.HasTransform(state.Entity))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0);
            }

            if (requireBuildTool && !this.HasBuildToolForLocked(state, structureType))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0);
            }

            int placedCount = 0;
            uint lastRevision = 0;
            BuildMutationOutcome firstFailure = default;
            for (int i = 0; i < tiles.Length; i++)
            {
                (int tx, int ty) = tiles[i];
                if (!this.IsTileInInteractSightLocked(state.Entity, tx, ty))
                {
                    if (placedCount == 0 && firstFailure.Code == BuildOutcomeCode.Ok)
                    {
                        firstFailure = BuildMutationOutcome.Fail(BuildOutcomeCode.OutOfReach);
                    }

                    continue;
                }

                BuildMutationOutcome result = this.PlaceBlueprintLocked(state, tx, ty, structureType, rotation, queueBehindActiveJob: placedCount > 0);
                if (result.IsSuccess)
                {
                    placedCount++;
                    lastRevision = _construction.ChunkRevision(tx, ty);
                }
                else if (placedCount == 0 && firstFailure.Code == BuildOutcomeCode.Ok)
                {
                    firstFailure = result;
                }
            }

            return placedCount > 0
                ? new WorldMutationOutcome(OpStatus.Ok, lastRevision)
                : ConstructionService.ToOutcome(firstFailure.Code == BuildOutcomeCode.Ok ? BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument) : firstFailure, 0);
        }
    }

    private bool HasBuildToolForLocked(PlayerState state, StructureKind structureType) =>
        state.IsCreative ||
        (_construction.Catalog.TryGet(structureType, out StructureDefinition def) &&
         _itemRules.HasBuildToolForTier(state.Inventory.Slots, def.ToolTier));

    /// <summary>Synchronous form used by the tick and tests; handlers use the matching <c>Submit*Async</c> (ADR-017).</summary>
    public WorldMutationOutcome TryDemolishStructure(ulong connectionId, int tileX, int tileY)
    {
        lock (_gate)
        {
            if (!this.TryResolveBuildActorInRangeLocked(connectionId, tileX, tileY, out PlayerState? state, out BuildActor actor, out WorldMutationOutcome failure))
            {
                return failure;
            }

            if (state.IsCreative)
            {
                BuildMutationOutcome creativeDemolish = _construction.DemolishCreativeInstant(actor, state.Build, tileX, tileY);
                return ConstructionService.ToOutcome(creativeDemolish, _construction.ChunkRevision(tileX, tileY));
            }

            _playerMaterials.Bind(state);
            BuildMutationOutcome result = _construction.Demolish(actor, state.Build, _playerMaterials, tileX, tileY, _construction.WorkPerTick(this.TickRate));
            return ConstructionService.ToOutcome(result, _construction.ChunkRevision(tileX, tileY));
        }
    }

    /// <summary>Starts or continues repair work on the owned structure at the tile (ADR-046).</summary>
    public WorldMutationOutcome TryRepairStructure(ulong connectionId, int tileX, int tileY)
    {
        lock (_gate)
        {
            if (!this.TryResolveBuildActorInRangeLocked(connectionId, tileX, tileY, out PlayerState? state, out BuildActor actor, out WorldMutationOutcome failure))
            {
                return failure;
            }

            BuildMutationOutcome result = _construction.Repair(actor, state.Build, tileX, tileY, _construction.WorkPerTick(this.TickRate));
            return ConstructionService.ToOutcome(result, _construction.ChunkRevision(tileX, tileY));
        }
    }

    /// <summary>Uninstalls a minifiable structure at the tile, refunding its materials and kit item (ADR-046).</summary>
    public WorldMutationOutcome TryUninstallStructure(ulong connectionId, int tileX, int tileY)
    {
        lock (_gate)
        {
            if (!this.TryResolveBuildActorInRangeLocked(connectionId, tileX, tileY, out PlayerState? state, out BuildActor actor, out WorldMutationOutcome failure))
            {
                return failure;
            }

            _playerMaterials.Bind(state);
            BuildMutationOutcome result = _construction.Uninstall(actor, state.Build, _playerMaterials, tileX, tileY, out _);

            return ConstructionService.ToOutcome(result, _construction.ChunkRevision(tileX, tileY));
        }
    }

    /// <summary>Synchronous form used by the tick and tests; handlers use the matching <c>Submit*Async</c> (ADR-017).</summary>
    public WorldMutationOutcome TryToggleDoor(ulong connectionId, int tileX, int tileY)
    {
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[StackRecipientCap]);
        uint revision;
        StructureTile updated;
        bool dispatchImmediate = false;

        try
        {
            lock (_gate)
            {
                if (!this.TryResolveAlivePlayerInTileSightLocked(connectionId, tileX, tileY, out _, out WorldMutationOutcome failure))
                {
                    return failure;
                }

                if (!_doors.TryToggleLocked(tileX, tileY, out updated, out revision))
                {
                    return new WorldMutationOutcome(OpStatus.NotFound, 0);
                }

                if (_isTickDraining)
                {
                    (int offset, int count) = this.AppendTileRecipientsLocked(tileX, tileY);
                    if (count > 0)
                    {
                        _outbound.Pending.StructureChanges.Add(new OutboundStructureChange(
                            offset,
                            count,
                            tileX,
                            tileY,
                            (byte)updated.Type,
                            (byte)updated.DoorState));
                    }
                }
                else
                {
                    this.CollectNearbyConnectionsLocked(tileX, tileY, _aoiRecipientsScratch);
                    recipientBuffer.CopyFrom(_aoiRecipientsScratch);
                    dispatchImmediate = recipientBuffer.Count > 0;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                IWorldMutationSink mutationSink = _outboundSink;
                mutationSink.SendStructureChanged(
                    recipients,
                    tileX,
                    tileY,
                    (byte)updated.Type,
                    (byte)updated.DoorState);
            }

            return new WorldMutationOutcome(OpStatus.Ok, revision);
        }
        finally
        {
            recipientBuffer.Dispose();
        }
    }

    /// <summary>Marks or clears an open-sky no-roof zone at the tile (ADR-046 D1).</summary>
    public WorldMutationOutcome TryToggleNoRoof(ulong connectionId, int tileX, int tileY, bool noRoof)
    {
        lock (_gate)
        {
            if (!this.TryResolveBuildActorInRangeLocked(connectionId, tileX, tileY, out _, out BuildActor actor, out WorldMutationOutcome failure))
            {
                return failure;
            }

            BuildOutcomeCode code = _construction.SetNoRoof(actor, tileX, tileY, noRoof);
            return ConstructionService.ToOutcome(BuildMutationOutcome.Fail(code) with
            {
                Code = code,
                AnchorX = tileX,
                AnchorY = tileY,
                Width = 1,
                Height = 1,
            }, _construction.ChunkRevision(tileX, tileY));
        }
    }

    /// <summary>Grants or revokes shared building and door access for another character by name (ADR-046 D3).</summary>
    public OpStatus TryUpdateBuildPermission(ulong connectionId, string targetCharacterName, bool allow)
    {
        if (string.IsNullOrWhiteSpace(targetCharacterName))
        {
            return OpStatus.Invalid;
        }

        lock (_gate)
        {
            return _permissions.UpdateLocked(_players, connectionId, targetCharacterName, allow);
        }
    }

    /// <inheritdoc/>
    public bool TryCreateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, out MapChunkDelta? packet)
    {
        lock (_gate)
        {
            if (!this.IsChunkInRequestReachLocked(connectionId, chunkX, chunkY))
            {
                this.NoteRefusedChunkRequestLocked(connectionId, chunkX, chunkY);
                packet = null;
                return false;
            }

            return this.TryCreateChunkDeltaPacketLocked(chunkX, chunkY, knownRevision, out packet);
        }
    }

    /// <inheritdoc/>
    public bool TryPopulateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, MapChunkDelta target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        lock (_gate)
        {
            if (!this.IsChunkInRequestReachLocked(connectionId, chunkX, chunkY))
            {
                this.NoteRefusedChunkRequestLocked(connectionId, chunkX, chunkY);
                return false;
            }

            if (this.TryGetReadyChunkDeltaLocked(chunkX, chunkY, knownRevision, out ChunkDelta? delta) && delta is not null)
            {
                if (columns is not null)
                {
                    ChunkDeltaPacketMapper.PopulatePacket(delta, target, columns, isEndOfStream);
                }
                else
                {
                    ChunkDeltaPacketMapper.PopulatePacket(delta, target, isEndOfStream);
                }

                return true;
            }

            return false;
        }
    }

    /// <summary>Reads a chunk's delta with no requester check, for tests that inspect the world from outside.</summary>
    internal bool TryReadChunkDelta(int chunkX, int chunkY, uint knownRevision, out MapChunkDelta? packet)
    {
        lock (_gate)
        {
            return this.TryCreateChunkDeltaPacketLocked(chunkX, chunkY, knownRevision, out packet);
        }
    }

    // Audit SA-10: a player may request the chunks within ChunkRequestReach of its own chunk (Chebyshev distance).
    private bool IsChunkInRequestReachLocked(ulong connectionId, int chunkX, int chunkY)
    {
        if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
            !_simulation.Entities.IsAlive(state.Entity) ||
            !_simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
        int playerCx = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.X / this.TileSize));
        int playerCy = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.Y / this.TileSize));
        return Math.Abs((long)chunkX - playerCx) <= ChunkRequestReach && Math.Abs((long)chunkY - playerCy) <= ChunkRequestReach;
    }

    // One warning a minute at most, with the count since the last one, so a flood of bad requests cannot flood the log.
    private void NoteRefusedChunkRequestLocked(ulong connectionId, int chunkX, int chunkY)
    {
        _refusedChunkRequests++;
        if (_currentTick < _nextChunkRefusalLogTick || !_logger.IsEnabled(LogLevel.Warning))
        {
            return;
        }

        _logger.LogWarning(
            "Refused {Count} chunk requests outside the requester's reach since the last report; latest from connection {ConnectionId} for chunk ({ChunkX}, {ChunkY}).",
            _refusedChunkRequests,
            connectionId,
            chunkX,
            chunkY);
        _refusedChunkRequests = 0;
        _nextChunkRefusalLogTick = _currentTick + (this.TickRate * 60UL);
    }

    private bool TryGetReadyChunkDeltaLocked(int chunkX, int chunkY, uint knownRevision, out ChunkDelta? delta)
    {
        // A village chunk is never served before its buildings and cave portals exist (ADR-025, ADR-076).
        _settlements.EnsureVillageBuilt(chunkX, chunkY);
        _ = _cavePortals.EnsureCellForChunk(chunkX, chunkY, _flusher.DirtyChunks);
        if (_chunkWorld.TryGetDelta(chunkX, chunkY, out ChunkDelta? found) &&
            found is not null &&
            !found.IsEmpty &&
            found.Revision > knownRevision)
        {
            delta = found;
            return true;
        }

        delta = null;
        return false;
    }

    private bool TryCreateChunkDeltaPacketLocked(int chunkX, int chunkY, uint knownRevision, out MapChunkDelta? packet)
    {
        if (this.TryGetReadyChunkDeltaLocked(chunkX, chunkY, knownRevision, out ChunkDelta? delta) && delta is not null)
        {
            packet = ChunkDeltaPacketMapper.ToPacket(delta, isEndOfStream: true);
            return true;
        }

        packet = null;
        return false;
    }

    /// <summary>
    /// A placeable kit in the active hotbar slot selects a blueprint: the primary action places it on the aimed tile.
    /// The kit is not consumed; the blueprint's materials are (see <c>docs/building.md</c>).
    /// </summary>
    private void ProcessPlaceablePrimaryActionLocked(
        PlayerState state,
        Vector2 attackerPos,
        ItemSlot activeSlot,
        ItemArchetype archetype)
    {
        _ = attackerPos;
        _ = activeSlot;
        StructureKind structureType = (StructureKind)archetype.PlaceableStructureType;
        int aimTx = (int)MathF.Floor(state.PendingAttackAim.X / this.TileSize);
        int aimTy = (int)MathF.Floor(state.PendingAttackAim.Y / this.TileSize);
        if (string.Equals(archetype.Code, PropHarvestService.SaplingCode, StringComparison.Ordinal))
        {
            _ = this.PlantSaplingLocked(state, aimTx, aimTy);
            return;
        }

        if (structureType == StructureKind.None)
        {
            return;
        }

        if (this.IsWithinInteractRangeLocked(state.Entity, aimTx, aimTy))
        {
            _ = this.PlaceBlueprintLocked(state, aimTx, aimTy, structureType, StructureRotation.North);
        }
    }

    /// <summary>Sends a furnace whose lit state changed to the players near it (ADR-053). Call under the world lock.</summary>
    private void ReplicateFurnaceLitLocked(int tileX, int tileY, StructureTile updated)
    {
        _flusher.MarkTileDirty(tileX, tileY);
        (int offset, int count) = this.AppendTileRecipientsLocked(tileX, tileY);
        if (count > 0)
        {
            _outbound.Pending.StructureChanges.Add(new OutboundStructureChange(offset, count, tileX, tileY, (byte)updated.Type, (byte)updated.DoorState));
        }
    }

    private (int Offset, int Count) AppendTileRecipientsLocked(int tileX, int tileY)
    {
        this.CollectNearbyConnectionsLocked(tileX, tileY, _aoiRecipientsScratch);
        int offset = _outbound.Pending.Recipients.Count;
        int count = _aoiRecipientsScratch.Count;
        for (int i = 0; i < count; i++)
        {
            _outbound.Pending.Recipients.Add(_aoiRecipientsScratch[i]);
        }

        return (offset, count);
    }

    // The line of sight a melee hit needs (CombatService.HasLineOfSight, one definition), to the nearest point of the
    // tile: a prop on a solid tile cannot block the ray to itself.
    private bool HasLineOfSightToTileLocked(Entity entity, int tileX, int tileY)
    {
        if (!_simulation.Entities.IsAlive(entity) || !_simulation.Entities.HasTransform(entity))
        {
            return false;
        }

        Vector2 pos = _simulation.Entities.GetTransform(entity).Position;
        Vector2 nearest = new(
            Math.Clamp(pos.X, tileX * this.TileSize, (tileX + 1) * this.TileSize),
            Math.Clamp(pos.Y, tileY * this.TileSize, (tileY + 1) * this.TileSize));
        if (_chunkWorld.TryGetPropAt(tileX, tileY, out MapProp prop) && prop.HasCollision)
        {
            Vector2 propCenter = prop.CollisionCenter;
            float clearRadius = prop.CollisionRadius + 1f;
            if (Vector2.DistanceSquared(nearest, propCenter) < clearRadius * clearRadius)
            {
                Vector2 fromProp = pos - propCenter;
                float distFromProp = fromProp.Length();
                if (distFromProp <= clearRadius)
                {
                    return true;
                }

                nearest = prop.WorldPosition + (fromProp / distFromProp * clearRadius);
            }
        }

        return _combat.HasLineOfSight(pos, nearest);
    }

    private bool TryResolveAlivePlayerInTileSightLocked(
        ulong connectionId,
        int tileX,
        int tileY,
        [NotNullWhen(true)] out PlayerState? state,
        out WorldMutationOutcome failure)
    {
        if (!_players.TryGetByConnection(connectionId, out state) || state.IsDead)
        {
            failure = new WorldMutationOutcome(OpStatus.Forbidden, 0);
            return false;
        }

        if (!this.IsTileInInteractSightLocked(state.Entity, tileX, tileY))
        {
            failure = new WorldMutationOutcome(OpStatus.OutOfRange, 0);
            return false;
        }

        failure = default;
        return true;
    }

    private bool TryResolveBuildActorInRangeLocked(
        ulong connectionId,
        int tileX,
        int tileY,
        [NotNullWhen(true)] out PlayerState? state,
        out BuildActor actor,
        out WorldMutationOutcome failure)
    {
        if (!_players.TryGetByConnection(connectionId, out state) ||
            state.IsDead ||
            !this.TryGetBuildActorLocked(state, out actor))
        {
            actor = default;
            failure = new WorldMutationOutcome(OpStatus.Forbidden, 0);
            return false;
        }

        if (!this.IsTileInInteractSightLocked(state.Entity, tileX, tileY))
        {
            failure = new WorldMutationOutcome(OpStatus.OutOfRange, 0);
            return false;
        }

        failure = default;
        return true;
    }

    private bool IsTileInInteractSightLocked(Entity entity, int tileX, int tileY) =>
        this.IsWithinInteractRangeLocked(entity, tileX, tileY) &&
        this.HasLineOfSightToTileLocked(entity, tileX, tileY);

    private bool IsWithinInteractRangeLocked(Entity entity, int tileX, int tileY)
    {
        if (!_simulation.Entities.IsAlive(entity) || !_simulation.Entities.HasTransform(entity))
        {
            return false;
        }

        Vector2 pos = _simulation.Entities.GetTransform(entity).Position;
        Vector2 tileCenter = new((tileX + 0.5f) * this.TileSize, (tileY + 0.5f) * this.TileSize);
        float maxDist = _construction.Catalog.Rules.PlacementReachTiles * this.TileSize; // structures.json (audit DUP-1)
        return Vector2.DistanceSquared(pos, tileCenter) <= (maxDist * maxDist);
    }

    // Construction (folded from AuthoritativeWorld.Construction.cs):
    // Server-authoritative construction: every place / cancel / deconstruct / damage request goes through
    // ConstructionEngine (blueprint/work-in-progress lifecycle, see docs/building.md). Builders keep one job that
    // advances each fixed tick while they stay within reach.

    /// <summary>Gets the structure definitions used by the server.</summary>
    public StructureCatalog StructureCatalog => _construction.Catalog;

    /// <summary>Loads persisted shared build/door permission rows on world startup (ADR-046 D3).</summary>
    public void LoadBuildPermissions(IReadOnlyList<(ulong OwnerId, ulong GuestId)> grants)
    {
        ArgumentNullException.ThrowIfNull(grants);
        lock (_gate)
        {
            _permissions.LoadLocked(grants);
        }
    }

    internal BuildOutcomeCode DamageStructureFromMonster(int tileX, int tileY, float damage)
    {
        lock (_gate)
        {
            return _construction.DamageStructureFromMonster(tileX, tileY, damage);
        }
    }

    private bool TryGetBuildActorLocked(PlayerState state, out BuildActor actor) =>
        _construction.TryCreateActor(state.Entity, state.SourceCharacter.Id, state.Inventory.Slots, out actor, state.IsCreative);

    private bool IsLivingEntityOnTileLocked(int tileX, int tileY) =>
        this.IsEntityOnTileLocked(tileX, tileY, includeHostiles: true);

    private bool IsFriendlyEntityOnTileLocked(int tileX, int tileY) =>
        this.IsEntityOnTileLocked(tileX, tileY, includeHostiles: false);

    private bool IsEntityOnTileLocked(int tileX, int tileY, bool includeHostiles)
    {
        float invTile = 1f / this.TileSize;
        Vector2 tileCenter = new((tileX + 0.5f) * this.TileSize, (tileY + 0.5f) * this.TileSize);
        uint layerMask = includeHostiles ? (PlayerLayer | MonsterLayer | NpcLayer) : (PlayerLayer | NpcLayer);
        Span<Entity> nearby = stackalloc Entity[32];
        _simulation.OverlapCircle(tileCenter, this.TileSize * 0.75f, nearby, out int count, layerMask);
        if (count < nearby.Length)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 pos = _simulation.Entities.GetTransform(nearby[i]).Position;
                if ((int)MathF.Floor(pos.X * invTile) == tileX && (int)MathF.Floor(pos.Y * invTile) == tileY)
                {
                    return true;
                }
            }

            return false;
        }

        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            Entity entity = kvp.Value.Entity;
            if (!_simulation.Entities.IsAlive(entity) || !_simulation.Entities.HasTransform(entity))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(entity).Position;
            if ((int)MathF.Floor(pos.X * invTile) == tileX && (int)MathF.Floor(pos.Y * invTile) == tileY)
            {
                return true;
            }
        }

        foreach (KeyValuePair<ulong, Actors.NpcActorProfile> kvp in _actorsByNetworkId)
        {
            if (!includeHostiles && kvp.Value.Kind == EntityKind.Monster)
            {
                continue;
            }

            if (!_simulation.TryGetEntityByNetworkId(kvp.Key, out Entity actorEntity) ||
                !_simulation.Entities.IsAlive(actorEntity) ||
                !_simulation.Entities.HasTransform(actorEntity))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(actorEntity).Position;
            if ((int)MathF.Floor(pos.X * invTile) == tileX && (int)MathF.Floor(pos.Y * invTile) == tileY)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsHostileNearDoorLocked(int tileX, int tileY)
    {
        float radius = 2.5f * this.TileSize;
        float radiusSq = radius * radius;
        Vector2 doorCenter = new((tileX + 0.5f) * this.TileSize, (tileY + 0.5f) * this.TileSize);
        Span<Entity> nearby = stackalloc Entity[32];
        _simulation.OverlapCircle(doorCenter, radius, nearby, out int count, MonsterLayer);
        if (count < nearby.Length)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 pos = _simulation.Entities.GetTransform(nearby[i]).Position;
                if (Vector2.DistanceSquared(pos, doorCenter) <= radiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        foreach (KeyValuePair<ulong, Actors.NpcActorProfile> kvp in _actorsByNetworkId)
        {
            if (kvp.Value.Kind != EntityKind.Monster)
            {
                continue;
            }

            if (!_simulation.TryGetEntityByNetworkId(kvp.Key, out Entity actorEntity) ||
                !_simulation.Entities.IsAlive(actorEntity) ||
                !_simulation.Entities.HasTransform(actorEntity))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(actorEntity).Position;
            if (Vector2.DistanceSquared(pos, doorCenter) <= radiusSq)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Places a blueprint for <paramref name="state"/>, delivers what the player carries and makes it the player's build job.
    /// </summary>
    private BuildMutationOutcome PlaceBlueprintLocked(PlayerState state, int tileX, int tileY, StructureKind type, StructureRotation rotation, bool queueBehindActiveJob = false)
    {
        if (!this.TryGetBuildActorLocked(state, out BuildActor actor))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        if (_worldBoss.IsGroundHeldLocked(tileX, tileY, type, rotation))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        if (state.IsCreative)
        {
            return _construction.PlaceCreativeInstant(actor, tileX, tileY, type, rotation);
        }

        _playerMaterials.Bind(state);
        return _construction.PlaceBlueprint(actor, state.Build, _playerMaterials, tileX, tileY, type, rotation, queueBehindActiveJob);
    }

    /// <summary>Advances every player's construction or deconstruction job by one fixed tick.</summary>
    private void ProcessBuildJobsLocked(float dt)
    {
        float work = _construction.WorkFor(dt);
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (state.IsDead || state.Build.Kind == BuildJobKind.None || !this.TryGetBuildActorLocked(state, out BuildActor actor))
            {
                continue;
            }

            // ADR-033: building and demolition work pause while exhausted and drain stamina while they progress.
            if (!_stamina.CanWork(state))
            {
                continue;
            }

            _playerMaterials.Bind(state);
            _buildingPlayer = state;
            if (_construction.StepJob(state.Build, actor, _playerMaterials, work))
            {
                _stamina.DrainWork(state, dt);
            }

            _buildingPlayer = null;
        }
    }

    /// <summary>
    /// <see cref="IMaterialSource"/> over one player's inventory. Rebound per call so ticks do not allocate; slot changes
    /// are queued for the owning client and refunds that do not fit drop as ground loot.
    /// </summary>
    private sealed class PlayerMaterialAdapter(AuthoritativeWorld world) : IMaterialSource
    {
        private PlayerState? _state;

        public void Bind(PlayerState state) => _state = state;

        public int CountOf(string itemId) =>
            _state is not null && world._construction.TryResolveItemId(itemId, out uint id, out _) ? _state.Inventory.CountItem(id) : 0;

        public int Take(string itemId, int quantity)
        {
            if (_state is null || !world._construction.TryResolveItemId(itemId, out uint id, out _))
            {
                return 0;
            }
            int available = Math.Min(quantity, _state.Inventory.CountItem(id));
            if (available <= 0)
            {
                return 0;
            }

            InventoryContainer inventory = _state.Inventory;
            Span<ItemSlot> before = stackalloc ItemSlot[inventory.Slots.Length];
            inventory.Slots.CopyTo(before);
            int removed = inventory.TryRemove(id, available);
            this.QueueSlotChanges(before);
            return removed;
        }

        public void Add(string itemId, int quantity)
        {
            if (quantity > 0 && world._construction.TryResolveItemId(itemId, out uint id, out int maxStack))
            {
                this.TryGiveItem(id, quantity, maxStack);
            }
        }

        private void TryGiveItem(uint id, int quantity, int maxStack)
        {
            if (_state is null || quantity <= 0)
            {
                return;
            }

            InventoryContainer inventory = _state.Inventory;
            Span<ItemSlot> before = stackalloc ItemSlot[inventory.Slots.Length];
            inventory.Slots.CopyTo(before);
            ItemSlot item = new(id, quantity);
            int remainder = PlayerInventoryLayout.TryAddBagItem(inventory, in item, maxStack);
            this.QueueSlotChanges(before);
            if (remainder > 0 && world._simulation.Entities.HasTransform(_state.Entity))
            {
                ItemSlot overflow = new(id, remainder);
                world.SpawnGroundLootLocked(world._simulation.Entities.GetTransform(_state.Entity).Position, in overflow);
            }
        }

        private void QueueSlotChanges(ReadOnlySpan<ItemSlot> before)
        {
            PlayerState state = _state!;
            ReadOnlySpan<ItemSlot> after = state.Inventory.Slots;
            bool changed = false;
            for (int i = 0; i < after.Length; i++)
            {
                if (before[i] != after[i])
                {
                    world._outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, (ushort)i, after[i]));
                    changed = true;
                }
            }

            if (changed)
            {
                world.MarkCharacterDirtyLocked(state, inventoryChanged: true);
            }
        }
    }
}
