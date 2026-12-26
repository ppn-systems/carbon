// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Landmarks.Villages;

namespace Carbon.Maps.Landmarks.Planners;

/// <summary>
/// Lays out a wide, spacious village along paved boulevards (ADR-027). A standard-block central plaza with roof pillars,
/// campfire and guard sits at the square; main boulevards and side lanes branch out from the plaza promenade. Every
/// building is generated (<see cref="VillageBuildingGenerator"/>), placed clear of every other plot, and connected to a
/// street with paved stone/plank walkways. No decorative props, fake wells, barrels, or empty fields.
/// </summary>
internal sealed class VillagePlanner(VillageStyle style) : ILandmarkPlanner
{
    private const int MaxHouses = 12;
    private const int MinHouses = 8;
    private const float SpurWidth = 1.0f;
    private const int FootprintTries = 6;
    private const int MaxHouseFailures = 3;
    private const int LayoutVariants = 4;

    public void Plan(LandmarkPlanContext c)
    {
        // A street layout that leaves too little dry land for homes (a lake or a river bend) is laid out again another way.
        VillageSiteTerrain terrain = new(c);
        List<VillageCandidate> candidates = new(1024);
        VillageDraft? best = null;
        for (int variant = 0; variant < LayoutVariants; variant++)
        {
            terrain.ClearMarks();
            VillageDraft draft = new(c, variant * 5000);
            this.PlanVariant(draft, terrain, candidates);
            if (best is null || draft.Rank > best.Rank)
            {
                best = draft;
            }

            if (draft.CommercialCount >= 5 && draft.Houses >= VillageDraft.MinHousesWanted)
            {
                break;
            }
        }

        List<LandmarkPath> paths = VillageStreetLayout.PruneStreets(best!.Paths, best.StreetCount);
        foreach (LandmarkPath path in paths)
        {
            c.Add(path);
        }

        IReadOnlySet<(int X, int Y)> paved = VillagePaver.Pave(c, terrain, best, paths);
        VillageSigns.Place(c, terrain, best, paths, paved);

        foreach (VillagePlot plot in best.Plots)
        {
            c.Add(plot);
        }
    }

    private void PlanVariant(VillageDraft c, VillageSiteTerrain terrain, List<VillageCandidate> candidates)
    {
        // Place the central 5x5 standard-block plaza first so streets and buildings frame it cleanly.
        VillageBuildingTemplate plaza = VillageBuildingGenerator.Generate(VillageBuildingRole.Plaza, c.Seed, c.Structures);
        VillagePlot plazaPlot = new(
            plaza,
            VillageBuildingRole.Plaza,
            style,
            c.Poi.TileX - (plaza.Width / 2),
            c.Poi.TileY - (plaza.Height / 2),
            Turns: 0,
            (byte)plaza.Width,
            (byte)plaza.Height);
        if (VillagePlotJudge.IsAreaBuildable(terrain, plazaPlot))
        {
            c.Plots.Add(plazaPlot);
            terrain.MarkPlot(plazaPlot);
        }

        foreach (LandmarkPath street in VillageStreetLayout.LayStreets(c, terrain))
        {
            c.Paths.Add(street);
            terrain.MarkPath(street);
        }

        c.StreetCount = c.Paths.Count;

        List<LandmarkPath> streets = [.. c.Paths];
        List<VillageBuildingTemplate> built = [];
        int houses = MinHouses + (int)(c.Hash(600) % (MaxHouses - MinHouses + 1));
        VillageBuildingRole[] order =
        [
            VillageBuildingRole.Smithy,
            VillageBuildingRole.Store,
            VillageBuildingRole.OreExchange,
            VillageBuildingRole.FoodMarket,
            VillageBuildingRole.Stall,
        ];
        int failures = 0;
        for (int k = 0; k < order.Length + houses + MaxHouseFailures && failures < MaxHouseFailures && built.Count < order.Length + houses; k++)
        {
            VillageBuildingRole role = k < order.Length ? order[k] : VillageBuildingRole.House;
            if (!this.TryPlaceBuilding(c, terrain, streets, built, candidates, role, k))
            {
                failures += role == VillageBuildingRole.House ? 1 : 0; // After a few houses that do not fit, the site is full.
            }
        }
    }

    private bool TryPlaceBuilding(
        VillageDraft c,
        VillageSiteTerrain terrain,
        List<LandmarkPath> streets,
        List<VillageBuildingTemplate> built,
        List<VillageCandidate> candidates,
        VillageBuildingRole role,
        int order)
    {
        int clearance = 2 + (int)(c.Hash(800 + order) % 2);
        bool compact = false;
        for (int attempt = 0; attempt < FootprintTries; attempt++)
        {
            ulong seed = c.Seed ^ ((ulong)c.Hash(900 + (order * 16) + attempt) << 32) ^ c.Hash(1900 + (order * 16) + attempt);
            VillageBuildingTemplate template = VillageBuildingGenerator.Generate(role, seed, c.Structures, compact);
            if (role != VillageBuildingRole.Stall && built.Exists(t => t.HasSameFootprint(template)))
            {
                continue; // Every building of a village has its own footprint: roll another.
            }

            candidates.Clear();
            VillageStreetPlaces.List(c, streets, template, role, style, order, candidates);
            if (this.TryCommitBest(c, terrain, candidates, clearance))
            {
                built.Add(template);
                return true;
            }

            // No room for this footprint anywhere: try a compact one, and give up when even that does not fit.
            if (compact)
            {
                return false;
            }

            compact = true;
        }

        return false;
    }

    private bool TryCommitBest(VillageDraft c, VillageSiteTerrain terrain, List<VillageCandidate> candidates, int clearance)
    {
        // Ties keep generation order, so every platform commits the same candidate.
        candidates.Sort(static (a, b) => a.Score != b.Score ? a.Score.CompareTo(b.Score) : a.Index.CompareTo(b.Index));
        foreach (VillageCandidate k in candidates)
        {
            if (!VillagePlotJudge.IsValid(c, terrain, k.Plot, clearance, k.FrontX, k.FrontY, k.StreetX, k.StreetY))
            {
                continue;
            }

            c.Plots.Add(k.Plot);
            terrain.MarkPlot(k.Plot);
            LandmarkPath spur = new(k.FrontX + 0.5f, k.FrontY + 0.5f, k.StreetX, k.StreetY, SpurWidth);
            c.Paths.Add(spur);
            terrain.MarkPath(spur);
            return true;
        }

        return false;
    }
}
