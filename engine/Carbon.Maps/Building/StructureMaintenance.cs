// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// What players do to a completed piece: taking it down, repairing it and packing it up. Not thread-safe: call under
/// the world lock.
/// </summary>
public sealed class StructureMaintenance
{
    private readonly BuildingGrid _grid;
    private readonly StructureCatalog _catalog;
    private readonly BuildAuthority _authority;
    private readonly StructureRights _rights;
    private readonly PlacedPieces _pieces;
    private readonly TakeDownWork _takeDown;

    internal StructureMaintenance(
        BuildingGrid grid,
        StructureCatalog catalog,
        BuildAuthority authority,
        StructureRights rights,
        PlacedPieces pieces,
        TakeDownWork takeDown)
    {
        _grid = grid;
        _catalog = catalog;
        _authority = authority;
        _rights = rights;
        _pieces = pieces;
        _takeDown = takeDown;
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
    public BuildMutationOutcome ApplyDeconstructionWork(
        in BuildActor actor,
        int worldTileX,
        int worldTileY,
        float workPoints,
        IMaterialSink refundSink)
    {
        ArgumentNullException.ThrowIfNull(refundSink);
        if (!(workPoints > 0f))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument);
        }

        if (!this.TryAuthorizeActorMutation(actor, worldTileX, worldTileY, progressOnDeny: 0f, out ResolvedStructure resolved, out BuildMutationOutcome failure))
        {
            return failure;
        }

        float required = resolved.Definition is null
            ? 0f
            : resolved.Definition.WorkAmount * _catalog.Rules.DeconstructWorkFraction;
        float done = _takeDown.Add(resolved.Footprint.AnchorX, resolved.Footprint.AnchorY, workPoints);
        if (done < required)
        {
            return resolved.Outcome(BuildOutcomeCode.Ok, ConstructionStage.Complete, done / required);
        }

        this.RemoveStructure(resolved, refundSink, _catalog.Rules.DeconstructRefundFraction);
        return resolved.Outcome(BuildOutcomeCode.Ok, ConstructionStage.Removed, 1f);
    }

    /// <summary>
    /// Repairs a damaged structure over time without dismantling it (ADR-046). Returns <see cref="BuildMutationOutcome.Progress"/>
    /// equal to the updated hit point fraction (1.0 when completely repaired).
    /// </summary>
    public BuildMutationOutcome ApplyRepairWork(in BuildActor actor, int worldTileX, int worldTileY, float workPoints)
    {
        if (!(workPoints > 0f))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument);
        }

        if (!this.TryAuthorizeActorMutation(actor, worldTileX, worldTileY, progressOnDeny: 1f, out ResolvedStructure resolved, out BuildMutationOutcome failure))
        {
            return failure;
        }

        if (!_grid.TryGetStructure(resolved.Footprint.AnchorX, resolved.Footprint.AnchorY, out StructureTile anchorTile) || !anchorTile.Destructibility.IsDestructible)
        {
            return resolved.Outcome(BuildOutcomeCode.InvalidArgument, ConstructionStage.Complete, 1f);
        }

        if (anchorTile.CurrentDurability >= anchorTile.MaxDurability)
        {
            return resolved.Outcome(BuildOutcomeCode.Ok, ConstructionStage.Complete, 1f);
        }

        float workCost = resolved.Definition is not null && resolved.Definition.WorkAmount > 0f ? resolved.Definition.WorkAmount : 20f;
        float healAmount = MathF.Max(1f, anchorTile.MaxDurability * (workPoints / MathF.Max(1f, workCost * 0.5f)));
        StructureTile updatedAnchor = anchorTile;
        foreach ((int x, int y) in resolved.Footprint)
        {
            if (_grid.RepairStructure(x, y, healAmount, out StructureTile updated) && resolved.IsAnchor(x, y))
            {
                updatedAnchor = updated;
            }
        }

        float fraction = updatedAnchor.MaxDurability > 0f
            ? Math.Clamp(updatedAnchor.CurrentDurability / updatedAnchor.MaxDurability, 0f, 1f)
            : 1f;
        return resolved.Outcome(BuildOutcomeCode.Ok, ConstructionStage.Complete, fraction);
    }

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
        out StructureKind uninstalledType)
    {
        uninstalledType = StructureKind.None;
        if (!this.TryAuthorizeActorMutation(actor, worldTileX, worldTileY, progressOnDeny: 0f, out ResolvedStructure resolved, out BuildMutationOutcome failure))
        {
            return failure;
        }

        if (resolved.Definition is null || !resolved.Definition.Minifiable ||
            _pieces.IsSpoil(resolved.Footprint.AnchorX, resolved.Footprint.AnchorY))
        {
            return resolved.Outcome(BuildOutcomeCode.InvalidArgument, ConstructionStage.Complete, 0f);
        }

        uninstalledType = resolved.Definition.Type;
        this.RemoveStructure(resolved, refundSink, refundFraction: 1f);
        return resolved.Outcome(BuildOutcomeCode.Ok, ConstructionStage.Removed, 1f);
    }

    private bool TryAuthorizeActorMutation(
        in BuildActor actor,
        int worldTileX,
        int worldTileY,
        float progressOnDeny,
        out ResolvedStructure resolved,
        out BuildMutationOutcome failure)
    {
        if (!_rights.TryResolve(worldTileX, worldTileY, out resolved))
        {
            failure = BuildMutationOutcome.Fail(BuildOutcomeCode.NotFound);
            return false;
        }

        BuildOutcomeCode right = _authority.Judge(actor, resolved.Record.OwnerId, resolved.Footprint);
        if (right != BuildOutcomeCode.Ok)
        {
            failure = resolved.Outcome(right, ConstructionStage.Complete, progressOnDeny);
            return false;
        }

        if (resolved.Footprint.DistanceTo(actor.TileX, actor.TileY) > _catalog.Rules.BuilderReachTiles)
        {
            failure = resolved.Outcome(BuildOutcomeCode.OutOfReach, ConstructionStage.Complete, progressOnDeny);
            return false;
        }

        failure = default;
        return true;
    }

    private void RemoveStructure(in ResolvedStructure resolved, IMaterialSink? sink, float refundFraction)
    {
        bool spoil = _pieces.IsSpoil(resolved.Footprint.AnchorX, resolved.Footprint.AnchorY);
        _pieces.Remove(in resolved);
        if (!spoil && sink is not null && resolved.Definition is not null)
        {
            PlacedPieces.Refund(resolved.Definition, sink, refundFraction);
        }
    }
}
