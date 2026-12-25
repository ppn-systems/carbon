// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using System.Diagnostics.CodeAnalysis;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Props;
using Carbon.Application.World.Stamina;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction;

/// <summary>The player's building: blueprints, the job that builds them tick by tick, demolition, repairs, doors and who may use them.</summary>
internal sealed class BuildingService
{
    /// <summary>Gets whose job is being stepped, so a finished structure counts for its builder.</summary>
    public PlayerState? CurrentBuilder { get; private set; }

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ConstructionService _construction;
    private readonly BuildPermissionBook _permissions;
    private readonly DoorService _doors;
    private readonly TileReach _reach;
    private readonly AreaOfInterest _area;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldOutboundSink _sink;
    private readonly WorldTables _tables;
    private readonly StaminaService _stamina;
    private readonly IWorldClock _clock;
    private readonly WorldPersistenceFlusher _flusher;
    private readonly IReservedGround _reserved;
    private readonly ISaplingPlanting _saplings;
    private readonly PlayerMaterialSource _playerMaterials;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly bool _isForbidden;
    private readonly BuildingGrid _buildings;

    /// <summary>Initializes a new instance of the <see cref="BuildingService"/> class.</summary>
    public BuildingService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ConstructionService construction,
        BuildPermissionBook permissions,
        DoorService doors,
        TileReach reach,
        AreaOfInterest area,
        OutboundTickBuffer outbound,
        IWorldOutboundSink sink,
        WorldTables tables,
        StaminaService stamina,
        IWorldClock clock,
        WorldPersistenceFlusher flusher,
        IReservedGround reserved,
        ISaplingPlanting saplings,
        PlayerMaterialSource playerMaterials,
        float tileSize,
        ushort tickRate,
        bool isForbidden,
        BuildingGrid buildings)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _construction = construction;
        _permissions = permissions;
        _doors = doors;
        _reach = reach;
        _area = area;
        _outbound = outbound;
        _sink = sink;
        _tables = tables;
        _stamina = stamina;
        _clock = clock;
        _flusher = flusher;
        _reserved = reserved;
        _saplings = saplings;
        _playerMaterials = playerMaterials;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _isForbidden = isForbidden;
        _buildings = buildings;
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
        if (structureType == StructureKind.None)
        {
            return new WorldMutationOutcome(OpStatus.Invalid, 0);
        }

        lock (_gate)
        {
            if (!this.TryResolveBuilderLocked(connectionId, out PlayerState? state, out BuildActor actor))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0);
            }

            // A kit in the hand is its own tool: the same placement by the primary action asks for no hammer and no sight.
            bool inHand = _tables.ItemRules.IsKitInHand(state.Inventory.Slots, state.Session.SelectedHotbarSlot, structureType);
            if (requireBuildTool && !this.CanPlaceLocked(state, structureType) && !_construction.CanTakeUpByHand(actor, tileX, tileY, structureType))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0);
            }

            if (inHand ? !_reach.IsWithinRange(state.Entity, tileX, tileY) : !_reach.IsInSight(state.Entity, tileX, tileY))
            {
                return new WorldMutationOutcome(OpStatus.OutOfRange, 0);
            }

            BuildMutationOutcome result = this.PlaceBlueprintLocked(state, actor, tileX, tileY, structureType, rotation, out _);
            return ConstructionService.ToOutcome(result, _construction.ChunkRevision(tileX, tileY));
        }
    }

    /// <summary>Places up to 32 blueprints of one type/rotation; accepted sites wait in the builder's queue (ADR-046).</summary>
    public WorldMutationOutcome TryPlaceStructureBatch(
        ulong connectionId,
        (int X, int Y)[] tiles,
        StructureKind structureType,
        StructureRotation rotation = StructureRotation.North,
        bool requireBuildTool = false)
    {
        ArgumentNullException.ThrowIfNull(tiles);

        if (structureType == StructureKind.None || tiles.Length == 0 || tiles.Length > 32)
        {
            return new WorldMutationOutcome(OpStatus.Invalid, 0);
        }

        lock (_gate)
        {
            if (!this.TryResolveBuilderLocked(connectionId, out PlayerState? state, out BuildActor actor))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0);
            }

            bool equipped = !requireBuildTool || this.CanPlaceLocked(state, structureType);
            int placedCount = 0;
            uint lastRevision = 0;
            BuildMutationOutcome firstFailure = default;
            BuildMutationOutcome noRoom = default;
            for (int i = 0; i < tiles.Length; i++)
            {
                (int tx, int ty) = tiles[i];
                if (!equipped && !_construction.CanTakeUpByHand(actor, tx, ty, structureType))
                {
                    if (placedCount == 0 && firstFailure.Code == BuildOutcomeCode.Ok)
                    {
                        firstFailure = BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
                    }

                    continue;
                }

                if (!_reach.IsInSight(state.Entity, tx, ty))
                {
                    if (placedCount == 0 && firstFailure.Code == BuildOutcomeCode.Ok)
                    {
                        firstFailure = BuildMutationOutcome.Fail(BuildOutcomeCode.OutOfReach);
                    }

                    continue;
                }

                BuildMutationOutcome result = this.PlaceBlueprintLocked(state, actor, tx, ty, structureType, rotation, out bool heldBack, batchPosition: placedCount);
                if (heldBack && noRoom.Code == BuildOutcomeCode.Ok)
                {
                    noRoom = result;
                }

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

            if (placedCount == 0)
            {
                return ConstructionService.ToOutcome(firstFailure.Code == BuildOutcomeCode.Ok ? BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument) : firstFailure, 0);
            }

            // What did not fit is said, though the rest of the drag was taken and the order stands.
            if (noRoom.Code != BuildOutcomeCode.Ok)
            {
                _construction.Refuse(state.Session.ConnectionId, noRoom.Code);
            }

            return new WorldMutationOutcome(OpStatus.Ok, lastRevision);
        }
    }

    // A structure the catalog does not know asks for a tier no tool has, so only the kit or creative mode gets past.
    private bool CanPlaceLocked(PlayerState state, StructureKind structureType) =>
        _tables.ItemRules.CanPlaceStructure(
            state.Inventory.Slots,
            state.Session.SelectedHotbarSlot,
            structureType,
            _construction.Catalog.TryGet(structureType, out StructureDefinition def) ? def.ToolTier : byte.MaxValue,
            state.IsCreative);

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
            BuildMutationOutcome result = _construction.Demolish(actor, state.Build, _playerMaterials, tileX, tileY, _construction.WorkPerTick(_tickRate));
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

            BuildMutationOutcome result = _construction.Repair(actor, state.Build, tileX, tileY, _construction.WorkPerTick(_tickRate));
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
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[PlayerUpdateReplicator.StackRecipientCap]);
        uint revision;
        StructureTile updated;
        bool dispatchImmediate = false;
        bool noRoof = false;

        try
        {
            lock (_gate)
            {
                if (!_reach.TryResolveAlivePlayer(connectionId, tileX, tileY, out _, out WorldMutationOutcome failure))
                {
                    return failure;
                }

                if (!_doors.TryToggleLocked(tileX, tileY, out updated, out revision))
                {
                    return new WorldMutationOutcome(OpStatus.NotFound, 0);
                }

                if (_clock.IsDrainingCommands)
                {
                    (int offset, int count) = _area.AppendTileRecipients(tileX, tileY);
                    if (count > 0)
                    {
                        _outbound.Pending.StructureChanges.Add(OutboundStructureChange.Of(_buildings, offset, count, tileX, tileY));
                    }
                }
                else
                {
                    noRoof = _buildings.IsNoRoofAt(tileX, tileY);
                    _area.SnapshotTileViewers(tileX, tileY, ref recipientBuffer);
                    dispatchImmediate = recipientBuffer.Count > 0;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                IWorldMutationSink mutationSink = _sink;
                mutationSink.SendStructureChanged(
                    recipients,
                    tileX,
                    tileY,
                    (byte)updated.Type,
                    (byte)updated.DoorState,
                    isDamaged: false,
                    noRoof);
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

    /// <summary>Gives or takes a right for a character the server found in another world.</summary>
    public OpStatus TryShareWithCharacter(ulong connectionId, Guid guestCharacterId, bool allow)
    {
        lock (_gate)
        {
            return _permissions.UpdateLocked(_players, connectionId, guestCharacterId, allow);
        }
    }

    /// <summary>Finds a character of this world by name. Takes the world lock.</summary>
    public bool TryFindCharacter(string name, out Guid characterId)
    {
        lock (_gate)
        {
            return BuildPermissionBook.TryFindLocked(_players, name, out characterId);
        }
    }

    /// <summary>Loads persisted shared build/door permission rows on world startup (ADR-046 D3).</summary>
    public void LoadBuildPermissions(IReadOnlyList<(ulong OwnerId, ulong GuestId)> grants)
    {
        ArgumentNullException.ThrowIfNull(grants);
        lock (_gate)
        {
            _permissions.LoadLocked(grants);
        }
    }

    /// <summary>
    /// A placeable kit in the active hotbar slot selects a blueprint: the primary action places it on the aimed tile.
    /// The kit is not consumed; the blueprint's materials are (see <c>docs/building.md</c>).
    /// Returns whether anything was put down.
    /// </summary>
    public bool PlaceFromHand(
        PlayerState state,
        Vector2 attackerPos,
        ItemSlot activeSlot,
        ItemArchetype archetype)
    {
        _ = attackerPos;
        _ = activeSlot;
        if (!this.TryGetBuildActorLocked(state, out BuildActor actor))
        {
            return false;
        }

        StructureKind structureType = (StructureKind)archetype.PlaceableStructureType;
        int aimTx = (int)MathF.Floor(state.PendingAttackAim.X / _tileSize);
        int aimTy = (int)MathF.Floor(state.PendingAttackAim.Y / _tileSize);
        if (string.Equals(archetype.Code, PropHarvestService.SaplingCode, StringComparison.Ordinal))
        {
            return _saplings.PlantSapling(state, aimTx, aimTy) == OpStatus.Ok;
        }

        if (structureType == StructureKind.None || !_reach.IsWithinRange(state.Entity, aimTx, aimTy))
        {
            return false;
        }

        BuildMutationOutcome placed = this.PlaceBlueprintLocked(state, actor, aimTx, aimTy, structureType, StructureRotation.North, out bool heldBack);
        if (heldBack)
        {
            _construction.Refuse(state.Session.ConnectionId, placed.Code);
        }

        return placed.IsSuccess;
    }

    /// <summary>Sends a furnace whose lit state changed to the players near it (ADR-053). Call under the world lock.</summary>
    public void ReplicateFurnaceLit(int tileX, int tileY)
    {
        _flusher.MarkTileDirty(tileX, tileY);
        (int offset, int count) = _area.AppendTileRecipients(tileX, tileY);
        if (count > 0)
        {
            _outbound.Pending.StructureChanges.Add(OutboundStructureChange.Of(_buildings, offset, count, tileX, tileY));
        }
    }

    /// <summary>Damages the structure on the tile as a monster does.</summary>
    internal BuildOutcomeCode DamageStructureFromMonster(int tileX, int tileY, float damage)
    {
        lock (_gate)
        {
            return _construction.DamageStructureFromMonster(tileX, tileY, damage);
        }
    }

    /// <summary>Advances every player's construction or deconstruction job by one fixed tick.</summary>
    public void StepJobs(float dt)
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

            _playerMaterials.Bind(state, (state.Build.TileX, state.Build.TileY));
            this.CurrentBuilder = state;
            if (_construction.StepJob(state.Build, actor, _playerMaterials, work, state.Session.ConnectionId))
            {
                _stamina.DrainWork(state, dt);
            }

            this.CurrentBuilder = null;
        }
    }

    /// <summary>
    /// Places a blueprint for <paramref name="state"/>, delivers what the player carries and makes it the player's build job.
    /// </summary>
    private BuildMutationOutcome PlaceBlueprintLocked(PlayerState state, in BuildActor actor, int tileX, int tileY, StructureKind type, StructureRotation rotation, out bool heldBack, int batchPosition = 0)
    {
        heldBack = false;
        if (_reserved.IsReserved(tileX, tileY, type, rotation))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        if (state.IsCreative)
        {
            return _construction.PlaceCreativeInstant(actor, tileX, tileY, type, rotation);
        }

        _playerMaterials.Bind(state, (tileX, tileY));
        return _construction.PlaceBlueprint(actor, state.Build, _playerMaterials, tileX, tileY, type, rotation, batchPosition, out heldBack);
    }

    private bool TryResolveBuildActorInRangeLocked(
        ulong connectionId,
        int tileX,
        int tileY,
        [NotNullWhen(true)] out PlayerState? state,
        out BuildActor actor,
        out WorldMutationOutcome failure)
    {
        if (!this.TryResolveBuilderLocked(connectionId, out state, out actor))
        {
            failure = new WorldMutationOutcome(OpStatus.Forbidden, 0);
            return false;
        }

        if (!_reach.IsInSight(state.Entity, tileX, tileY))
        {
            failure = new WorldMutationOutcome(OpStatus.OutOfRange, 0);
            return false;
        }

        failure = default;
        return true;
    }

    private bool TryResolveBuilderLocked(ulong connectionId, [NotNullWhen(true)] out PlayerState? state, out BuildActor actor)
    {
        actor = default;
        return _players.TryGetByConnection(connectionId, out state) && !state.IsDead && this.TryGetBuildActorLocked(state, out actor);
    }

    // ADR-136 D7: every building order needs a builder, so a world without building refuses them all here.
    private bool TryGetBuildActorLocked(PlayerState state, out BuildActor actor)
    {
        actor = default;
        return !_isForbidden &&
            _construction.TryCreateActor(state.Entity, state.SourceCharacter.Id, state.Inventory.Slots, out actor, state.IsCreative);
    }
}
