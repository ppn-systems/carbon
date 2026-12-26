// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Construction;

/// <summary>
/// Server-authoritative construction (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>): every place /
/// cancel / deconstruct / damage request goes through <see cref="ConstructionEngine"/> (see <c>docs/building.md</c>).
/// Builders keep one <see cref="BuildJob"/> that advances each fixed tick while they stay within reach. Changes are
/// replicated through the world's outbound buffer and mark the touched chunks dirty. Called only under the world lock.
/// </summary>
internal sealed class ConstructionService
{
    private readonly ConstructionEngine _building;
    private readonly BuildPermissionTable _permissions;
    private readonly DoorAutomationService _doorAutomation = new();
    private readonly ChunkWorld2D _chunkWorld;
    private readonly WorldSimulation _simulation;
    private readonly float _tileSize;
    private readonly WorldTables _tables;
    private readonly OutboundTickBuffer _outbound;
    private readonly ConstructionFeed _feed;
    private readonly BuildOrders _orders;
    private readonly BuildPauses _pauses;
    private readonly GroundDropSink _groundDrops;
    private readonly Action<int, int> _onDoorChanged;
    private Action<int, int>? _onStructureRemoved;
    private Action<int, int, StructureKind>? _onStructureCompleted;

    /// <summary>Initializes a new instance of the <see cref="ConstructionService"/> class.</summary>
    public ConstructionService(
        ChunkWorld2D chunkWorld,
        StructureCatalog catalog,
        Func<int, int, bool> isPlayerOnTile,
        WorldSimulation simulation,
        float tileSize,
        WorldTables tables,
        OutboundTickBuffer outbound,
        HashSet<long> dirtyChunks,
        Func<int, int, (int Offset, int Count)> appendTileRecipients,
        Action<Vector2, ItemSlot> spawnGroundLoot,
        BuildPermissionTable? permissions = null)
    {
        _permissions = permissions ?? new BuildPermissionTable();
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _building = ConstructionEngine.ForWorld(chunkWorld, catalog, _permissions, isPlayerOnTile);
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _tileSize = tileSize;
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _groundDrops = new GroundDropSink(this, spawnGroundLoot ?? throw new ArgumentNullException(nameof(spawnGroundLoot)));
        _feed = new ConstructionFeed(
            _building,
            _chunkWorld,
            _outbound,
            dirtyChunks ?? throw new ArgumentNullException(nameof(dirtyChunks)),
            appendTileRecipients ?? throw new ArgumentNullException(nameof(appendTileRecipients)),
            (x, y, width, height) => this.FootprintChanged?.Invoke(x, y, width, height));
        _orders = new BuildOrders(_building, _feed);
        _pauses = new BuildPauses(_outbound);
        _onDoorChanged = this.HandleAutoDoorChanged;
    }

    /// <summary>Gets or sets the plots under attack, whose structures break without drops and come back (ADR-096).</summary>
    public DefenceGrounds? Grounds { get; set; }

    /// <summary>Gets or sets who may refuse a new farm plot: owner id and tile (ADR-103 D1).</summary>
    public Func<ulong, StructureKind, int, int, BuildOutcomeCode>? PlotGate { get; set; }

    /// <summary>Gets or sets who hears every changed footprint: anchor tile and size.</summary>
    public Action<int, int, int, int>? FootprintChanged { get; set; }

    /// <summary>Gets whether the tile carries a village structure.</summary>
    public bool IsFactionProtected(int tileX, int tileY) => _building.Rights.IsFactionProtected(tileX, tileY);

    /// <summary>Gets the structure definitions used by the server.</summary>
    public StructureCatalog Catalog => _building.Catalog;

    /// <summary>Gets the grid of standing structures.</summary>
    public BuildingGrid Buildings => _chunkWorld.Buildings;

    /// <summary>Gets the shared build and door permission table.</summary>
    public BuildPermissionTable Permissions => _permissions;

    /// <summary>Registers world callbacks invoked immediately when a constructed structure completes or is removed.</summary>
    public void SetStructureLifecycleCallbacks(Action<int, int>? onStructureRemoved, Action<int, int, StructureKind>? onStructureCompleted)
    {
        _onStructureRemoved = onStructureRemoved;
        _onStructureCompleted = onStructureCompleted;
    }

    /// <summary>Converts a build result into the command outcome reported to the client.</summary>
    public static WorldMutationOutcome ToOutcome(in BuildMutationOutcome result, uint revision) =>
        new(result.ToOpStatus(), result.IsSuccess ? revision : 0U);

    /// <summary>Resolves a material code from <c>structures.json</c> against the world's current <c>items.json</c> rules.</summary>
    public bool TryResolveItemId(string code, out uint itemId, out int maxStack)
    {
        if (_tables.ItemRules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? entry))
        {
            itemId = entry.Id;
            maxStack = entry.MaxStack;
            return true;
        }

        itemId = 0;
        maxStack = 0;
        return false;
    }

    /// <summary>Gets whether the finished structure at the tile was built by <paramref name="ownerId"/>.</summary>
    public bool IsOwnedBy(int tileX, int tileY, ulong ownerId) =>
        _building.Ledger.TryGetRecord(tileX, tileY, out StructureRecord record) && record.OwnerId == ownerId;

    /// <summary>
    /// Builds the <see cref="BuildActor"/> for a player: its owner id (from <paramref name="characterId"/>), its tile and
    /// the best tool tier it carries. Fails when the player entity is gone.
    /// </summary>
    public bool TryCreateActor(Entity entity, Guid characterId, ReadOnlySpan<ItemSlot> inventory, out BuildActor actor, bool isCreative = false)
    {
        if (!_simulation.Entities.IsAlive(entity) || !_simulation.Entities.HasTransform(entity))
        {
            actor = default;
            return false;
        }

        Vector2 pos = _simulation.Entities.GetTransform(entity).Position;
        byte toolTier = isCreative ? byte.MaxValue : _tables.ItemRules.GetBestBuildToolTier(inventory);

        actor = new BuildActor(
            OwnerIdOf(characterId),
            (int)MathF.Floor(pos.X / _tileSize),
            (int)MathF.Floor(pos.Y / _tileSize),
            toolTier,
            isCreative);
        return true;
    }

    /// <summary>Places and completes a structure instantaneously without consuming materials (Creative Mode, ADR-078).</summary>
    public BuildMutationOutcome PlaceCreativeInstant(
        in BuildActor actor,
        int tileX,
        int tileY,
        StructureKind type,
        StructureRotation rotation)
    {
        if (this.IsLockedFootprint(tileX, tileY, type, rotation))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByExistingStructure);
        }

        if (FarmingRules.IsFarmStructure(type) && this.PlotGate?.Invoke(actor.ActorId, type, tileX, tileY) is BuildOutcomeCode refused and not BuildOutcomeCode.Ok)
        {
            return BuildMutationOutcome.Fail(refused);
        }

        BuildMutationOutcome placed = _building.Sites.PlaceBlueprint(actor, tileX, tileY, type, rotation);
        if (!placed.IsSuccess)
        {
            return placed;
        }

        _ = _building.Sites.DeliverMaterials(actor, CreativeMaterialSource.Instance, placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        BuildMutationOutcome completed = _building.Sites.ApplyConstructionWork(actor, placed.Footprint.AnchorX, placed.Footprint.AnchorY, 999999f);
        BuildMutationOutcome finalResult = completed.IsSuccess ? completed : placed;
        _feed.MarkFootprintDirty(finalResult);
        _feed.StructureChanges(finalResult);
        if (completed.Stage == ConstructionStage.Complete)
        {
            _feed.Change(finalResult.Footprint.AnchorX, finalResult.Footprint.AnchorY, type, rotation, ConstructionStage.Removed, finalResult.Footprint.Width, finalResult.Footprint.Height, 1f, isDeconstruction: false);
            _onStructureCompleted?.Invoke(finalResult.Footprint.AnchorX, finalResult.Footprint.AnchorY, type);
        }

        return finalResult;
    }

    /// <summary>Immediately cancels a blueprint or removes a completed structure with zero ground drops (Creative Mode, ADR-078).</summary>
    public BuildMutationOutcome DemolishCreativeInstant(in BuildActor actor, BuildJob job, int tileX, int tileY)
    {
        if (this.Grounds?.IsLocked(tileX, tileY) == true)
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        BuildMutationOutcome result;
        if (_building.Ledger.TryGetSiteAt(tileX, tileY, out int anchorX, out int anchorY, out ConstructionSite site))
        {
            StructureKind siteType = site.Type;
            result = _building.Sites.CancelBlueprint(actor, tileX, tileY, CreativeMaterialSource.Instance);
            if (result.IsSuccess)
            {
                _feed.Change(anchorX, anchorY, siteType, StructureRotation.North, ConstructionStage.Removed, result.Footprint.Width, result.Footprint.Height, 0f, isDeconstruction: false);
                _orders.Drop(job, anchorX, anchorY);
            }
        }
        else
        {
            result = _building.Upkeep.ApplyDeconstructionWork(actor, tileX, tileY, 999999f, CreativeMaterialSource.Instance);
            if (result.IsSuccess)
            {
                _feed.StructureChanges(result);
                if (result.Stage == ConstructionStage.Removed)
                {
                    this.NotifyFootprintRemoved(in result);
                }

                _orders.Drop(job, result.Footprint.AnchorX, result.Footprint.AnchorY);
            }
        }

        if (result.IsSuccess)
        {
            _feed.MarkFootprintDirty(result);
        }

        return result;
    }

    /// <summary>
    /// Gets whether the tile holds an open frame of this kind, built from its own kit, that the actor may work on: taking
    /// it up asks for no tool, for the kit may lie in the frame already.
    /// </summary>
    public bool CanTakeUpByHand(in BuildActor actor, int tileX, int tileY, StructureKind type) =>
        _building.Sites.FindFrame(actor, tileX, tileY, type).IsSuccess &&
        _building.Catalog.TryGet(type, out StructureDefinition definition) &&
        _tables.ItemRules.IsBuiltFromItsKit(type, definition.Cost);

    /// <summary>
    /// Places a blueprint and delivers what is carried, or takes up the work on an open frame of the same piece. It is the
    /// builder's work at once, or, as a further frame of one drag (<paramref name="batchPosition"/> above 0), the next but
    /// <paramref name="batchPosition"/> - 1. <paramref name="heldBack"/> says that there was no room for the order.
    /// </summary>
    public BuildMutationOutcome PlaceBlueprint(
        in BuildActor actor,
        BuildJob job,
        IMaterialSource materials,
        int tileX,
        int tileY,
        StructureKind type,
        StructureRotation rotation,
        int batchPosition,
        out bool heldBack)
    {
        heldBack = false;
        if (this.IsLockedFootprint(tileX, tileY, type, rotation))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByExistingStructure);
        }

        BuildMutationOutcome placed = _building.Sites.FindFrame(actor, tileX, tileY, type);
        bool resumes = placed.IsSuccess;
        if (!resumes && FarmingRules.IsFarmStructure(type) && this.PlotGate?.Invoke(actor.ActorId, type, tileX, tileY) is BuildOutcomeCode refused and not BuildOutcomeCode.Ok)
        {
            return BuildMutationOutcome.Fail(refused);
        }

        int anchorX = resumes ? placed.Footprint.AnchorX : tileX;
        int anchorY = resumes ? placed.Footprint.AnchorY : tileY;
        if (batchPosition == 0 ? !_orders.Fits(job, anchorX, anchorY) : !BuildOrders.FitsBehind(job, anchorX, anchorY))
        {
            heldBack = true;
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByConstructionSite);
        }

        if (!resumes)
        {
            placed = _building.Sites.PlaceBlueprint(actor, tileX, tileY, type, rotation);
            if (!placed.IsSuccess)
            {
                return placed;
            }

            // A new frame: what was told of one that stood here says nothing about it.
            job.Told.Forget(placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        }

        BuildMutationOutcome delivered = _building.Sites.DeliverMaterials(actor, materials, placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        if (!resumes && FrameLimit.IsOneTooMany(_building.Ledger, placed.Footprint.AnchorX, placed.Footprint.AnchorY))
        {
            _building.Sites.Withdraw(placed.Footprint.AnchorX, placed.Footprint.AnchorY);
            heldBack = true;
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        if (batchPosition == 0)
        {
            _orders.Take(job, BuildJobKind.Construct, placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        }
        else
        {
            BuildOrders.QueueBehind(job, batchPosition - 1, placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        }

        _feed.MarkFootprintDirty(placed);
        if (job.IsConstructing(placed.Footprint.AnchorX, placed.Footprint.AnchorY))
        {
            _feed.SiteProgress(job, placed.Footprint.AnchorX, placed.Footprint.AnchorY, force: true);
        }
        else
        {
            _feed.SiteState(placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        }

        return delivered.IsSuccess ? delivered : placed;
    }

    /// <summary>Tells a builder that an order nobody waits for was refused.</summary>
    public void Refuse(ulong connectionId, BuildOutcomeCode code) =>
        _pauses.Refuse(connectionId, BuildMutationOutcome.Fail(code).ToOpStatus());

    /// <summary>
    /// Cancels the blueprint under the tile (refunding delivered materials), or starts deconstructing the structure there
    /// (the first tick of work validates ownership and reach; the job then continues every tick).
    /// </summary>
    public BuildMutationOutcome Demolish(in BuildActor actor, BuildJob job, IMaterialSource materials, int tileX, int tileY, float firstTickWork)
    {
        if (this.Grounds?.IsLocked(tileX, tileY) == true)
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        BuildMutationOutcome result;
        if (_building.Ledger.TryGetSiteAt(tileX, tileY, out int anchorX, out int anchorY, out ConstructionSite site))
        {
            StructureKind siteType = site.Type;
            result = _building.Sites.CancelBlueprint(actor, tileX, tileY, materials);
            if (result.IsSuccess)
            {
                _feed.Change(anchorX, anchorY, siteType, StructureRotation.North, ConstructionStage.Removed, result.Footprint.Width, result.Footprint.Height, 0f, isDeconstruction: false);
                _orders.Drop(job, anchorX, anchorY);
            }
        }
        else if (!_orders.Fits(job, tileX, tileY))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByConstructionSite);
        }
        else
        {
            StructureKind type = _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) ? tile.Type : StructureKind.None;
            result = _building.Upkeep.ApplyDeconstructionWork(actor, tileX, tileY, firstTickWork, materials);
            if (result.IsSuccess && result.Stage == ConstructionStage.Removed)
            {
                _feed.StructureChanges(result);
                this.NotifyFootprintRemoved(in result);
                _orders.Drop(job, result.Footprint.AnchorX, result.Footprint.AnchorY);
            }
            else if (result.IsSuccess)
            {
                _orders.Take(job, BuildJobKind.Deconstruct, result.Footprint.AnchorX, result.Footprint.AnchorY);
                _feed.DeconstructionProgress(job, in result, type);
            }
        }

        if (result.IsSuccess)
        {
            _feed.MarkFootprintDirty(result);
        }

        return result;
    }

    /// <summary>
    /// Starts or applies one tick of repair work on an owned damaged structure (ADR-046).
    /// </summary>
    public BuildMutationOutcome Repair(in BuildActor actor, BuildJob job, int tileX, int tileY, float firstTickWork)
    {
        if (this.Grounds?.IsLocked(tileX, tileY) == true)
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        if (!_orders.Fits(job, tileX, tileY))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByConstructionSite);
        }

        BuildMutationOutcome result = _building.Upkeep.ApplyRepairWork(actor, tileX, tileY, firstTickWork);
        if (result.IsSuccess)
        {
            _feed.MarkFootprintDirty(result);
            _feed.StructureChanges(result);
            if (result.Progress < 1f)
            {
                _orders.Take(job, BuildJobKind.Repair, result.Footprint.AnchorX, result.Footprint.AnchorY);
            }
            else if (job.Kind == BuildJobKind.Repair && job.TileX == result.Footprint.AnchorX && job.TileY == result.Footprint.AnchorY)
            {
                _orders.Next(job);
            }
        }

        return result;
    }

    /// <summary>
    /// Uninstalls a <see cref="StructureDefinition.Minifiable"/> structure in place, restoring any covered floor
    /// and refunding 100% of its material cost (ADR-046).
    /// </summary>
    public BuildMutationOutcome Uninstall(
        in BuildActor actor,
        BuildJob job,
        IMaterialSource materials,
        int tileX,
        int tileY,
        out StructureKind uninstalledType)
    {
        if (this.Grounds?.IsLocked(tileX, tileY) == true)
        {
            uninstalledType = StructureKind.None;
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        BuildMutationOutcome result = _building.Upkeep.TryUninstallStructure(actor, tileX, tileY, materials, out uninstalledType);
        if (result.IsSuccess)
        {
            _feed.MarkFootprintDirty(result);
            _feed.StructureChanges(result);
            this.NotifyFootprintRemoved(in result);
            _orders.Drop(job, result.Footprint.AnchorX, result.Footprint.AnchorY);
        }

        return result;
    }

    /// <summary>Advances automatic open/close timers for doors near alive authorized players (ADR-046 D4).</summary>
    public void StepDoors(ReadOnlySpan<DoorActor> actors, Func<int, int, bool> isTileBlocked, Func<int, int, bool>? isHostileNearDoor = null) =>
        _doorAutomation.StepTick(_chunkWorld.Buildings, _building.Ledger, _permissions, _building.Catalog, _tileSize, actors, isTileBlocked, _onDoorChanged, isHostileNearDoor);

    /// <summary>Temporarily suppresses auto-open after a player manually closes a door.</summary>
    public void SuppressDoorAutoOpen(int tileX, int tileY) => _doorAutomation.SuppressAutoOpen(tileX, tileY);

    /// <summary>Marks or clears an open-sky no-roof zone at the tile after ownership verification (ADR-046).</summary>
    public BuildOutcomeCode SetNoRoof(in BuildActor actor, int tileX, int tileY, bool noRoof)
    {
        BuildOutcomeCode right = _building.Rights.JudgeRoofMark(actor, tileX, tileY);
        if (right != BuildOutcomeCode.Ok)
        {
            return right;
        }

        if (_chunkWorld.Buildings.SetNoRoof(tileX, tileY, noRoof))
        {
            _feed.MarkFootprintDirty(new BuildMutationOutcome(BuildOutcomeCode.Ok, ConstructionStage.Complete, Footprint.Tile(tileX, tileY), 1f));
            _feed.Tile(tileX, tileY);
        }

        return BuildOutcomeCode.Ok;
    }

    /// <summary>
    /// Inflicts monster siege or trap trigger damage against a player structure; generated faction settlement
    /// structures are always skipped with <see cref="BuildOutcomeCode.ProtectedSettlement"/> (ADR-046 D4).
    /// </summary>
    public BuildOutcomeCode DamageStructureFromMonster(int tileX, int tileY, float damage)
    {
        if (_building.Rights.IsFactionProtected(tileX, tileY))
        {
            return BuildOutcomeCode.ProtectedSettlement;
        }

        if (!this.TryBeginStrike(tileX, tileY, damage, out DefenceBattle? battle, out DefenceRuin? ruin, out int anchorX, out int anchorY))
        {
            return BuildOutcomeCode.PermissionDenied;
        }

        _groundDrops.Position = new Vector2((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        BuildMutationOutcome result = _building.Raids.ApplyDamage(tileX, tileY, damage, battle is null ? _groundDrops : NoOpMaterialSink.Instance);
        this.EndStrike(in result, battle, ruin, anchorX, anchorY);
        if (result.IsSuccess)
        {
            _feed.MarkFootprintDirty(result);
            _feed.StructureChanges(result, isDamaged: true);
            if (result.Stage == ConstructionStage.Removed)
            {
                _feed.Change(result.Footprint.AnchorX, result.Footprint.AnchorY, StructureKind.None, StructureRotation.North, ConstructionStage.Removed, result.Footprint.Width, result.Footprint.Height, 0f, isDeconstruction: true);
                this.NotifyFootprintRemoved(in result);
            }
        }

        return result.Code;
    }

    /// <summary>Checks whether a non-destroyed spike trap stands on the tile and outputs its damage.</summary>
    public bool TryGetTrapDamage(int tileX, int tileY, out float trapDamage)
    {
        if (_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) &&
            st.IsOccupied &&
            !st.IsDestroyed &&
            st.Type == StructureKind.SpikeTrap &&
            _building.Catalog.TryGet(st.Type, out StructureDefinition def) &&
            def.TrapDamage > 0f)
        {
            trapDamage = def.TrapDamage;
            return true;
        }

        trapDamage = 0f;
        return false;
    }

    /// <summary>Gets the builder work done in <paramref name="seconds"/>.</summary>
    public float WorkFor(float seconds) => _building.Catalog.Rules.BuilderWorkPerSecond * seconds;

    /// <summary>Gets the builder work done in one tick at <paramref name="tickRate"/> ticks per second.</summary>
    public float WorkPerTick(int tickRate) => _building.Catalog.Rules.BuilderWorkPerSecond / tickRate;

    /// <summary>
    /// Advances one player's construction, deconstruction, or repair job by <paramref name="work"/>; returns whether
    /// the work was applied (a paused or failed job does no work).
    /// </summary>
    public bool StepJob(BuildJob job, in BuildActor actor, IMaterialSource materials, float work, ulong connectionId) => job.Kind switch
    {
        BuildJobKind.Construct => this.AdvanceConstruction(job, actor, materials, job.TileX, job.TileY, work, connectionId),
        BuildJobKind.Deconstruct => this.AdvanceDeconstruction(job, actor, materials, job.TileX, job.TileY, work),
        BuildJobKind.Repair => this.AdvanceRepair(job, actor, job.TileX, job.TileY, work),
        BuildJobKind.None => false,
        _ => false,
    };

    /// <summary>
    /// Damages a structure by a player's tool strike and drops a fraction of its materials when it is destroyed. A piece
    /// the player may not change is refused and left as it was (ADR-136 D2); so is a tile a base defence battle holds.
    /// The blow is judged here, once; a blow without damage (too weak a tool) is judged all the same.
    /// </summary>
    /// <returns><see cref="BuildOutcomeCode.PermissionDenied"/> or <see cref="BuildOutcomeCode.ProtectedSettlement"/> when refused.</returns>
    public BuildOutcomeCode DamageStructure(in BuildActor actor, int tileX, int tileY, float damage, bool dropRefund = true)
    {
        BuildOutcomeCode right = _building.Rights.JudgeBlow(actor, tileX, tileY);
        if (right != BuildOutcomeCode.Ok || damage <= 0f)
        {
            return right;
        }

        _groundDrops.Position = new Vector2((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        if (!this.TryBeginStrike(tileX, tileY, damage, out DefenceBattle? battle, out DefenceRuin? ruin, out int anchorX, out int anchorY))
        {
            return BuildOutcomeCode.Ok;
        }

        IMaterialSink sink = dropRefund && battle is null ? _groundDrops : NoOpMaterialSink.Instance;
        BuildMutationOutcome result = _building.Raids.ApplyDamage(tileX, tileY, damage, sink);
        this.EndStrike(in result, battle, ruin, anchorX, anchorY);
        if (result.IsSuccess)
        {
            _feed.MarkFootprintDirty(result);
            _feed.StructureChanges(result, isDamaged: true);
            if (result.Stage == ConstructionStage.Removed)
            {
                // Clears a deconstruction bar that may be showing on the destroyed structure.
                _feed.Change(result.Footprint.AnchorX, result.Footprint.AnchorY, StructureKind.None, StructureRotation.North, ConstructionStage.Removed, result.Footprint.Width, result.Footprint.Height, 0f, isDeconstruction: true);
                this.NotifyFootprintRemoved(in result);
            }
        }

        return result.Code;
    }

    /// <summary>Gets the delta revision of the chunk holding the tile (0 when unmodified).</summary>
    public uint ChunkRevision(int tileX, int tileY) =>
        _chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) && delta is not null
            ? delta.Revision
            : 0U;

    internal static ulong OwnerIdOf(Guid characterId) => StructureOwners.OwnerIdOf(characterId);

    // A kit goes up by hand: a frame that costs nothing but its own kit asks for no tool.
    private BuildActor Equipped(in BuildActor actor, ConstructionSite site) =>
        _building.Catalog.TryGet(site.Type, out StructureDefinition definition) &&
        _tables.ItemRules.IsBuiltFromItsKit(site.Type, definition.Cost)
            ? actor with { ToolTier = byte.MaxValue }
            : actor;

    // What lies on a site for an item its piece no longer costs is laid beside it, where the one at work can take it.
    private void Settle(in BuildActor actor, int anchorX, int anchorY)
    {
        _groundDrops.Position = new Vector2((anchorX + 0.5f) * _tileSize, (anchorY + 0.5f) * _tileSize);
        if (_building.Sites.SettleSite(actor, anchorX, anchorY, _groundDrops))
        {
            _feed.MarkTileDirty(anchorX, anchorY);
        }
    }

    private bool AdvanceConstruction(BuildJob job, in BuildActor actor, IMaterialSource materials, int jx, int jy, float work, ulong connectionId)
    {
        // A replacement ordered before the battle waits while its old structure lies broken (ADR-096 D4).
        if (this.Grounds?.IsLocked(jx, jy) == true)
        {
            return false;
        }

        BuildActor builder = actor;
        if (_building.Ledger.TryGetSiteAt(jx, jy, out _, out _, out ConstructionSite site))
        {
            builder = this.Equipped(in actor, site);
        }

        this.Settle(in actor, jx, jy);
        if (site is { Stage: ConstructionStage.Blueprint })
        {
            BuildMutationOutcome delivered = _building.Sites.DeliverMaterials(actor, materials, jx, jy);
            if (delivered.IsSuccess)
            {
                _feed.MarkFootprintDirty(delivered);
            }
        }

        BuildMutationOutcome result = _building.Sites.ApplyConstructionWork(builder, jx, jy, work, materials);
        if (result.IsSuccess && result.Stage == ConstructionStage.Complete)
        {
            _feed.MarkFootprintDirty(result);
            _feed.StructureChanges(result);
            _feed.Change(result.Footprint.AnchorX, result.Footprint.AnchorY, StructureKind.None, StructureRotation.North, ConstructionStage.Removed, result.Footprint.Width, result.Footprint.Height, 1f, isDeconstruction: false);
            if (_chunkWorld.Buildings.TryGetStructure(result.Footprint.AnchorX, result.Footprint.AnchorY, out StructureTile built))
            {
                _onStructureCompleted?.Invoke(result.Footprint.AnchorX, result.Footprint.AnchorY, built.Type);
            }

            _orders.Next(job);
            return true;
        }

        if (result.IsSuccess)
        {
            _feed.MarkFootprintDirty(result);
            job.Told.Forget(jx, jy);
        }
        else if (!BuildPauses.Holds(result.Code))
        {
            _orders.Next(job);
            return false;
        }
        else
        {
            _pauses.Note(job, connectionId, result.Code);
        }

        _feed.SiteProgress(job, jx, jy, force: false);
        return result.IsSuccess;
    }

    private bool AdvanceDeconstruction(BuildJob job, in BuildActor actor, IMaterialSource materials, int jx, int jy, float work)
    {
        StructureKind type = _chunkWorld.Buildings.TryGetStructure(jx, jy, out StructureTile tile) ? tile.Type : StructureKind.None;
        BuildMutationOutcome result = _building.Upkeep.ApplyDeconstructionWork(actor, jx, jy, work, materials);
        if (result.IsSuccess && result.Stage == ConstructionStage.Removed)
        {
            _feed.MarkFootprintDirty(result);
            _feed.StructureChanges(result);
            _feed.Change(result.Footprint.AnchorX, result.Footprint.AnchorY, type, StructureRotation.North, ConstructionStage.Removed, result.Footprint.Width, result.Footprint.Height, 1f, isDeconstruction: true);
            this.NotifyFootprintRemoved(in result);
            _orders.Next(job);
            return true;
        }

        if (result.IsSuccess)
        {
            _feed.DeconstructionProgress(job, in result, type);
        }
        else if (!BuildPauses.Holds(result.Code))
        {
            _feed.Change(jx, jy, type, StructureRotation.North, ConstructionStage.Removed, 1, 1, 0f, isDeconstruction: true);
            _orders.Next(job);
        }

        return result.IsSuccess;
    }

    private bool AdvanceRepair(BuildJob job, in BuildActor actor, int jx, int jy, float work)
    {
        BuildMutationOutcome result = _building.Upkeep.ApplyRepairWork(actor, jx, jy, work);
        if (result.IsSuccess)
        {
            _feed.MarkFootprintDirty(result);
            _feed.StructureChanges(result);
            if (result.Progress >= 1f)
            {
                _orders.Next(job);
            }

            return true;
        }

        if (!BuildPauses.Holds(result.Code))
        {
            _orders.Next(job);
        }

        return false;
    }

    /// <summary>
    /// Builds a structure broken in a battle again and tells clients about it (ADR-096 D4). Who follows footprints hears
    /// of it only with <paramref name="followFootprint"/>.
    /// </summary>
    public bool Restore(int anchorX, int anchorY, DefenceRuin ruin, bool followFootprint)
    {
        if (!_building.Raids.TryRestoreRuin(ruin, _building.Catalog.Rules.Defence.RestoreDurabilityFraction))
        {
            return false;
        }

        BuildMutationOutcome restored = new(BuildOutcomeCode.Ok, ConstructionStage.Complete, ruin.Footprint, 1f);
        _feed.MarkFootprintDirty(in restored, followFootprint);
        _feed.StructureChanges(in restored);
        _onStructureCompleted?.Invoke(anchorX, anchorY, ruin.Type);
        return true;
    }

    private bool IsLockedFootprint(int tileX, int tileY, StructureKind type, StructureRotation rotation)
    {
        if (this.Grounds is not { HasLocks: true } grounds || !_building.Catalog.TryGet(type, out StructureDefinition definition))
        {
            return false;
        }

        (int width, int height) = definition.GetFootprint(rotation);
        foreach ((int x, int y) in new Footprint(tileX, tileY, width, height))
        {
            if (grounds.IsLocked(x, y))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Before damage: refuses a locked tile and a chest of a plot under attack, and describes the structure the hit is
    /// about to destroy so it can be built again.
    /// </summary>
    private bool TryBeginStrike(int tileX, int tileY, float damage, out DefenceBattle? battle, out DefenceRuin? ruin, out int anchorX, out int anchorY)
    {
        battle = null;
        ruin = null;
        anchorX = tileX;
        anchorY = tileY;
        if (this.Grounds is not { } grounds)
        {
            return true;
        }

        if (grounds.IsLocked(tileX, tileY))
        {
            return false;
        }

        battle = grounds.PlotAt(tileX, tileY);
        if (battle is null || !_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile))
        {
            return true;
        }

        // ADR-096 D4: chests never break in a battle.
        if (SiegeRules.NeverBreaks(tile.Type))
        {
            return false;
        }

        if (damage >= tile.CurrentDurability && SiegeRules.IsRebuilt(tile.Type))
        {
            _ = _building.Raids.TryCaptureRuin(tileX, tileY, out anchorX, out anchorY, out ruin);
        }

        return true;
    }

    private void EndStrike(in BuildMutationOutcome result, DefenceBattle? battle, DefenceRuin? ruin, int anchorX, int anchorY)
    {
        if (battle is not null && ruin is not null && result.IsSuccess && result.Stage == ConstructionStage.Removed)
        {
            this.Grounds!.Record(battle, anchorX, anchorY, ruin);
        }
    }

    private void HandleAutoDoorChanged(int tileX, int tileY)
    {
        _feed.MarkTileDirty(tileX, tileY);
        _feed.Tile(tileX, tileY);
    }

    private void NotifyFootprintRemoved(in BuildMutationOutcome result)
    {
        if (_onStructureRemoved is not { } callback)
        {
            return;
        }

        foreach ((int x, int y) in result.Footprint)
        {
            callback(x, y);
        }
    }

    /// <summary><see cref="IMaterialSink"/> that drops materials as ground loot at <see cref="Position"/>.</summary>
    private sealed class GroundDropSink(ConstructionService owner, Action<Vector2, ItemSlot> spawnGroundLoot) : IMaterialSink
    {
        public Vector2 Position { get; set; }

        public void Add(string itemId, int quantity)
        {
            if (quantity > 0 && owner.TryResolveItemId(itemId, out uint id, out _))
            {
                spawnGroundLoot(this.Position, new ItemSlot(id, quantity));
            }
        }
    }

    private sealed class NoOpMaterialSink : IMaterialSink
    {
        public static readonly NoOpMaterialSink Instance = new();

        public void Add(string itemId, int quantity)
        {
        }
    }

    private sealed class CreativeMaterialSource : IMaterialSource
    {
        public static readonly CreativeMaterialSource Instance = new();

        public int CountOf(string itemId) => int.MaxValue;

        public int Take(string itemId, int quantity) => quantity;

        public void Add(string itemId, int quantity)
        {
        }
    }
}
