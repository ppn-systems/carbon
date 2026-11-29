// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Deconstruction, repair, minifying (uninstall), damage, and floor restoration for completed structures.
/// </summary>
internal sealed class StructureMaintenanceProcessor
{
    private readonly BuildingGrid _grid;
    private readonly ConstructionLedger _ledger;
    private readonly StructureCatalog _catalog;
    private readonly IBuildPermissions _permissions;
    private readonly ConstructionPlacementValidator _validator;
    private readonly Dictionary<(int X, int Y), float> _deconstructProgress = new();

    public StructureMaintenanceProcessor(
        BuildingGrid grid,
        ConstructionLedger ledger,
        StructureCatalog catalog,
        IBuildPermissions permissions,
        ConstructionPlacementValidator validator)
    {
        _grid = grid;
        _ledger = ledger;
        _catalog = catalog;
        _permissions = permissions;
        _validator = validator;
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
        (int X, int Y) key = (resolved.AnchorX, resolved.AnchorY);
        float done = (_deconstructProgress.TryGetValue(key, out float previous) ? previous : 0f) + workPoints;
        if (done < required)
        {
            _deconstructProgress[key] = done;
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

        if (!_grid.TryGetStructure(resolved.AnchorX, resolved.AnchorY, out StructureTile anchorTile) || !anchorTile.Destructibility.IsDestructible)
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
        for (int dy = 0; dy < resolved.Height; dy++)
        {
            for (int dx = 0; dx < resolved.Width; dx++)
            {
                if (_grid.RepairStructure(resolved.AnchorX + dx, resolved.AnchorY + dy, healAmount, out StructureTile updated) && dx == 0 && dy == 0)
                {
                    updatedAnchor = updated;
                }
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
        out StructureType uninstalledType)
    {
        uninstalledType = StructureType.None;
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

    public BuildMutationOutcome ApplyDamage(int worldTileX, int worldTileY, float damage, IMaterialSink? dropSink, ulong? attackerId)
    {
        if (!(damage > 0f))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument);
        }

        if (!_validator.TryResolveStructure(worldTileX, worldTileY, out ResolvedStructure resolved))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.NotFound);
        }

        if (attackerId is ulong attacker && StructureOwners.IsFaction(resolved.Record.OwnerId) && attacker != resolved.Record.OwnerId)
        {
            return resolved.Outcome(BuildOutcomeCode.ProtectedSettlement, ConstructionStage.Complete, 1f);
        }

        StructureTile anchorTile = StructureTile.Empty;
        for (int dy = 0; dy < resolved.Height; dy++)
        {
            for (int dx = 0; dx < resolved.Width; dx++)
            {
                if (_grid.ApplyDamage(resolved.AnchorX + dx, resolved.AnchorY + dy, damage, out StructureTile updated) && dx == 0 && dy == 0)
                {
                    anchorTile = updated;
                }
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
        if (!_validator.TryResolveStructure(worldTileX, worldTileY, out resolved))
        {
            failure = BuildMutationOutcome.Fail(BuildOutcomeCode.NotFound);
            return false;
        }

        if (StructureOwners.IsFaction(resolved.Record.OwnerId) && actor.ActorId != resolved.Record.OwnerId)
        {
            failure = resolved.Outcome(BuildOutcomeCode.ProtectedSettlement, ConstructionStage.Complete, progressOnDeny);
            return false;
        }

        if (!_permissions.CanModify(actor.ActorId, resolved.Record.OwnerId))
        {
            failure = resolved.Outcome(BuildOutcomeCode.PermissionDenied, ConstructionStage.Complete, progressOnDeny);
            return false;
        }

        if (!ConstructionPlacementValidator.IsWithinReach(actor, resolved.AnchorX, resolved.AnchorY, resolved.Width, resolved.Height, _catalog.Rules.BuilderReachTiles))
        {
            failure = resolved.Outcome(BuildOutcomeCode.OutOfReach, ConstructionStage.Complete, progressOnDeny);
            return false;
        }

        failure = default;
        return true;
    }

    private void RemoveStructure(in ResolvedStructure resolved, IMaterialSink? sink, float refundFraction)
    {
        _ = _deconstructProgress.Remove((resolved.AnchorX, resolved.AnchorY));
        for (int dy = 0; dy < resolved.Height; dy++)
        {
            for (int dx = 0; dx < resolved.Width; dx++)
            {
                int tx = resolved.AnchorX + dx;
                int ty = resolved.AnchorY + dy;
                StructureType floorBeneath = _ledger.TryGetRecord(tx, ty, out StructureRecord record) ? record.FloorBeneath : StructureType.None;
                _ = _grid.TryDemolishStructure(tx, ty);
                _ledger.RemoveRecord(tx, ty);
                if (floorBeneath != StructureType.None && _catalog.TryGet(floorBeneath, out StructureDefinition floor))
                {
                    StructureTile floorTile = floor.CreateTile();
                    _grid.PlaceStructure(tx, ty, in floorTile);
                    _ledger.SetRecord(tx, ty, new StructureRecord(record.OwnerId, 0, 0, StructureRotation.North, StructureType.None));
                }
            }
        }

        if (sink is null || resolved.Definition is null)
        {
            return;
        }

        foreach (MaterialCost cost in resolved.Definition.Cost)
        {
            int quantity = (int)MathF.Floor(cost.Quantity * refundFraction);
            if (quantity > 0)
            {
                sink.Add(cost.ItemId, quantity);
            }
        }
    }
}
