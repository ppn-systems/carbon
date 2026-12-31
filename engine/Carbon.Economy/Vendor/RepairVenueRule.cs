// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Repair;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;

namespace Carbon.Economy.Vendor;

/// <summary>
/// Which repair station or smith counts for each <see cref="RepairVenue"/> (ADR-028), shared by the server's checks and
/// the client's display so they agree. What is reached is <see cref="HandRule"/>'s. Allocation-free.
/// </summary>
public static class RepairVenueRule
{
    /// <summary>
    /// Returns the tier of the <paramref name="venue"/> in reach of <paramref name="worldPos"/>: a forge-artisan NPC for
    /// <see cref="RepairVenue.Blacksmith"/>; an intact forge anvil, else a workbench, for <see cref="RepairVenue.Station"/>.
    /// <c>0</c> when none is in reach.
    /// </summary>
    /// <param name="venue">Where the repair is asked for.</param>
    /// <param name="stations">The tiers and reaches of <c>repair.json → stations</c>.</param>
    /// <param name="hand">What the repairer's hand reaches.</param>
    /// <param name="worldPos">The repairer's position in world units.</param>
    /// <param name="hasNearbyNpc">Whether an NPC with the capability stands within the radius of the position.</param>
    public static int TierOf(
        RepairVenue venue,
        RepairStationTiers stations,
        HandRule hand,
        Vector2 worldPos,
        Func<Vector2, float, NpcCapabilities, bool> hasNearbyNpc)
    {
        ArgumentNullException.ThrowIfNull(stations);
        ArgumentNullException.ThrowIfNull(hand);
        ArgumentNullException.ThrowIfNull(hasNearbyNpc);
        ThingReach reach = new(stations.StationReachTiles, ReachMeasure.TileSquare);
        return venue switch
        {
            RepairVenue.Blacksmith => hasNearbyNpc(worldPos, stations.BlacksmithReach, NpcCapabilities.ForgeArtisan) ? stations.Blacksmith : 0,
            RepairVenue.Station when IsBuilt(StructureKind.ForgeAnvil, hand, worldPos, reach) => stations.ForgeAnvil,
            RepairVenue.Station when IsBuilt(StructureKind.Workbench, hand, worldPos, reach) => stations.Workbench,
            RepairVenue.None or RepairVenue.Station => 0,
            _ => 0,
        };
    }

    private static bool IsBuilt(StructureKind kind, HandRule hand, Vector2 worldPos, ThingReach reach) =>
        hand.TryFindPiece(worldPos, kind, kind, reach, out _, out _);
}
