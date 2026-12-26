// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Deconstruction, repair, minifying (uninstall), damage, and floor restoration for completed structures.
/// </summary>
internal sealed class StructureMaintenance
{
    private readonly BuildingGrid _grid;
    private readonly StructureCatalog _catalog;
    private readonly BuildAuthority _authority;
    private readonly StructureRights _rights;
    private readonly PlacedPieces _pieces;
    private readonly TakeDownWork _takeDown;

    public StructureMaintenance(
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

        if (resolved.Definition is null || !resolved.Definition.Minifiable)
        {
            return resolved.Outcome(BuildOutcomeCode.InvalidArgument, ConstructionStage.Complete, 0f);
        }

        uninstalledType = resolved.Definition.Type;
        this.RemoveStructure(resolved, refundSink, refundFraction: 1f);
        return resolved.Outcome(BuildOutcomeCode.Ok, ConstructionStage.Removed, 1f);
    }

    public BuildMutationOutcome ApplyDamage(int worldTileX, int worldTileY, float damage, IMaterialSink? dropSink)
    {
        if (!(damage > 0f))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument);
        }

        if (!_rights.TryResolve(worldTileX, worldTileY, out ResolvedStructure resolved))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.NotFound);
        }

        StructureTile anchorTile = StructureTile.Empty;
        foreach ((int x, int y) in resolved.Footprint)
        {
            if (_grid.ApplyDamage(x, y, damage, out StructureTile updated) && resolved.IsAnchor(x, y))
            {
                anchorTile = updated;
            }
        }

        if (!anchorTile.IsDestroyed)
        {
            float remaining = anchorTile.MaxDurability > 0f ? anchorTile.CurrentDurability / anchorTile.MaxDurability : 0f;
            return resolved.Outcome(BuildOutcomeCode.Ok, ConstructionStage.Complete, remaining);
        }

        this.RemoveStructure(resolved, dropSink, _catalog.Rules.DestroyedDropFraction);
        return resolved.Outcome(BuildOutcomeCode.Ok, ConstructionStage.Removed, 0f);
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
        _pieces.Remove(in resolved);
        if (sink is not null && resolved.Definition is not null)
        {
            PlacedPieces.Refund(resolved.Definition, sink, refundFraction);
        }
    }
}
