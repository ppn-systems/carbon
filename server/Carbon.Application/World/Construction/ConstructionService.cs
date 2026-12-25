// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Replication;
using Carbon.Items.Catalog;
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
using Carbon.Application.World.Replication.Messages;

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
    private readonly Func<ItemRules> _itemRules;
    private readonly OutboundTickBuffer _outbound;
    private readonly HashSet<long> _dirtyChunks;
    private readonly Func<int, int, (int Offset, int Count)> _appendTileRecipients;
    private readonly GroundDropSink _groundDrops;
    private readonly Action<int, int, StructureTile> _onDoorChanged;
    private Action<int, int>? _onStructureRemoved;
    private Action<int, int, StructureKind>? _onStructureCompleted;

    /// <summary>Initializes a new instance of the <see cref="ConstructionService"/> class.</summary>
    public ConstructionService(
        ChunkWorld2D chunkWorld,
        StructureCatalog catalog,
        Func<int, int, bool> isPlayerOnTile,
        WorldSimulation simulation,
        float tileSize,
        Func<ItemRules> itemRules,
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
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _dirtyChunks = dirtyChunks ?? throw new ArgumentNullException(nameof(dirtyChunks));
        _appendTileRecipients = appendTileRecipients ?? throw new ArgumentNullException(nameof(appendTileRecipients));
        _groundDrops = new GroundDropSink(this, spawnGroundLoot ?? throw new ArgumentNullException(nameof(spawnGroundLoot)));
        _onDoorChanged = this.HandleAutoDoorChanged;
    }

    /// <summary>Gets or sets the plots under attack, whose structures break without drops and come back (ADR-096).</summary>
    public DefenceGrounds? Grounds { get; set; }

    /// <summary>Gets or sets who may refuse a new farm plot: owner id and tile (ADR-103 D1).</summary>
    public Func<ulong, StructureKind, int, int, BuildOutcomeCode>? PlotGate { get; set; }

    /// <summary>Gets or sets who hears every changed footprint: anchor tile and size.</summary>
    public Action<int, int, int, int>? FootprintChanged { get; set; }

    /// <summary>Judges whether the actor may change the structure on the tile (ADR-136 D1).</summary>
    public BuildOutcomeCode JudgeStructure(in BuildActor actor, int tileX, int tileY) => _building.JudgeStructure(actor, tileX, tileY);

    /// <summary>Gets whether the tile carries a village structure.</summary>
    public bool IsFactionProtected(int tileX, int tileY) => _building.IsFactionProtected(tileX, tileY);

    /// <summary>Gets the structure definitions used by the server.</summary>
    public StructureCatalog Catalog => _building.Catalog;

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
        if (_itemRules().ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? entry))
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
        byte toolTier = isCreative ? byte.MaxValue : _itemRules().GetBestBuildToolTier(inventory);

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

        BuildMutationOutcome placed = _building.PlaceBlueprint(actor, tileX, tileY, type, rotation);
        if (!placed.IsSuccess)
        {
            return placed;
        }

        _ = _building.DeliverMaterials(actor, CreativeMaterialSource.Instance, placed.AnchorX, placed.AnchorY);
        BuildMutationOutcome completed = _building.ApplyConstructionWork(actor, placed.AnchorX, placed.AnchorY, 999999f);
        BuildMutationOutcome finalResult = completed.IsSuccess ? completed : placed;
        this.MarkFootprintDirty(finalResult);
        this.QueueFootprintStructureChanges(finalResult);
        if (completed.Stage == ConstructionStage.Complete)
        {
            this.QueueConstructionChange(finalResult.AnchorX, finalResult.AnchorY, type, rotation, ConstructionStage.Removed, finalResult.Width, finalResult.Height, 1f, isDeconstruction: false);
            _onStructureCompleted?.Invoke(finalResult.AnchorX, finalResult.AnchorY, type);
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
            result = _building.CancelBlueprint(actor, tileX, tileY, CreativeMaterialSource.Instance);
            if (result.IsSuccess)
            {
                this.QueueConstructionChange(anchorX, anchorY, siteType, StructureRotation.North, ConstructionStage.Removed, result.Width, result.Height, 0f, isDeconstruction: false);
                if (job.IsConstructing(anchorX, anchorY))
                {
                    job.Kind = BuildJobKind.None;
                }
            }
        }
        else
        {
            result = _building.ApplyDeconstructionWork(actor, tileX, tileY, 999999f, CreativeMaterialSource.Instance);
            if (result.IsSuccess)
            {
                this.QueueFootprintStructureChanges(result);
                if (result.Stage == ConstructionStage.Removed)
                {
                    this.NotifyFootprintRemoved(in result);
                }

                if (job.Kind != BuildJobKind.None && job.TileX == result.AnchorX && job.TileY == result.AnchorY)
                {
                    job.Kind = BuildJobKind.None;
                }
            }
        }

        if (result.IsSuccess)
        {
            this.MarkFootprintDirty(result);
        }

        return result;
    }

    /// <summary>Places a blueprint, makes it the builder's job (or queues it behind an active build job) and delivers carried materials.</summary>
    public BuildMutationOutcome PlaceBlueprint(
        in BuildActor actor,
        BuildJob job,
        IMaterialSource materials,
        int tileX,
        int tileY,
        StructureKind type,
        StructureRotation rotation,
        bool queueBehindActiveJob = false)
    {
        if (this.IsLockedFootprint(tileX, tileY, type, rotation))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByExistingStructure);
        }

        if (FarmingRules.IsFarmStructure(type) && this.PlotGate?.Invoke(actor.ActorId, type, tileX, tileY) is BuildOutcomeCode refused and not BuildOutcomeCode.Ok)
        {
            return BuildMutationOutcome.Fail(refused);
        }

        BuildMutationOutcome placed = _building.PlaceBlueprint(actor, tileX, tileY, type, rotation);
        if (!placed.IsSuccess)
        {
            return placed;
        }

        if (queueBehindActiveJob && job.Kind == BuildJobKind.Construct)
        {
            job.EnqueuePendingSite(placed.AnchorX, placed.AnchorY);
        }
        else
        {
            this.StartJob(job, BuildJobKind.Construct, placed.AnchorX, placed.AnchorY);
        }

        BuildMutationOutcome delivered = _building.DeliverMaterials(actor, materials, placed.AnchorX, placed.AnchorY);
        this.MarkFootprintDirty(placed);
        if (job.IsConstructing(placed.AnchorX, placed.AnchorY))
        {
            this.PushSiteProgress(job, placed.AnchorX, placed.AnchorY, force: true);
        }
        else if (_building.Ledger.TryGetSiteAt(placed.AnchorX, placed.AnchorY, out int ax, out int ay, out ConstructionSite site) &&
                 _building.Catalog.TryGet(site.Type, out StructureDefinition def))
        {
            float progress = def.WorkAmount > 0f ? site.WorkDone / def.WorkAmount : 0f;
            this.QueueConstructionChange(ax, ay, site.Type, site.Rotation, site.Stage, site.Width, site.Height, progress, isDeconstruction: false);
        }

        return delivered.IsSuccess ? delivered : placed;
    }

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
            result = _building.CancelBlueprint(actor, tileX, tileY, materials);
            if (result.IsSuccess)
            {
                this.QueueConstructionChange(anchorX, anchorY, siteType, StructureRotation.North, ConstructionStage.Removed, result.Width, result.Height, 0f, isDeconstruction: false);
                if (job.IsConstructing(anchorX, anchorY))
                {
                    job.Kind = BuildJobKind.None;
                }
            }
        }
        else
        {
            StructureKind type = _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) ? tile.Type : StructureKind.None;
            result = _building.ApplyDeconstructionWork(actor, tileX, tileY, firstTickWork, materials);
            if (result.IsSuccess && result.Stage == ConstructionStage.Removed)
            {
                this.QueueFootprintStructureChanges(result);
                this.NotifyFootprintRemoved(in result);
            }
            else if (result.IsSuccess)
            {
                this.StartJob(job, BuildJobKind.Deconstruct, result.AnchorX, result.AnchorY);
                this.PushDeconstructionProgress(job, in result, type);
            }
        }

        if (result.IsSuccess)
        {
            this.MarkFootprintDirty(result);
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

        BuildMutationOutcome result = _building.ApplyRepairWork(actor, tileX, tileY, firstTickWork);
        if (result.IsSuccess)
        {
            this.MarkFootprintDirty(result);
            this.QueueFootprintStructureChanges(result);
            if (result.Progress < 1f)
            {
                this.StartJob(job, BuildJobKind.Repair, result.AnchorX, result.AnchorY);
            }
            else if (job.Kind == BuildJobKind.Repair && job.TileX == result.AnchorX && job.TileY == result.AnchorY)
            {
                job.Kind = BuildJobKind.None;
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

        BuildMutationOutcome result = _building.TryUninstallStructure(actor, tileX, tileY, materials, out uninstalledType);
        if (result.IsSuccess)
        {
            this.MarkFootprintDirty(result);
            this.QueueFootprintStructureChanges(result);
            this.NotifyFootprintRemoved(in result);
            if (job.Kind != BuildJobKind.None && job.TileX == result.AnchorX && job.TileY == result.AnchorY)
            {
                job.Kind = BuildJobKind.None;
            }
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
        BuildOutcomeCode right = _building.JudgeStructure(actor, tileX, tileY);
        if (right != BuildOutcomeCode.Ok)
        {
            return right;
        }

        if (_chunkWorld.Buildings.SetNoRoof(tileX, tileY, noRoof))
        {
            _ = _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));
            this.FootprintChanged?.Invoke(tileX, tileY, 1, 1);
        }

        return BuildOutcomeCode.Ok;
    }

    /// <summary>
    /// Inflicts monster siege or trap trigger damage against a player structure; generated faction settlement
    /// structures are always skipped with <see cref="BuildOutcomeCode.ProtectedSettlement"/> (ADR-046 D4).
    /// </summary>
    public BuildOutcomeCode DamageStructureFromMonster(int tileX, int tileY, float damage)
    {
        if (_building.IsFactionProtected(tileX, tileY))
        {
            return BuildOutcomeCode.ProtectedSettlement;
        }

        if (!this.TryBeginStrike(tileX, tileY, damage, out DefenceBattle? battle, out DefenceRuin? ruin, out int anchorX, out int anchorY))
        {
            return BuildOutcomeCode.PermissionDenied;
        }

        _groundDrops.Position = new Vector2((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        BuildMutationOutcome result = _building.ApplyDamage(tileX, tileY, damage, battle is null ? _groundDrops : NoOpMaterialSink.Instance);
        this.EndStrike(in result, battle, ruin, anchorX, anchorY);
        if (result.IsSuccess)
        {
            this.MarkFootprintDirty(result);
            this.QueueFootprintStructureChanges(result, isDamaged: true);
            if (result.Stage == ConstructionStage.Removed)
            {
                this.QueueConstructionChange(result.AnchorX, result.AnchorY, StructureKind.None, StructureRotation.North, ConstructionStage.Removed, result.Width, result.Height, 0f, isDeconstruction: true);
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
    public bool StepJob(BuildJob job, in BuildActor actor, IMaterialSource materials, float work) => job.Kind switch
    {
        BuildJobKind.Construct => this.AdvanceConstruction(job, actor, materials, job.TileX, job.TileY, work),
        BuildJobKind.Deconstruct => this.AdvanceDeconstruction(job, actor, materials, job.TileX, job.TileY, work),
        BuildJobKind.Repair => this.AdvanceRepair(job, actor, job.TileX, job.TileY, work),
        BuildJobKind.None => false,
        _ => false,
    };

    /// <summary>
    /// Damages a structure by a player's tool strike and drops a fraction of its materials when it is destroyed. A piece
    /// the player may not change is refused and left as it was (ADR-136 D2); so is a tile a base defence battle holds.
    /// </summary>
    /// <returns><see cref="BuildOutcomeCode.PermissionDenied"/> or <see cref="BuildOutcomeCode.ProtectedSettlement"/> when refused.</returns>
    public BuildOutcomeCode DamageStructure(in BuildActor actor, int tileX, int tileY, float damage, bool dropRefund = true)
    {
        BuildOutcomeCode right = _building.JudgeStructure(actor, tileX, tileY);
        if (right != BuildOutcomeCode.Ok)
        {
            return right;
        }

        _groundDrops.Position = new Vector2((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        if (!this.TryBeginStrike(tileX, tileY, damage, out DefenceBattle? battle, out DefenceRuin? ruin, out int anchorX, out int anchorY))
        {
            return BuildOutcomeCode.Ok;
        }

        IMaterialSink sink = dropRefund && battle is null ? _groundDrops : NoOpMaterialSink.Instance;
        BuildMutationOutcome result = _building.ApplyPlayerDamage(actor, tileX, tileY, damage, sink);
        this.EndStrike(in result, battle, ruin, anchorX, anchorY);
        if (result.IsSuccess)
        {
            this.MarkFootprintDirty(result);
            this.QueueFootprintStructureChanges(result, isDamaged: true);
            if (result.Stage == ConstructionStage.Removed)
            {
                // Clears a deconstruction bar that may be showing on the destroyed structure.
                this.QueueConstructionChange(result.AnchorX, result.AnchorY, StructureKind.None, StructureRotation.North, ConstructionStage.Removed, result.Width, result.Height, 0f, isDeconstruction: true);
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

    /// <summary>
    /// A paused job resumes on its own: the builder walked away, still lacks materials, lacks a tool, or someone
    /// stands in the frame.
    /// </summary>
    private static bool IsPausedJob(BuildOutcomeCode code) =>
        code is BuildOutcomeCode.OutOfReach or BuildOutcomeCode.MaterialsNotDelivered or
            BuildOutcomeCode.ToolTierTooLow or BuildOutcomeCode.BlockedByEntity;

    /// <summary>Replaces the build job. A deconstruction that is abandoned clears its progress bar on clients.</summary>
    private void StartJob(BuildJob job, BuildJobKind kind, int anchorX, int anchorY)
    {
        if (job.Kind == BuildJobKind.Deconstruct &&
            (kind != BuildJobKind.Deconstruct || job.TileX != anchorX || job.TileY != anchorY))
        {
            this.QueueConstructionChange(job.TileX, job.TileY, StructureKind.None, StructureRotation.North, ConstructionStage.Removed, 1, 1, 0f, isDeconstruction: true);
        }

        job.Kind = kind;
        job.TileX = anchorX;
        job.TileY = anchorY;
        job.LastPushedBucket = -1;
        job.LastPushedStage = ConstructionStage.None;
    }

    private bool AdvanceConstruction(BuildJob job, in BuildActor actor, IMaterialSource materials, int jx, int jy, float work)
    {
        // A replacement ordered before the battle waits while its old structure lies broken (ADR-096 D4).
        if (this.Grounds?.IsLocked(jx, jy) == true)
        {
            return false;
        }

        if (_building.Ledger.TryGetSiteAt(jx, jy, out _, out _, out ConstructionSite site) && site.Stage == ConstructionStage.Blueprint)
        {
            BuildMutationOutcome delivered = _building.DeliverMaterials(actor, materials, jx, jy);
            if (delivered.IsSuccess)
            {
                this.MarkFootprintDirty(delivered);
            }
        }

        BuildMutationOutcome result = _building.ApplyConstructionWork(actor, jx, jy, work, materials);
        if (result.IsSuccess && result.Stage == ConstructionStage.Complete)
        {
            this.MarkFootprintDirty(result);
            this.QueueFootprintStructureChanges(result);
            this.QueueConstructionChange(result.AnchorX, result.AnchorY, StructureKind.None, StructureRotation.North, ConstructionStage.Removed, result.Width, result.Height, 1f, isDeconstruction: false);
            if (_chunkWorld.Buildings.TryGetStructure(result.AnchorX, result.AnchorY, out StructureTile built))
            {
                _onStructureCompleted?.Invoke(result.AnchorX, result.AnchorY, built.Type);
            }

            this.AdvanceToNextQueuedSite(job);
            return true;
        }

        if (result.IsSuccess)
        {
            this.MarkFootprintDirty(result);
        }
        else if (!IsPausedJob(result.Code))
        {
            this.AdvanceToNextQueuedSite(job);
            return false;
        }

        this.PushSiteProgress(job, jx, jy, force: false);
        return result.IsSuccess;
    }

    private void AdvanceToNextQueuedSite(BuildJob job)
    {
        while (job.TryDequeuePendingSite(out int nextX, out int nextY))
        {
            if (_building.Ledger.TryGetSiteAt(nextX, nextY, out int ax, out int ay, out _))
            {
                this.StartJob(job, BuildJobKind.Construct, ax, ay);
                this.PushSiteProgress(job, ax, ay, force: true);
                return;
            }
        }

        job.Kind = BuildJobKind.None;
    }

    private bool AdvanceDeconstruction(BuildJob job, in BuildActor actor, IMaterialSource materials, int jx, int jy, float work)
    {
        StructureKind type = _chunkWorld.Buildings.TryGetStructure(jx, jy, out StructureTile tile) ? tile.Type : StructureKind.None;
        BuildMutationOutcome result = _building.ApplyDeconstructionWork(actor, jx, jy, work, materials);
        if (result.IsSuccess && result.Stage == ConstructionStage.Removed)
        {
            this.MarkFootprintDirty(result);
            this.QueueFootprintStructureChanges(result);
            this.QueueConstructionChange(result.AnchorX, result.AnchorY, type, StructureRotation.North, ConstructionStage.Removed, result.Width, result.Height, 1f, isDeconstruction: true);
            this.NotifyFootprintRemoved(in result);
            job.Kind = BuildJobKind.None;
            return true;
        }

        if (result.IsSuccess)
        {
            this.PushDeconstructionProgress(job, in result, type);
        }
        else if (!IsPausedJob(result.Code))
        {
            this.QueueConstructionChange(jx, jy, type, StructureRotation.North, ConstructionStage.Removed, 1, 1, 0f, isDeconstruction: true);
            job.Kind = BuildJobKind.None;
        }

        return result.IsSuccess;
    }

    private bool AdvanceRepair(BuildJob job, in BuildActor actor, int jx, int jy, float work)
    {
        BuildMutationOutcome result = _building.ApplyRepairWork(actor, jx, jy, work);
        if (result.IsSuccess)
        {
            this.MarkFootprintDirty(result);
            this.QueueFootprintStructureChanges(result);
            if (result.Progress >= 1f)
            {
                job.Kind = BuildJobKind.None;
            }

            return true;
        }

        if (!IsPausedJob(result.Code))
        {
            job.Kind = BuildJobKind.None;
        }

        return false;
    }

    /// <summary>Builds a structure broken in a battle again and tells clients about it (ADR-096 D4).</summary>
    public bool Restore(int anchorX, int anchorY, DefenceRuin ruin)
    {
        if (!_building.TryRestoreRuin(anchorX, anchorY, ruin, _building.Catalog.Rules.Defence.RestoreDurabilityFraction))
        {
            return false;
        }

        BuildMutationOutcome restored = new(BuildOutcomeCode.Ok, ConstructionStage.Complete, anchorX, anchorY, ruin.Width, ruin.Height, 1f);
        this.MarkFootprintDirty(in restored);
        this.QueueFootprintStructureChanges(in restored);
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
        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                if (grounds.IsLocked(tileX + dx, tileY + dy))
                {
                    return true;
                }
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
        if (tile.Type is StructureKind.WoodChest or StructureKind.CryptChest)
        {
            return false;
        }

        if (damage >= tile.CurrentDurability && tile.Type is not (StructureKind.SpikeTrap or StructureKind.GuardPost))
        {
            _ = _building.TryCaptureRuin(tileX, tileY, out anchorX, out anchorY, out ruin);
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

    private void HandleAutoDoorChanged(int tileX, int tileY, StructureTile updated)
    {
        _ = _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));
        (int offset, int count) = _appendTileRecipients(tileX, tileY);
        if (count == 0)
        {
            return;
        }

        _outbound.Pending.StructureChanges.Add(new OutboundStructureChange(
            offset,
            count,
            tileX,
            tileY,
            (byte)updated.Type,
            (byte)updated.DoorState));
    }

    /// <summary>Pushes the site's stage and progress when the stage changed or progress crossed a 10% step.</summary>
    private void PushSiteProgress(BuildJob job, int tileX, int tileY, bool force)
    {
        if (!_building.Ledger.TryGetSiteAt(tileX, tileY, out int ax, out int ay, out ConstructionSite site) ||
            !_building.Catalog.TryGet(site.Type, out StructureDefinition definition))
        {
            return;
        }

        float progress = definition.WorkAmount > 0f ? site.WorkDone / definition.WorkAmount : 0f;
        int bucket = (int)(progress * 10f);
        if (!force && bucket == job.LastPushedBucket && site.Stage == job.LastPushedStage)
        {
            return;
        }

        job.LastPushedBucket = bucket;
        job.LastPushedStage = site.Stage;
        this.QueueConstructionChange(ax, ay, site.Type, site.Rotation, site.Stage, site.Width, site.Height, progress, isDeconstruction: false);
    }

    private void PushDeconstructionProgress(BuildJob job, in BuildMutationOutcome result, StructureKind type)
    {
        int bucket = (int)(result.Progress * 10f);
        if (bucket == job.LastPushedBucket && job.LastPushedStage == ConstructionStage.Complete)
        {
            return;
        }

        job.LastPushedBucket = bucket;
        job.LastPushedStage = ConstructionStage.Complete;
        StructureRotation rotation = _building.Ledger.TryGetRecord(result.AnchorX, result.AnchorY, out StructureRecord record)
            ? record.Rotation
            : StructureRotation.North;
        this.QueueConstructionChange(result.AnchorX, result.AnchorY, type, rotation, ConstructionStage.Complete, result.Width, result.Height, result.Progress, isDeconstruction: true);
    }

    private void QueueConstructionChange(
        int anchorX,
        int anchorY,
        StructureKind type,
        StructureRotation rotation,
        ConstructionStage stage,
        int width,
        int height,
        float progress,
        bool isDeconstruction)
    {
        (int offset, int count) = _appendTileRecipients(anchorX, anchorY);
        if (count == 0)
        {
            return;
        }

        _outbound.Pending.ConstructionChanges.Add(new OutboundConstructionChange(
            offset,
            count,
            anchorX,
            anchorY,
            (byte)type,
            (byte)rotation,
            (byte)stage,
            (byte)(Math.Clamp(width, 1, 15) | (Math.Clamp(height, 1, 15) << 4)),
            Math.Clamp(progress, 0f, 1f),
            isDeconstruction));
    }

    private void NotifyFootprintRemoved(in BuildMutationOutcome result)
    {
        if (_onStructureRemoved is not { } callback)
        {
            return;
        }

        int width = Math.Max(1, result.Width);
        int height = Math.Max(1, result.Height);
        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                callback(result.AnchorX + dx, result.AnchorY + dy);
            }
        }
    }

    private void MarkFootprintDirty(in BuildMutationOutcome result)
    {
        int width = Math.Max(1, result.Width);
        int height = Math.Max(1, result.Height);
        int lastChunkX = Chunk2D.ToChunkCoord(result.AnchorX + width - 1);
        int lastChunkY = Chunk2D.ToChunkCoord(result.AnchorY + height - 1);
        for (int chunkY = Chunk2D.ToChunkCoord(result.AnchorY); chunkY <= lastChunkY; chunkY++)
        {
            for (int chunkX = Chunk2D.ToChunkCoord(result.AnchorX); chunkX <= lastChunkX; chunkX++)
            {
                _ = _dirtyChunks.Add(Chunk2D.PackKey(chunkX, chunkY));
            }
        }

        this.FootprintChanged?.Invoke(result.AnchorX, result.AnchorY, result.Width, result.Height);
    }

    private void QueueFootprintStructureChanges(in BuildMutationOutcome result, bool isDamaged = false)
    {
        for (int dy = 0; dy < result.Height; dy++)
        {
            for (int dx = 0; dx < result.Width; dx++)
            {
                int tx = result.AnchorX + dx;
                int ty = result.AnchorY + dy;
                (int offset, int count) = _appendTileRecipients(tx, ty);
                if (count == 0)
                {
                    continue;
                }

                StructureTile tile = _chunkWorld.Buildings.TryGetStructure(tx, ty, out StructureTile current) ? current : StructureTile.Empty;
                _outbound.Pending.StructureChanges.Add(new OutboundStructureChange(
                    offset,
                    count,
                    tx,
                    ty,
                    (byte)tile.Type,
                    (byte)tile.DoorState,
                    isDamaged));
            }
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
