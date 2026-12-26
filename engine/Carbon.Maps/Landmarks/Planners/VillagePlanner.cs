// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
    private const float SquareRadius = 4.2f;
    private const int FootprintTries = 6;
    private const int MaxHouseFailures = 3;
    private const int LayoutVariants = 4;

    public void Plan(LandmarkPlanContext c)
    {
        // A street layout that leaves too little dry land for homes (a lake or a river bend) is laid out again another way.
        VillageSiteTerrain terrain = new(c);
        List<Candidate> candidates = new(1024);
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

    private void PlanVariant(VillageDraft c, VillageSiteTerrain terrain, List<Candidate> candidates)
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
        if (IsPlotAreaBuildable(terrain, plazaPlot))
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

    private static bool IsPlotAreaBuildable(VillageSiteTerrain terrain, in VillagePlot plot)
    {
        for (int y = plot.OriginY; y < plot.OriginY + plot.Height; y++)
        {
            for (int x = plot.OriginX; x < plot.OriginX + plot.Width; x++)
            {
                if (!terrain.IsBuildable(x, y))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool TryPlaceBuilding(
        VillageDraft c,
        VillageSiteTerrain terrain,
        List<LandmarkPath> streets,
        List<VillageBuildingTemplate> built,
        List<Candidate> candidates,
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
            this.StreetCandidates(c, streets, template, role, order, candidates);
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

    private void StreetCandidates(
        VillageDraft c,
        List<LandmarkPath> streets,
        VillageBuildingTemplate template,
        VillageBuildingRole role,
        int order,
        List<Candidate> output)
    {
        foreach (LandmarkPath street in streets)
        {
            bool horizontal = MathF.Abs(street.Y1 - street.Y0) < 1e-4f;
            bool vertical = MathF.Abs(street.X1 - street.X0) < 1e-4f;
            if (!horizontal && !vertical)
            {
                continue;
            }

            if (horizontal)
            {
                int minTx = (int)MathF.Ceiling(MathF.Min(street.X0, street.X1) - 0.5f);
                int maxTx = (int)MathF.Floor(MathF.Max(street.X0, street.X1) - 0.5f);
                (int streetMinY, int streetMaxY) = VillageStreetLayout.CrossTileBounds(street.Y0, street.Width);

                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int turns = side < 0 ? 0 : 2;
                        (int w, int h) = template.RotatedSize(turns);
                        VillagePlot probe = new(template, role, style, 0, 0, (byte)turns, (byte)w, (byte)h);
                        (int f0x, int f0y) = VillageBlueprint.FrontTile(probe);
                        int originX = tx - f0x;
                        int originY = side < 0 ? streetMinY - 1 - h : streetMaxY + 2;
                        VillagePlot plot = probe with { OriginX = originX, OriginY = originY };
                        int fx = originX + f0x;
                        int fy = originY + f0y;
                        float score = Score(c, role, fx, fy, output.Count, order);
                        output.Add(new Candidate(plot, fx, fy, tx + 0.5f, street.Y0, score, output.Count));
                    }
                }
            }
            else
            {
                int minTy = (int)MathF.Ceiling(MathF.Min(street.Y0, street.Y1) - 0.5f);
                int maxTy = (int)MathF.Floor(MathF.Max(street.Y0, street.Y1) - 0.5f);
                (int streetMinX, int streetMaxX) = VillageStreetLayout.CrossTileBounds(street.X0, street.Width);

                for (int ty = minTy; ty <= maxTy; ty++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int turns = side < 0 ? 3 : 1;
                        (int w, int h) = template.RotatedSize(turns);
                        VillagePlot probe = new(template, role, style, 0, 0, (byte)turns, (byte)w, (byte)h);
                        (int f0x, int f0y) = VillageBlueprint.FrontTile(probe);
                        int originX = side < 0 ? streetMinX - 1 - w : streetMaxX + 2;
                        int originY = ty - f0y;
                        VillagePlot plot = probe with { OriginX = originX, OriginY = originY };
                        int fx = originX + f0x;
                        int fy = originY + f0y;
                        float score = Score(c, role, fx, fy, output.Count, order);
                        output.Add(new Candidate(plot, fx, fy, street.X0, ty + 0.5f, score, output.Count));
                    }
                }
            }
        }
    }

    private bool TryCommitBest(VillageDraft c, VillageSiteTerrain terrain, List<Candidate> candidates, int clearance)
    {
        // Ties keep generation order, so every platform commits the same candidate.
        candidates.Sort(static (a, b) => a.Score != b.Score ? a.Score.CompareTo(b.Score) : a.Index.CompareTo(b.Index));
        foreach (Candidate k in candidates)
        {
            if (!IsValid(c, terrain, k.Plot, clearance, k.FrontX, k.FrontY, k.StreetX, k.StreetY))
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

    // Lower is better. Shops sit close to the square; homes take any frontage, close to the street.
    private static float Score(VillageDraft c, VillageBuildingRole role, int fx, int fy, int candidate, int order)
    {
        float ex = fx + 0.5f - c.CenterX;
        float ey = fy + 0.5f - c.CenterY;
        float distance = MathF.Sqrt((ex * ex) + (ey * ey));
        float noise = (c.Hash(10_000 + (order * 8192) + candidate) & 0xFFFF) / 65535f;
        return role switch
        {
            VillageBuildingRole.Stall => distance,
            VillageBuildingRole.Smithy or VillageBuildingRole.Store or VillageBuildingRole.OreExchange or VillageBuildingRole.FoodMarket => distance + (noise * 4f),
            VillageBuildingRole.House => noise * 2f,
            VillageBuildingRole.Plaza or VillageBuildingRole.Shrine or _ => noise,
        };
    }

    // Cheap checks first (radius, square, other buildings, paths), terrain last: every terrain sample is expensive.
    private static bool IsValid(VillageDraft c, VillageSiteTerrain terrain, in VillagePlot plot, int clearance, int fx, int fy, float streetX, float streetY)
    {
        int minX = plot.OriginX;
        int minY = plot.OriginY;
        int maxX = minX + plot.Width - 1;
        int maxY = minY + plot.Height - 1;
        float limit = c.Radius - 0.5f;
        if (!c.WithinRadius(minX + 0.5f, minY + 0.5f, limit) || !c.WithinRadius(maxX + 0.5f, minY + 0.5f, limit) ||
            !c.WithinRadius(minX + 0.5f, maxY + 0.5f, limit) || !c.WithinRadius(maxX + 0.5f, maxY + 0.5f, limit))
        {
            return false;
        }

        float qx = Math.Clamp(c.CenterX, minX, maxX + 1) - c.CenterX;
        float qy = Math.Clamp(c.CenterY, minY, maxY + 1) - c.CenterY;
        if ((qx * qx) + (qy * qy) < SquareRadius * SquareRadius || c.OverlapsPlot(minX, minY, maxX, maxY, clearance))
        {
            return false;
        }

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (terrain.IsPath(x, y))
                {
                    return false;
                }
            }
        }

        // The path from the door to the street crosses open ground only (no wall of this or another building).
        float sx = fx + 0.5f;
        float sy = fy + 0.5f;
        float ddx = streetX - sx;
        float ddy = streetY - sy;
        int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt((ddx * ddx) + (ddy * ddy)) * 4f));
        for (int k = 0; k <= steps; k++)
        {
            float t = k / (float)steps;
            int tx = (int)MathF.Floor(sx + (ddx * t));
            int ty = (int)MathF.Floor(sy + (ddy * t));
            char cell = plot.CellAtWorld(tx, ty);
            if (terrain.IsPlot(tx, ty) || cell is not (VillageBuildingTemplate.EmptyCell or VillageBuildingTemplate.PorchCell or VillageBuildingTemplate.YardCell))
            {
                return false;
            }
        }

        // Dry ground at the site's level under the building and a tile around it, and a 4-connected buildable path to the street.
        for (int y = minY - 1; y <= maxY + 1; y++)
        {
            for (int x = minX - 1; x <= maxX + 1; x++)
            {
                if (!terrain.IsBuildable(x, y))
                {
                    return false;
                }
            }
        }

        int prevTx = (int)MathF.Floor(sx);
        int prevTy = (int)MathF.Floor(sy);
        for (int k = 0; k <= steps; k++)
        {
            float t = k / (float)steps;
            int tx = (int)MathF.Floor(sx + (ddx * t));
            int ty = (int)MathF.Floor(sy + (ddy * t));
            if (!terrain.IsBuildable(tx, ty))
            {
                return false;
            }

            if (k > 0 && tx != prevTx && ty != prevTy)
            {
                bool side1 = terrain.IsBuildable(tx, prevTy) && !terrain.IsPlot(tx, prevTy);
                bool side2 = terrain.IsBuildable(prevTx, ty) && !terrain.IsPlot(prevTx, ty);
                if (!side1 && !side2)
                {
                    return false;
                }
            }

            prevTx = tx;
            prevTy = ty;
        }

        return true;
    }

    private readonly record struct Candidate(VillagePlot Plot, int FrontX, int FrontY, float StreetX, float StreetY, float Score, int Index);
}
