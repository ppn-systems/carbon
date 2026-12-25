// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Building;

/// <summary>
/// Server-authoritative tile-based construction lifecycle:
/// <c>PlaceBlueprint → DeliverMaterials → Frame → ApplyConstructionWork → Complete</c>, plus cancel (100% refund),
/// deconstruction (work + partial refund) and destruction by damage (smaller drop).
/// Every mutation validates ownership, reach, terrain and footprint rules and returns a <see cref="BuildMutationOutcome"/>.
/// State lives in <see cref="BuildingGrid"/> and <see cref="ConstructionLedger"/>, which a <see cref="ChunkWorld2D"/>
/// mirrors into chunk deltas for persistence and sync. Not thread-safe: call under the world lock / on the tick thread.
/// </summary>
public sealed class ConstructionEngine
{
    private readonly BuildingGrid _grid;
    private readonly ConstructionLedger _ledger;
    private readonly StructureCatalog _catalog;
    private readonly BuildAuthority _authority;
    private readonly PlacementValidator _validator;
    private readonly Confinement _confinement;
    private readonly StructureMaintenance _maintenance;
    private readonly RoofMarkRight _roofRight;

    /// <summary>Initializes a new instance of the <see cref="ConstructionEngine"/> class.</summary>
    /// <param name="grid">Grid of completed structures.</param>
    /// <param name="ledger">Store of construction sites and ownership records.</param>
    /// <param name="catalog">Structure definitions and rules.</param>
    /// <param name="environment">Terrain, prop and entity queries.</param>
    /// <param name="permissions">Ownership policy.</param>
    public ConstructionEngine(
        BuildingGrid grid,
        ConstructionLedger ledger,
        StructureCatalog catalog,
        IConstructionEnvironment environment,
        IBuildPermissions permissions)
    {
        _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(permissions);
        _authority = new BuildAuthority(_grid, _ledger, permissions);
        _validator = new PlacementValidator(_grid, _ledger, _catalog, environment, _authority);
        _confinement = new Confinement(_grid, environment, _validator, _authority);
        _maintenance = new StructureMaintenance(_grid, _ledger, _catalog, _authority, _validator);
        _roofRight = new RoofMarkRight(_grid, _ledger, _authority);
    }

    /// <summary>Gets the structure catalog.</summary>
    public StructureCatalog Catalog => _catalog;

    /// <summary>Gets the construction site / ownership store.</summary>
    public ConstructionLedger Ledger => _ledger;

    /// <summary>
    /// Creates a service over a streamed world, persisting every change into its chunk deltas.
    /// </summary>
    /// <param name="world">The chunk world.</param>
    /// <param name="catalog">Structure definitions and rules.</param>
    /// <param name="permissions">Ownership policy.</param>
    /// <param name="isEntityAt">Optional predicate reporting live entities on a tile.</param>
    /// <returns>The service.</returns>
    public static ConstructionEngine ForWorld(
        ChunkWorld2D world,
        StructureCatalog catalog,
        IBuildPermissions permissions,
        Func<int, int, bool>? isEntityAt = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        return new ConstructionEngine(world.Buildings, world.Construction, catalog, new ChunkConstructionEnvironment(world, isEntityAt), permissions);
    }

    /// <summary>
    /// Validates a placement without mutating anything (used for client-side previews and by <see cref="PlaceBlueprint"/>).
    /// </summary>
    /// <param name="worldTileX">Anchor (top-left) world tile X.</param>
    /// <param name="worldTileY">Anchor (top-left) world tile Y.</param>
    /// <param name="type">Structure type.</param>
    /// <param name="rotation">Placement rotation.</param>
    /// <returns><see cref="BuildOutcomeCode.Ok"/> or the first violated rule.</returns>
    public BuildOutcomeCode ValidatePlacement(int worldTileX, int worldTileY, StructureKind type, StructureRotation rotation) =>
        _validator.ValidatePlacement(worldTileX, worldTileY, type, rotation, actor: null, out _);

    /// <summary>
    /// Places a validated blueprint owned by the actor. No materials are consumed yet.
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">Anchor (top-left) world tile X.</param>
    /// <param name="worldTileY">Anchor (top-left) world tile Y.</param>
    /// <param name="type">Structure type.</param>
    /// <param name="rotation">Placement rotation.</param>
    /// <returns>The result; <see cref="ConstructionStage.Blueprint"/> on success (or Frame for free structures).</returns>
    public BuildMutationOutcome PlaceBlueprint(in BuildActor actor, int worldTileX, int worldTileY, StructureKind type, StructureRotation rotation)
    {
        rotation = _validator.AdjustDoorRotation(worldTileX, worldTileY, type, rotation);
        BuildOutcomeCode code = _validator.ValidatePlacement(worldTileX, worldTileY, type, rotation, actor, out bool isReplacement);
        if (code != BuildOutcomeCode.Ok)
        {
            return BuildMutationOutcome.Fail(code);
        }

        StructureDefinition definition = this.Definition(type);
        (int width, int height) = definition.GetFootprint(rotation);
        if (!PlacementValidator.IsWithinReach(actor, worldTileX, worldTileY, width, height, _catalog.Rules.PlacementReachTiles))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.OutOfReach);
        }

        // ADR-136 D5: a site that replaces a piece is that piece's owner's from the start; an upgrade changes no owner.
        ulong owner = isReplacement && _ledger.TryGetRecord(worldTileX, worldTileY, out StructureRecord replaced) && replaced.OwnerId != 0UL
            ? replaced.OwnerId
            : actor.ActorId;
        ConstructionSite site = new(type, rotation, owner, width, height)
        {
            IsReplacement = isReplacement,
        };
        if (definition.Cost.Count == 0)
        {
            site.Stage = ConstructionStage.Frame;
        }

        _ledger.AddSite(worldTileX, worldTileY, site);
        return SiteOutcome(site, worldTileX, worldTileY, definition);
    }

    /// <summary>
    /// Moves still-missing materials from the actor's inventory into the blueprint. Partial deliveries are kept;
    /// the site becomes a <see cref="ConstructionStage.Frame"/> once every cost entry is satisfied.
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="source">The actor's inventory.</param>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <returns>The result.</returns>
    public BuildMutationOutcome DeliverMaterials(in BuildActor actor, IMaterialSource source, int worldTileX, int worldTileY)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!_validator.TryResolveSite(actor, worldTileX, worldTileY, _catalog.Rules.BuilderReachTiles, out int ax, out int ay, out ConstructionSite site, out StructureDefinition definition, out BuildMutationOutcome failure))
        {
            return failure;
        }

        if (site.Stage != ConstructionStage.Blueprint)
        {
            return SiteOutcome(site, ax, ay, definition);
        }

        int moved = 0;
        bool complete = true;
        for (int i = 0; i < definition.Cost.Count; i++)
        {
            MaterialCost cost = definition.Cost[i];
            int missing = cost.Quantity - site.GetDelivered(cost.ItemId);
            if (missing <= 0)
            {
                continue;
            }

            int taken = Math.Clamp(source.Take(cost.ItemId, missing), 0, missing);
            site.SetDelivered(cost.ItemId, site.GetDelivered(cost.ItemId) + taken);
            moved += taken;
            complete &= taken == missing;
        }

        if (moved == 0)
        {
            return new BuildMutationOutcome(BuildOutcomeCode.InsufficientMaterials, site.Stage, ax, ay, site.Width, site.Height, 0f);
        }

        if (complete)
        {
            site.Stage = ConstructionStage.Frame;
        }

        _ledger.NotifySiteChanged(ax, ay, site);
        return SiteOutcome(site, ax, ay, definition);
    }

    /// <summary>
    /// Finds the open frame of a kind on a tile that the actor may build on and reach, so that work there can be taken up
    /// again.
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="type">The piece the actor asks for.</param>
    /// <returns>The site's outcome, or <see cref="BuildOutcomeCode.NotFound"/> when there is none to take up.</returns>
    public BuildMutationOutcome FindFrame(in BuildActor actor, int worldTileX, int worldTileY, StructureKind type) =>
        _validator.TryResolveSite(actor, worldTileX, worldTileY, _catalog.Rules.PlacementReachTiles, out int ax, out int ay, out ConstructionSite site, out StructureDefinition definition, out _) &&
        site.Type == type
            ? SiteOutcome(site, ax, ay, definition)
            : BuildMutationOutcome.Fail(BuildOutcomeCode.NotFound);

    /// <summary>Takes a site away without a refund: the placement that made it is refused after all.</summary>
    /// <param name="anchorX">Anchor world tile X.</param>
    /// <param name="anchorY">Anchor world tile Y.</param>
    public void Withdraw(int anchorX, int anchorY) => _ = _ledger.RemoveSite(anchorX, anchorY);

    /// <summary>
    /// Brings a stored site in line with what its piece costs now: deliveries of items the cost no longer names are given
    /// to <paramref name="beside"/>, the rest counts.
    /// </summary>
    /// <param name="anchorX">Anchor world tile X.</param>
    /// <param name="anchorY">Anchor world tile Y.</param>
    /// <param name="beside">Receives the deliveries nobody asks for any more.</param>
    /// <returns><c>true</c> when the site changed.</returns>
    public bool SettleSite(int anchorX, int anchorY, IMaterialSink beside)
    {
        ArgumentNullException.ThrowIfNull(beside);
        if (!_ledger.TryGetSiteAt(anchorX, anchorY, out int ax, out int ay, out ConstructionSite site) ||
            !_catalog.TryGet(site.Type, out StructureDefinition definition))
        {
            return false;
        }

        bool changed = false;
        for (int i = site.DeliveryCount - 1; i >= 0; i--)
        {
            MaterialCost delivery = site.DeliveryAt(i);
            if (!Names(definition, delivery.ItemId))
            {
                site.SetDelivered(delivery.ItemId, 0);
                beside.Add(delivery.ItemId, delivery.Quantity);
                changed = true;
            }
        }

        ConstructionStage stage = ConstructionStage.Frame;
        for (int i = 0; i < definition.Cost.Count; i++)
        {
            if (site.GetDelivered(definition.Cost[i].ItemId) < definition.Cost[i].Quantity)
            {
                stage = ConstructionStage.Blueprint;
            }
        }

        changed |= site.Stage != stage;
        if (changed)
        {
            site.Stage = stage;
            _ledger.NotifySiteChanged(ax, ay, site);
        }

        return changed;
    }

    private static bool Names(StructureDefinition definition, string itemId)
    {
        for (int i = 0; i < definition.Cost.Count; i++)
        {
            if (string.Equals(definition.Cost[i].ItemId, itemId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Adds construction work to a frame. Call once per tick per working builder; completes the structure when the
    /// definition's work amount is reached (waiting while an entity stands inside a solid footprint).
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="workPoints">Work added this tick (positive).</param>
    /// <returns>The result; <see cref="ConstructionStage.Complete"/> when the structure was finished.</returns>
    public BuildMutationOutcome ApplyConstructionWork(in BuildActor actor, int worldTileX, int worldTileY, float workPoints) =>
        this.ApplyConstructionWork(actor, worldTileX, worldTileY, workPoints, replaceRefundSink: null);

    /// <summary>
    /// Adds construction work to a frame; on replace-in-place completion, atomically replaces the old structure while
    /// preserving any floor beneath and refunding <see cref="BuildingRules.DeconstructRefundFraction"/> into
    /// <paramref name="replaceRefundSink"/>.
    /// </summary>
    public BuildMutationOutcome ApplyConstructionWork(
        in BuildActor actor,
        int worldTileX,
        int worldTileY,
        float workPoints,
        IMaterialSink? replaceRefundSink)
    {
        if (!(workPoints > 0f))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument);
        }

        if (!_validator.TryResolveSite(actor, worldTileX, worldTileY, _catalog.Rules.BuilderReachTiles, out int ax, out int ay, out ConstructionSite site, out StructureDefinition definition, out BuildMutationOutcome failure))
        {
            return failure;
        }

        if (site.Stage != ConstructionStage.Frame)
        {
            return new BuildMutationOutcome(BuildOutcomeCode.MaterialsNotDelivered, site.Stage, ax, ay, site.Width, site.Height, 0f);
        }

        if (actor.ToolTier < definition.ToolTier)
        {
            return new BuildMutationOutcome(BuildOutcomeCode.ToolTierTooLow, site.Stage, ax, ay, site.Width, site.Height, Progress(site, definition));
        }

        site.WorkDone = MathF.Min(definition.WorkAmount, site.WorkDone + workPoints);
        if (site.WorkDone < definition.WorkAmount)
        {
            _ledger.NotifySiteChanged(ax, ay, site);
            return SiteOutcome(site, ax, ay, definition);
        }

        if (definition.IsSolid && _validator.IsAnyEntityInside(ax, ay, site.Width, site.Height))
        {
            _ledger.NotifySiteChanged(ax, ay, site);
            return new BuildMutationOutcome(BuildOutcomeCode.BlockedByEntity, site.Stage, ax, ay, site.Width, site.Height, 1f);
        }

        this.CompleteSite(ax, ay, site, definition, replaceRefundSink);
        return new BuildMutationOutcome(BuildOutcomeCode.Ok, ConstructionStage.Complete, ax, ay, site.Width, site.Height, 1f);
    }

    /// <summary>
    /// Cancels a blueprint or frame and refunds 100% of the delivered materials.
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="refundSink">Receives the refunded materials.</param>
    /// <returns>The result; <see cref="ConstructionStage.Removed"/> on success.</returns>
    public BuildMutationOutcome CancelBlueprint(in BuildActor actor, int worldTileX, int worldTileY, IMaterialSink refundSink)
    {
        ArgumentNullException.ThrowIfNull(refundSink);
        if (!_validator.TryResolveSite(actor, worldTileX, worldTileY, _catalog.Rules.PlacementReachTiles, out int ax, out int ay, out ConstructionSite site, out _, out BuildMutationOutcome failure))
        {
            return failure;
        }

        for (int i = 0; i < site.DeliveryCount; i++)
        {
            refundSink.Add(site.DeliveryAt(i).ItemId, site.DeliveryAt(i).Quantity);
        }

        _ = _ledger.RemoveSite(ax, ay);
        return new BuildMutationOutcome(BuildOutcomeCode.Ok, ConstructionStage.Removed, ax, ay, site.Width, site.Height, 0f);
    }

    /// <summary>
    /// Adds deconstruction work to a completed structure. Once the required work
    /// (<see cref="BuildingRules.DeconstructWorkFraction"/> of the build work) is reached the whole footprint is
    /// removed, wall autotiling and room/roof detection are refreshed, a covered floor is restored and
    /// <see cref="BuildingRules.DeconstructRefundFraction"/> of each material is refunded.
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="workPoints">Work added this tick (positive).</param>
    /// <param name="refundSink">Receives the refunded materials.</param>
    /// <returns>The result; <see cref="ConstructionStage.Removed"/> once deconstructed.</returns>
    public BuildMutationOutcome ApplyDeconstructionWork(in BuildActor actor, int worldTileX, int worldTileY, float workPoints, IMaterialSink refundSink) =>
        _maintenance.ApplyDeconstructionWork(in actor, worldTileX, worldTileY, workPoints, refundSink);

    /// <summary>
    /// Repairs a damaged structure over time without dismantling it (ADR-046). Returns <see cref="BuildMutationOutcome.Progress"/>
    /// equal to the updated hit point fraction (1.0 when completely repaired).
    /// </summary>
    public BuildMutationOutcome ApplyRepairWork(
        in BuildActor actor,
        int worldTileX,
        int worldTileY,
        float workPoints) =>
        _maintenance.ApplyRepairWork(in actor, worldTileX, worldTileY, workPoints);

    /// <summary>
    /// Uninstalls a <see cref="StructureDefinition.Minifiable"/> structure in place, restoring any covered floor,
    /// refunding 100% of its material cost to <paramref name="refundSink"/>, and outputting the uninstalled
    /// <see cref="StructureKind"/> so the server can ensure its kit item is returned (ADR-046).
    /// </summary>
    public BuildMutationOutcome TryUninstallStructure(
        in BuildActor actor,
        int worldTileX,
        int worldTileY,
        IMaterialSink? refundSink,
        out StructureKind uninstalledType) =>
        _maintenance.TryUninstallStructure(in actor, worldTileX, worldTileY, refundSink, out uninstalledType);

    /// <summary>
    /// Damages every tile of a completed structure (monster attacks, explosions, spikes). When it is destroyed the footprint
    /// is removed, a covered floor is restored and <see cref="BuildingRules.DestroyedDropFraction"/> of each material
    /// is dropped into <paramref name="dropSink"/>.
    /// </summary>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="damage">Damage amount (positive).</param>
    /// <param name="dropSink">Optional receiver of dropped materials (ground loot).</param>
    /// <returns>The result; <see cref="BuildMutationOutcome.Progress"/> is the remaining hit point fraction.</returns>
    public BuildMutationOutcome ApplyDamage(int worldTileX, int worldTileY, float damage, IMaterialSink? dropSink) =>
        _maintenance.ApplyDamage(worldTileX, worldTileY, damage, dropSink);

    /// <summary>
    /// Judges whether the actor may strike the completed structure on a tile: the right of <see cref="JudgeStructure"/>,
    /// or, for a walled-in player, the piece that holds them (<see cref="Confinement"/>).
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">The struck tile X.</param>
    /// <param name="worldTileY">The struck tile Y.</param>
    /// <returns><see cref="BuildOutcomeCode.Ok"/> or the refusal.</returns>
    public BuildOutcomeCode JudgeBlow(in BuildActor actor, int worldTileX, int worldTileY)
    {
        BuildOutcomeCode right = this.JudgeStructure(actor, worldTileX, worldTileY);
        return right == BuildOutcomeCode.PermissionDenied &&
            _confinement.IsHeldBy(actor, worldTileX, worldTileY)
                ? BuildOutcomeCode.Ok
                : right;
    }

    /// <summary>Judges whether the actor may change the completed structure on a tile (<see cref="BuildAuthority"/>).</summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <returns><see cref="BuildOutcomeCode.Ok"/> also when nothing stands there.</returns>
    public BuildOutcomeCode JudgeStructure(in BuildActor actor, int worldTileX, int worldTileY) =>
        _validator.TryResolveStructure(worldTileX, worldTileY, out ResolvedStructure resolved)
            ? _authority.Judge(actor, resolved.Record.OwnerId, resolved.AnchorX, resolved.AnchorY, resolved.Width, resolved.Height)
            : BuildOutcomeCode.Ok;

    /// <summary>Judges whether the actor may set or clear the no-roof mark on a tile (<see cref="RoofMarkRight"/>).</summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see cref="BuildOutcomeCode.Ok"/> or the refusal.</returns>
    public BuildOutcomeCode JudgeRoofMark(in BuildActor actor, int worldTileX, int worldTileY) =>
        _ledger.TryGetRecord(worldTileX, worldTileY, out _)
            ? this.JudgeStructure(actor, worldTileX, worldTileY)
            : _roofRight.Judge(actor, worldTileX, worldTileY);

    /// <summary>Gets whether the tile carries a structure owned by a world faction (a generated village).</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see langword="true"/> when players may not modify or build on the tile.</returns>
    public bool IsFactionProtected(int worldTileX, int worldTileY) =>
        _validator.IsFactionProtected(worldTileX, worldTileY);

    /// <summary>
    /// Describes the completed structure covering a tile, so it can be built again after a base defence battle
    /// (ADR-096 D4). Furnace contents are left empty for the caller to fill.
    /// </summary>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="anchorX">Anchor tile X.</param>
    /// <param name="anchorY">Anchor tile Y.</param>
    /// <param name="ruin">The description.</param>
    /// <returns><see langword="true"/> when a defined structure covers the tile.</returns>
    public bool TryCaptureRuin(int worldTileX, int worldTileY, out int anchorX, out int anchorY, out DefenceRuin? ruin)
    {
        ruin = null;
        anchorX = worldTileX;
        anchorY = worldTileY;
        if (!_validator.TryResolveStructure(worldTileX, worldTileY, out ResolvedStructure resolved) || resolved.Definition is null)
        {
            return false;
        }

        anchorX = resolved.AnchorX;
        anchorY = resolved.AnchorY;
        CoveredFloor[] floors = new CoveredFloor[resolved.Width * resolved.Height];
        for (int i = 0; i < floors.Length; i++)
        {
            floors[i] = _ledger.TryGetRecord(anchorX + (i % resolved.Width), anchorY + (i / resolved.Width), out StructureRecord below)
                ? new CoveredFloor(below.FloorBeneath, below.FloorOwnerId)
                : default;
        }

        ruin = new DefenceRuin(resolved.Definition.Type, resolved.Record.Rotation, resolved.Record.OwnerId, resolved.Width, resolved.Height, floors, default);
        return true;
    }

    /// <summary>
    /// Builds a broken structure again at a share of its durability, with its owner, rotation and floor beneath. Refused
    /// while anything but a floor stands on its footprint.
    /// </summary>
    /// <param name="anchorX">Anchor tile X.</param>
    /// <param name="anchorY">Anchor tile Y.</param>
    /// <param name="ruin">The broken structure.</param>
    /// <param name="durabilityFraction">Share of maximum durability, in (0, 1].</param>
    /// <returns><see langword="true"/> when it stands again.</returns>
    public bool TryRestoreRuin(int anchorX, int anchorY, DefenceRuin ruin, float durabilityFraction)
    {
        ArgumentNullException.ThrowIfNull(ruin);
        if (!_catalog.TryGet(ruin.Type, out StructureDefinition definition))
        {
            return false;
        }

        for (int i = 0; i < ruin.Width * ruin.Height; i++)
        {
            if (_grid.TryGetStructure(anchorX + (i % ruin.Width), anchorY + (i / ruin.Width), out StructureTile standing) &&
                standing.IsOccupied && standing.Category != StructureCategory.Floor)
            {
                return false;
            }
        }

        StructureTile tile = definition.CreateTile();
        tile = tile.ApplyDamage(tile.MaxDurability * (1f - durabilityFraction));
        for (int i = 0; i < ruin.Width * ruin.Height; i++)
        {
            int dx = i % ruin.Width;
            int dy = i / ruin.Width;
            _grid.PlaceStructure(anchorX + dx, anchorY + dy, in tile);
            _ledger.SetRecord(anchorX + dx, anchorY + dy, new StructureRecord(ruin.OwnerId, (byte)dx, (byte)dy, ruin.Rotation, ruin.Floors[i].Type, ruin.Floors[i].OwnerId));
        }

        return true;
    }

    private void CompleteSite(int ax, int ay, ConstructionSite site, StructureDefinition definition, IMaterialSink? replaceRefundSink)
    {
        _ = _ledger.RemoveSite(ax, ay);
        StructureTile tile = definition.CreateTile();
        for (int dy = 0; dy < site.Height; dy++)
        {
            for (int dx = 0; dx < site.Width; dx++)
            {
                int tx = ax + dx;
                int ty = ay + dy;
                StructureKind floorBeneath = StructureKind.None;
                ulong floorOwner = 0UL;
                if (site.IsReplacement && _grid.TryGetStructure(tx, ty, out StructureTile replacedTile) && replacedTile.IsOccupied)
                {
                    if (definition.Category != StructureCategory.Floor && _ledger.TryGetRecord(tx, ty, out StructureRecord prevRecord))
                    {
                        floorBeneath = prevRecord.FloorBeneath;
                        floorOwner = prevRecord.FloorOwnerId;
                    }

                    if (replaceRefundSink is not null && _catalog.TryGet(replacedTile.Type, out StructureDefinition oldDefinition))
                    {
                        foreach (MaterialCost cost in oldDefinition.Cost)
                        {
                            int quantity = cost.Refund(_catalog.Rules.DeconstructRefundFraction);
                            if (quantity > 0)
                            {
                                replaceRefundSink.Add(cost.ItemId, quantity);
                            }
                        }
                    }
                }
                else if (_grid.TryGetStructure(tx, ty, out StructureTile existing) && existing.Category == StructureCategory.Floor)
                {
                    floorBeneath = existing.Type;
                    floorOwner = _ledger.TryGetRecord(tx, ty, out StructureRecord floorRecord) ? floorRecord.OwnerId : 0UL;
                }

                _grid.PlaceStructure(tx, ty, in tile);
                _ledger.SetRecord(tx, ty, new StructureRecord(site.OwnerId, (byte)dx, (byte)dy, site.Rotation, floorBeneath, floorOwner));
            }
        }
    }

    private static BuildMutationOutcome SiteOutcome(ConstructionSite site, int anchorX, int anchorY, StructureDefinition definition) =>
        new(BuildOutcomeCode.Ok, site.Stage, anchorX, anchorY, site.Width, site.Height, Progress(site, definition));

    private static float Progress(ConstructionSite site, StructureDefinition definition) =>
        definition.WorkAmount > 0f ? site.WorkDone / definition.WorkAmount : 0f;

    private StructureDefinition Definition(StructureKind type) =>
        _catalog.TryGet(type, out StructureDefinition definition)
            ? definition
            : throw new InvalidOperationException($"Structure type {type} has no definition.");
}
