// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Landmarks.Planners;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// The planner of each kind of point of interest. To add one, write an <see cref="ILandmarkPlanner"/>,
/// register it here and add its site rule to <see cref="LandmarkRules"/>.
/// </summary>
public static class LandmarkPlanners
{
    private static readonly Dictionary<PointOfInterestType, ILandmarkPlanner> s_planners = new()
    {
        [PointOfInterestType.RiverVillage] = new VillagePlanner(VillageStyle.Temperate, withFields: true),
        [PointOfInterestType.DesertVillage] = new VillagePlanner(VillageStyle.Desert, withFields: false),
        [PointOfInterestType.SnowVillage] = new VillagePlanner(VillageStyle.Snow, withFields: false),
        [PointOfInterestType.SwampVillage] = new VillagePlanner(VillageStyle.Swamp, withFields: false),
        [PointOfInterestType.Harbor] = new HarborPlanner(),
        [PointOfInterestType.LakesideCamp] = new CampPlanner(),
        [PointOfInterestType.WorldTree] = new WorldTreePlanner(),
        [PointOfInterestType.MountainShrine] = new ShrinePlanner(),
        [PointOfInterestType.MineEntrance] = new MinePlanner(),
        [PointOfInterestType.AncientRuins] = new AncientRuinsPlanner(),
        [PointOfInterestType.BanditCamp] = new BanditCampPlanner(),
        [PointOfInterestType.Watchtower] = new WatchtowerPlanner(),
        [PointOfInterestType.BossArena] = new BossArenaPlanner(),
    };

    /// <summary>Gets the planner of a kind of point of interest, or <c>null</c>.</summary>
    /// <param name="type">The kind.</param>
    /// <returns>The planner.</returns>
    public static ILandmarkPlanner? Get(PointOfInterestType type) => s_planners.GetValueOrDefault(type);
}
