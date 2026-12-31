// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// The life of a construction site: blueprint, delivered materials, frame, work, and the piece it becomes or the refund
/// when it is cancelled. Not thread-safe: call under the world lock.
/// </summary>
public sealed class ConstructionSites
{
    private readonly SiteBook _sites;
    private readonly StructureCatalog _catalog;
    private readonly StructureRights _rights;
    private readonly PlacementRule _rule;
    private readonly PlacedPieces _pieces;

    internal ConstructionSites(
        SiteBook sites,
        StructureCatalog catalog,
        StructureRights rights,
        PlacementRule rule,
        PlacedPieces pieces)
    {
        _sites = sites;
        _catalog = catalog;
        _rights = rights;
        _rule = rule;
        _pieces = pieces;
    }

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
        rotation = _rule.AdjustDoorRotation(worldTileX, worldTileY, type, rotation);
        BuildOutcomeCode code = _rule.Validate(worldTileX, worldTileY, type, rotation, actor, out bool isReplacement);
        if (code != BuildOutcomeCode.Ok)
        {
            return BuildMutationOutcome.Fail(code);
        }

        StructureDefinition definition = this.Definition(type);
        (int width, int height) = definition.GetFootprint(rotation);
        Footprint footprint = new(worldTileX, worldTileY, width, height);
        if (footprint.DistanceTo(actor.TileX, actor.TileY) > _catalog.Rules.PlacementReachTiles)
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.OutOfReach);
        }

        ulong held = _rule.SiteOwner(definition, worldTileX, worldTileY, isReplacement);
        ulong owner = held != 0UL ? held : actor.ActorId;
        ConstructionSite site = new(type, rotation, owner, footprint)
        {
            IsReplacement = isReplacement,
        };
        if (definition.Cost.Count == 0)
        {
            site.Stage = ConstructionStage.Frame;
        }

        _sites.AddSite(site);
        return SiteOutcome(site, definition);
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
        if (!_rights.TryResolveSite(actor, worldTileX, worldTileY, _catalog.Rules.BuilderReachTiles, out ResolvedSite resolved, out BuildMutationOutcome failure))
        {
            return failure;
        }

        (int ax, int ay, ConstructionSite site, StructureDefinition definition) = resolved;

        if (site.Stage != ConstructionStage.Blueprint)
        {
            return SiteOutcome(site, definition);
        }

        int moved = 0;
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
        }

        if (moved == 0)
        {
            return new BuildMutationOutcome(BuildOutcomeCode.InsufficientMaterials, site.Stage, site.Footprint, 0f);
        }

        if (site.IsPaidFor(definition))
        {
            site.Stage = ConstructionStage.Frame;
        }

        _sites.NotifySiteChanged(ax, ay, site);
        return SiteOutcome(site, definition);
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
        _rights.TryResolveSite(actor, worldTileX, worldTileY, _catalog.Rules.PlacementReachTiles, out ResolvedSite resolved, out _) &&
        resolved.Site.Type == type
            ? SiteOutcome(resolved.Site, resolved.Definition)
            : BuildMutationOutcome.Fail(BuildOutcomeCode.NotFound);

    /// <summary>Takes a site away without a refund: the placement that made it is refused after all.</summary>
    /// <param name="anchorX">Anchor world tile X.</param>
    /// <param name="anchorY">Anchor world tile Y.</param>
    public void Withdraw(int anchorX, int anchorY) => _ = _sites.RemoveSite(anchorX, anchorY);

    /// <summary>
    /// Brings a site the actor works on in line with what its piece costs now: deliveries of items the cost no longer
    /// names are given to <paramref name="beside"/>, the rest counts.
    /// </summary>
    /// <param name="actor">Server-resolved acting player, within a builder's reach of the site and allowed to work on it.</param>
    /// <param name="anchorX">Anchor world tile X.</param>
    /// <param name="anchorY">Anchor world tile Y.</param>
    /// <param name="beside">Receives the deliveries nobody asks for any more.</param>
    /// <returns><c>true</c> when the site changed.</returns>
    public bool SettleSite(in BuildActor actor, int anchorX, int anchorY, IMaterialSink beside)
    {
        ArgumentNullException.ThrowIfNull(beside);
        if (!_rights.TryResolveSite(actor, anchorX, anchorY, _catalog.Rules.BuilderReachTiles, out ResolvedSite resolved, out _))
        {
            return false;
        }

        (int ax, int ay, ConstructionSite site, StructureDefinition definition) = resolved;

        bool changed = false;
        for (int i = site.DeliveryCount - 1; i >= 0; i--)
        {
            MaterialCost delivery = site.DeliveryAt(i);
            if (!definition.Costs(delivery.ItemId))
            {
                site.SetDelivered(delivery.ItemId, 0);
                beside.Add(delivery.ItemId, delivery.Quantity);
                changed = true;
            }
        }

        ConstructionStage stage = site.IsPaidFor(definition) ? ConstructionStage.Frame : ConstructionStage.Blueprint;

        changed |= site.Stage != stage;
        if (changed)
        {
            site.Stage = stage;
            _sites.NotifySiteChanged(ax, ay, site);
        }

        return changed;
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

        if (!_rights.TryResolveSite(actor, worldTileX, worldTileY, _catalog.Rules.BuilderReachTiles, out ResolvedSite resolved, out BuildMutationOutcome failure))
        {
            return failure;
        }

        (int ax, int ay, ConstructionSite site, StructureDefinition definition) = resolved;

        if (site.Stage != ConstructionStage.Frame)
        {
            return new BuildMutationOutcome(BuildOutcomeCode.MaterialsNotDelivered, site.Stage, site.Footprint, 0f);
        }

        if (actor.ToolTier < definition.ToolTier)
        {
            return new BuildMutationOutcome(BuildOutcomeCode.ToolTierTooLow, site.Stage, site.Footprint, Progress(site, definition));
        }

        if (_rule.JudgeLaying(actor, definition, ax, ay) is BuildOutcomeCode denied and not BuildOutcomeCode.Ok)
        {
            return new BuildMutationOutcome(denied, site.Stage, site.Footprint, Progress(site, definition));
        }

        site.WorkDone = MathF.Min(definition.WorkAmount, site.WorkDone + workPoints);
        if (site.WorkDone < definition.WorkAmount)
        {
            _sites.NotifySiteChanged(ax, ay, site);
            return SiteOutcome(site, definition);
        }

        if (definition.IsSolid && _rule.IsAnyEntityInside(site.Footprint))
        {
            _sites.NotifySiteChanged(ax, ay, site);
            return new BuildMutationOutcome(BuildOutcomeCode.BlockedByEntity, site.Stage, site.Footprint, 1f);
        }

        _ = _sites.RemoveSite(site.Footprint.AnchorX, site.Footprint.AnchorY);
        _pieces.Raise(site, definition, replaceRefundSink);
        return new BuildMutationOutcome(BuildOutcomeCode.Ok, ConstructionStage.Complete, site.Footprint, 1f);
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
        if (!_rights.TryResolveSite(actor, worldTileX, worldTileY, _catalog.Rules.PlacementReachTiles, out ResolvedSite resolved, out BuildMutationOutcome failure))
        {
            return failure;
        }

        (int ax, int ay, ConstructionSite site, _) = resolved;

        for (int i = 0; i < site.DeliveryCount; i++)
        {
            refundSink.Add(site.DeliveryAt(i).ItemId, site.DeliveryAt(i).Quantity);
        }

        _ = _sites.RemoveSite(ax, ay);
        return new BuildMutationOutcome(BuildOutcomeCode.Ok, ConstructionStage.Removed, site.Footprint, 0f);
    }

    private static BuildMutationOutcome SiteOutcome(ConstructionSite site, StructureDefinition definition) =>
        new(BuildOutcomeCode.Ok, site.Stage, site.Footprint, Progress(site, definition));

    private static float Progress(ConstructionSite site, StructureDefinition definition) =>
        definition.WorkAmount > 0f ? site.WorkDone / definition.WorkAmount : 0f;

    private StructureDefinition Definition(StructureKind type) =>
        _catalog.TryGet(type, out StructureDefinition definition)
            ? definition
            : throw new InvalidOperationException($"Structure type {type} has no definition.");
}
