// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// Lays out a wide, spacious village along paved boulevards (ADR-027). A standard-block central plaza with roof pillars,
/// campfire and guard sits at the square; main boulevards and side lanes branch out from the plaza promenade. Every
/// building is generated (<see cref="VillageBuildingGenerator"/>), placed clear of every other plot, and connected to a
/// street with paved stone/plank walkways. No decorative props, fake wells, barrels, or empty fields.
/// </summary>
internal sealed class VillagePlanner(VillageStyle style) : ILandmarkPlanner
{
    private const int MaxHouses = 14;
    private const int MinHouses = 8;
    private const float MainStreetWidth = 2.2f;
    private const float LaneWidth = 1.6f;
    private const float SpurWidth = 1.0f;
    private const float SquareRadius = 4.2f;
    private const float ArmStartOffset = 4.6f;
    private const int FootprintTries = 6;
    private const int MaxHouseFailures = 3;
    private const int LayoutVariants = 4;
    private const int MinHousesWanted = 5;
    private const int MaxSetback = 3;
    private const float MaxSpurLength = 12f;

    // Paving (ADR-027 revision 3): the plaza promenade radius, how far past its last junction a street runs on, and how close
    // a door path or another street must come to count as joining a street.
    private const float PlazaRadius = 5.5f;
    private const float StreetTail = 1f;
    private const float JunctionTolerance = 0.05f;
    private const float MinPavingReach = 0.72f; // >= sqrt(2)/2: a diagonal line paves a 4-connected staircase
    private const float MainStreetPavingReach = 1.45f; // the main boulevard reads 3 tiles wide

    // Door direction (outwards) of a building turned by 0..3 clockwise quarter turns.
    private static readonly (int X, int Y)[] s_doorDirections = [(0, 1), (-1, 0), (0, -1), (1, 0)];

    public void Plan(LandmarkPlanContext c)
    {
        // A street layout that leaves too little dry land for homes (a lake or a river bend) is laid out again another way.
        SiteTerrain terrain = new(c);
        List<Candidate> candidates = new(1024);
        Draft? best = null;
        for (int variant = 0; variant < LayoutVariants; variant++)
        {
            terrain.ClearMarks();
            Draft draft = new(c, variant * 5000);
            this.PlanVariant(draft, terrain, candidates);
            if (best is null || draft.Rank > best.Rank)
            {
                best = draft;
            }

            if (draft.Houses >= MinHousesWanted)
            {
                break;
            }
        }

        List<LandmarkPath> paths = PruneStreets(best!.Paths, best.StreetCount);
        foreach (LandmarkPath path in paths)
        {
            c.Add(path);
        }

        Pave(c, terrain, best, paths);

        foreach (VillagePlot plot in best.Plots)
        {
            c.Add(plot);
        }
    }

    private void PlanVariant(Draft c, SiteTerrain terrain, List<Candidate> candidates)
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

        foreach (LandmarkPath street in LayStreets(c, terrain))
        {
            c.Paths.Add(street);
            terrain.MarkPath(street);
        }

        c.StreetCount = c.Paths.Count;

        List<LandmarkPath> streets = [.. c.Paths];
        List<VillageBuildingTemplate> built = [];
        int houses = MinHouses + (int)(c.Hash(600) % (MaxHouses - MinHouses + 1));
        VillageBuildingRole[] order = [VillageBuildingRole.Smithy, VillageBuildingRole.Store, VillageBuildingRole.Stall];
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

    private static bool IsPlotAreaBuildable(SiteTerrain terrain, in VillagePlot plot)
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

    // The main street (two or three arms radiating from outside the plaza) and three or four side lanes.
    private static List<LandmarkPath> LayStreets(Draft c, SiteTerrain terrain)
    {
        float heading = c.Hash01(700) * MathF.Tau;
        List<float> headings = [heading, heading + MathF.PI + ((c.Hash01(701) - 0.5f) * 0.7f)];
        if (c.Hash(702) % 2 == 0)
        {
            headings.Add(heading + (MathF.PI * 0.5f) + ((c.Hash01(703) - 0.5f) * 0.8f));
        }

        List<LandmarkPath> streets = [];
        List<(int First, int Count, float Length, float Angle, float Bend)> arms = [];
        float reach = c.Radius - ArmStartOffset - 1.5f;
        for (int i = 0; i < Math.Min(headings.Count, 3); i++)
        {
            float bend = (c.Hash01(710 + i) - 0.5f) * 0.6f;
            float sx = c.CenterX + (LandmarkPlanContext.Cos(headings[i]) * ArmStartOffset);
            float sy = c.CenterY + (LandmarkPlanContext.Sin(headings[i]) * ArmStartOffset);
            int first = streets.Count;
            float length = AddArm(c, terrain, streets, sx, sy, headings[i], bend, reach, MainStreetWidth);
            if (length > 0f)
            {
                arms.Add((first, streets.Count - first, length, headings[i], bend));
            }
        }

        int lanes = arms.Count == 0 ? 0 : 3 + (int)(c.Hash(720) % 2);
        for (int i = 0; i < lanes; i++)
        {
            (int first, int count, float length, float armAngle, float armBend) = arms[(int)(c.Hash(721 + i) % (uint)arms.Count)];
            float at = length * (0.40f + (c.Hash01(725 + i) * 0.45f));
            (float sx, float sy, int segment) = PointAlong(streets, first, count, at);
            float angle = armAngle + (segment * armBend);
            float side = (c.Hash(730 + i) & 1) == 0 ? 1f : -1f;
            float laneAngle = angle + (side * ((MathF.PI / 2f) + ((c.Hash01(735 + i) - 0.5f) * 0.6f)));
            float laneLength = 10f + (c.Hash01(740 + i) * 8f);
            _ = AddArm(c, terrain, streets, sx, sy, laneAngle, (c.Hash01(745 + i) - 0.5f) * 0.5f, laneLength, LaneWidth);
        }

        return streets;
    }

    // The point at a distance along an arm's segments, and which of its segments (0 or 1) it lies on.
    private static (float X, float Y, int Segment) PointAlong(List<LandmarkPath> streets, int first, int count, float distance)
    {
        for (int i = first; i < first + count; i++)
        {
            LandmarkPath s = streets[i];
            float dx = s.X1 - s.X0;
            float dy = s.Y1 - s.Y0;
            float length = MathF.Sqrt((dx * dx) + (dy * dy));
            if (distance <= length || i == first + count - 1)
            {
                float t = length <= 1e-6f ? 0f : Math.Clamp(distance / length, 0f, 1f);
                return (s.X0 + (dx * t), s.Y0 + (dy * t), i - first);
            }

            distance -= length;
        }

        return (streets[first].X0, streets[first].Y0, 0);
    }

    // Drops every street no door path and no kept street joins, and ends each street a tile past its last junction, so no
    // lane runs on to a beach or a river bank with nothing on it. Repeats until stable: dropping a lane can free the end of
    // the arm it branched from.
    private static List<LandmarkPath> PruneStreets(List<LandmarkPath> paths, int streetCount)
    {
        List<LandmarkPath> streets = paths.GetRange(0, streetCount);
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int i = streets.Count - 1; i >= 0; i--)
            {
                LandmarkPath street = streets[i];
                float needed = -1f;
                for (int k = streetCount; k < paths.Count; k++)
                {
                    needed = MathF.Max(needed, JunctionAlong(street, paths[k].X1, paths[k].Y1, atStart: true));
                }

                for (int j = 0; j < streets.Count; j++)
                {
                    if (j != i)
                    {
                        needed = MathF.Max(needed, JunctionAlong(street, streets[j].X0, streets[j].Y0, atStart: false));
                    }
                }

                float dx = street.X1 - street.X0;
                float dy = street.Y1 - street.Y0;
                float length = MathF.Sqrt((dx * dx) + (dy * dy));
                if (needed < 0f)
                {
                    streets.RemoveAt(i);
                    changed = true;
                }
                else if (needed + StreetTail < length - 0.01f)
                {
                    float keep = (needed + StreetTail) / length;
                    streets[i] = street with { X1 = street.X0 + (dx * keep), Y1 = street.Y0 + (dy * keep) };
                    changed = true;
                }
            }
        }

        streets.AddRange(paths.GetRange(streetCount, paths.Count - streetCount));
        return streets;
    }

    // How far along a street a point joins it (tiles from the street's start), or -1 when it does not join it. Another street
    // starting where this one starts (the square, where every main arm begins) is not a junction; a door path there is.
    private static float JunctionAlong(in LandmarkPath street, float x, float y, bool atStart)
    {
        if (street.DistanceSquaredTo(x, y) > JunctionTolerance * JunctionTolerance)
        {
            return -1f;
        }

        float along = MathF.Sqrt(((x - street.X0) * (x - street.X0)) + ((y - street.Y0) * (y - street.Y0)));
        return along < 0.01f && !atStart ? -1f : along;
    }

    // Paves the square and every tile along a street or a door path with a floor structure (ADR-027 revision 3): dry level
    // ground only, never inside a plot or a garden, except the step in front of each door, so the paving reaches the door
    // (the materializer leaves a step that already holds a porch deck or yard paving as it is). Where paving meets paving or
    // a building's apron only at a corner, the tile beside the corner is paved too, so the network is walkable edge to edge.
    private static void Pave(LandmarkPlanContext c, SiteTerrain terrain, Draft draft, List<LandmarkPath> paths)
    {
        HashSet<(int X, int Y)> steps = [];
        foreach (VillagePlot plot in draft.Plots)
        {
            _ = steps.Add(VillageBlueprint.FrontTile(plot));
        }

        List<(int X, int Y)> paved = [];
        HashSet<(int X, int Y)> set = [];
        for (int y = terrain.MinY; y <= terrain.MaxY; y++)
        {
            for (int x = terrain.MinX; x <= terrain.MaxX; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                bool onPath = ((px - c.CenterX) * (px - c.CenterX)) + ((py - c.CenterY) * (py - c.CenterY)) <= PlazaRadius * PlazaRadius;
                for (int k = 0; k < paths.Count && !onPath; k++)
                {
                    float reach = paths[k].Width >= MainStreetWidth ? MainStreetPavingReach : MathF.Max(paths[k].Width * 0.5f, MinPavingReach);
                    onPath = paths[k].DistanceSquaredTo(px, py) <= reach * reach;
                }

                if (steps.Contains((x, y)) || (onPath && CanPave(terrain, draft, x, y)))
                {
                    paved.Add((x, y));
                    _ = set.Add((x, y));
                }
            }
        }

        for (int i = 0; i < paved.Count; i++)
        {
            (int x, int y) = paved[i];
            for (int dy = -1; dy <= 1; dy += 2)
            {
                for (int dx = -1; dx <= 1; dx += 2)
                {
                    if (!IsWalkway(draft, set, x + dx, y + dy) || IsWalkway(draft, set, x + dx, y) || IsWalkway(draft, set, x, y + dy))
                    {
                        continue;
                    }

                    (int X, int Y) side = CanPave(terrain, draft, x + dx, y) ? (x + dx, y) : (x, y + dy);
                    if (CanPave(terrain, draft, side.X, side.Y) && set.Add(side))
                    {
                        paved.Add(side);
                    }
                }
            }
        }

        foreach ((int x, int y) in paved)
        {
            c.AddPaved(x, y);
        }
    }

    private static bool CanPave(SiteTerrain terrain, Draft draft, int x, int y) =>
        terrain.IsBuildable(x, y) && !draft.OverlapsPlot(x, y, x, y, margin: 0);

    // Paving, or a building's porch, paved yard or frontage.
    private static bool IsWalkway(Draft draft, HashSet<(int X, int Y)> paved, int x, int y)
    {
        if (paved.Contains((x, y)))
        {
            return true;
        }

        foreach (VillagePlot plot in draft.Plots)
        {
            if (plot.CellAtWorld(x, y) is VillageBuildingTemplate.PorchCell or VillageBuildingTemplate.YardCell)
            {
                return true;
            }
        }

        return false;
    }

    // Adds a street arm of two bent segments that stops where the ground stops being buildable. Returns its length.
    private static float AddArm(Draft c, SiteTerrain terrain, List<LandmarkPath> streets, float x, float y, float angle, float bend, float maxLength, float width)
    {
        float half = maxLength * 0.5f;
        float total = 0f;
        for (int segment = 0; segment < 2; segment++)
        {
            float a = angle + (segment * bend);
            float dx = LandmarkPlanContext.Cos(a);
            float dy = LandmarkPlanContext.Sin(a);
            int prevTx = (int)MathF.Floor(x);
            int prevTy = (int)MathF.Floor(y);
            if (!terrain.IsBuildable(prevTx, prevTy))
            {
                break;
            }

            float length = 0f;
            while (length < half)
            {
                float nx = x + (dx * (length + 0.5f));
                float ny = y + (dy * (length + 0.5f));
                int tx = (int)MathF.Floor(nx);
                int ty = (int)MathF.Floor(ny);
                if (!terrain.IsBuildable(tx, ty) || !WithinRadius(c, nx, ny, c.Radius - 1f))
                {
                    break;
                }

                if (tx != prevTx && ty != prevTy && !terrain.IsBuildable(tx, prevTy) && !terrain.IsBuildable(prevTx, ty))
                {
                    break;
                }

                prevTx = tx;
                prevTy = ty;
                length += 0.5f;
            }

            if (length < 1f)
            {
                break;
            }

            float ex = x + (dx * length);
            float ey = y + (dy * length);
            streets.Add(new LandmarkPath(x, y, ex, ey, width));
            total += length;
            x = ex;
            y = ey;
            if (length < half)
            {
                break;
            }
        }

        return total;
    }

    private bool TryPlaceBuilding(
        Draft c,
        SiteTerrain terrain,
        List<LandmarkPath> streets,
        List<VillageBuildingTemplate> built,
        List<Candidate> candidates,
        VillageBuildingRole role,
        int order)
    {
        int clearance = 3 + (int)(c.Hash(800 + order) % 2);
        float gap = c.Hash(820 + order) % 2 * 0.5f;
        bool compact = false;
        for (int attempt = 0; attempt < FootprintTries; attempt++)
        {
            ulong seed = c.Seed ^ ((ulong)c.Hash(900 + (order * 16) + attempt) << 32) ^ c.Hash(1900 + (order * 16) + attempt);
            VillageBuildingTemplate template = VillageBuildingGenerator.Generate(role, seed, c.Structures, compact);
            if (role != VillageBuildingRole.Stall && built.Exists(t => t.HasSameFootprint(template)))
            {
                continue; // Every building of a village has its own footprint: roll another.
            }

            // Frontage on a street first; when none is left, stand back anywhere with a longer path to the nearest street.
            candidates.Clear();
            this.StreetCandidates(c, streets, template, role, order, gap, candidates);
            if (this.TryCommitBest(c, terrain, candidates, clearance))
            {
                built.Add(template);
                return true;
            }

            candidates.Clear();
            this.BackCandidates(c, terrain, streets, template, role, order, candidates);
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
        Draft c,
        List<LandmarkPath> streets,
        VillageBuildingTemplate template,
        VillageBuildingRole role,
        int order,
        float gap,
        List<Candidate> output)
    {
        foreach (LandmarkPath street in streets)
        {
            float dx = street.X1 - street.X0;
            float dy = street.Y1 - street.Y0;
            float length = MathF.Sqrt((dx * dx) + (dy * dy));
            if (length < 0.5f)
            {
                continue;
            }

            dx /= length;
            dy /= length;
            for (float t = 0f; t <= length; t += 1f)
            {
                float px = street.X0 + (dx * t);
                float py = street.Y0 + (dy * t);
                for (int side = -1; side <= 1; side += 2)
                {
                    float nx = -dy * side;
                    float ny = dx * side;
                    int turns = FacingTurns(-nx, -ny);
                    (int w, int h) = template.RotatedSize(turns);
                    VillagePlot probe = new(template, role, style, 0, 0, (byte)turns, (byte)w, (byte)h);
                    (int f0x, int f0y) = VillageBlueprint.FrontTile(probe);

                    // Set back from the street by a varied distance, so the frontage is not one straight row.
                    for (int extra = 0; extra < MaxSetback; extra++)
                    {
                        float setback = (street.Width * 0.5f) + 1f + gap + extra;
                        int fx = (int)MathF.Floor(px + (nx * setback));
                        int fy = (int)MathF.Floor(py + (ny * setback));
                        VillagePlot plot = probe with { OriginX = fx - f0x, OriginY = fy - f0y };
                        float score = Score(c, role, fx, fy, output.Count, order) + (extra * 0.6f);
                        output.Add(new Candidate(plot, fx, fy, px, py, score, output.Count));
                    }
                }
            }
        }
    }

    private void BackCandidates(
        Draft c,
        SiteTerrain terrain,
        List<LandmarkPath> streets,
        VillageBuildingTemplate template,
        VillageBuildingRole role,
        int order,
        List<Candidate> output)
    {
        float limit = c.Radius - 0.5f;
        for (int oy = terrain.MinY; oy <= terrain.MaxY; oy++)
        {
            for (int ox = terrain.MinX; ox <= terrain.MaxX; ox++)
            {
                for (int turns = 0; turns < 4; turns++)
                {
                    (int w, int h) = template.RotatedSize(turns);
                    if (!WithinRadius(c, ox + 0.5f, oy + 0.5f, limit) || !WithinRadius(c, ox + w - 0.5f, oy + h - 0.5f, limit))
                    {
                        continue;
                    }

                    VillagePlot plot = new(template, role, style, ox, oy, (byte)turns, (byte)w, (byte)h);
                    (int fx, int fy) = VillageBlueprint.FrontTile(plot);
                    if (!NearestStreetPoint(streets, fx + 0.5f, fy + 0.5f, out float px, out float py, out float distance) || distance > MaxSpurLength)
                    {
                        continue;
                    }

                    (int doorX, int doorY) = s_doorDirections[turns];
                    float facing = ((doorX * (px - fx - 0.5f)) + (doorY * (py - fy - 0.5f))) / MathF.Max(distance, 0.01f);
                    if (facing < 0.6f)
                    {
                        continue;
                    }

                    float score = Score(c, role, fx, fy, output.Count, order) + 3f + distance;
                    output.Add(new Candidate(plot, fx, fy, px, py, score, output.Count));
                }
            }
        }
    }

    private bool TryCommitBest(Draft c, SiteTerrain terrain, List<Candidate> candidates, int clearance)
    {
        // Ties keep generation order, so every platform commits the same candidate.
        candidates.Sort(static (a, b) => a.Score != b.Score ? a.Score.CompareTo(b.Score) : a.Index.CompareTo(b.Index));
        foreach (Candidate k in candidates)
        {
            if (!this.IsValid(c, terrain, k.Plot, clearance, k.FrontX, k.FrontY, k.StreetX, k.StreetY))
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
    private static float Score(Draft c, VillageBuildingRole role, int fx, int fy, int candidate, int order)
    {
        float ex = fx + 0.5f - c.CenterX;
        float ey = fy + 0.5f - c.CenterY;
        float distance = MathF.Sqrt((ex * ex) + (ey * ey));
        float noise = (c.Hash(10_000 + (order * 8192) + candidate) & 0xFFFF) / 65535f;
        return role switch
        {
            VillageBuildingRole.Stall => distance,
            VillageBuildingRole.Smithy or VillageBuildingRole.Store => distance + (noise * 4f),
            VillageBuildingRole.House => noise * 2f,
            VillageBuildingRole.Plaza or VillageBuildingRole.Shrine or _ => noise,
        };
    }

    private static bool NearestStreetPoint(List<LandmarkPath> streets, float x, float y, out float px, out float py, out float distance)
    {
        px = 0f;
        py = 0f;
        float best = float.MaxValue;
        foreach (LandmarkPath s in streets)
        {
            float dx = s.X1 - s.X0;
            float dy = s.Y1 - s.Y0;
            float len2 = (dx * dx) + (dy * dy);
            float t = len2 <= 1e-6f ? 0f : Math.Clamp((((x - s.X0) * dx) + ((y - s.Y0) * dy)) / len2, 0f, 1f);
            float qx = s.X0 + (dx * t);
            float qy = s.Y0 + (dy * t);
            float d2 = ((qx - x) * (qx - x)) + ((qy - y) * (qy - y));
            if (d2 < best)
            {
                best = d2;
                px = qx;
                py = qy;
            }
        }

        distance = MathF.Sqrt(best);
        return streets.Count > 0;
    }

    private static int FacingTurns(float dirX, float dirY)
    {
        int best = 0;
        float bestDot = float.MinValue;
        for (int t = 0; t < 4; t++)
        {
            float dot = (s_doorDirections[t].X * dirX) + (s_doorDirections[t].Y * dirY);
            if (dot > bestDot)
            {
                bestDot = dot;
                best = t;
            }
        }

        return best;
    }

    // Cheap checks first (radius, square, other buildings, paths), terrain last: every terrain sample is expensive.
    private bool IsValid(Draft c, SiteTerrain terrain, in VillagePlot plot, int clearance, int fx, int fy, float streetX, float streetY)
    {
        int minX = plot.OriginX;
        int minY = plot.OriginY;
        int maxX = minX + plot.Width - 1;
        int maxY = minY + plot.Height - 1;
        float limit = c.Radius - 0.5f;
        if (!WithinRadius(c, minX + 0.5f, minY + 0.5f, limit) || !WithinRadius(c, maxX + 0.5f, minY + 0.5f, limit) ||
            !WithinRadius(c, minX + 0.5f, maxY + 0.5f, limit) || !WithinRadius(c, maxX + 0.5f, maxY + 0.5f, limit))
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

    private static bool WithinRadius(Draft c, float x, float y, float limit)
    {
        float ex = x - c.CenterX;
        float ey = y - c.CenterY;
        return (ex * ex) + (ey * ey) <= limit * limit;
    }

    /// <summary>One attempt at the village's streets and buildings, committed to the context only if it is kept.</summary>
    private sealed class Draft(LandmarkPlanContext context, int salt)
    {
        public List<LandmarkPath> Paths { get; } = [];

        // Paths[..StreetCount] are the streets and lanes; the rest are door paths.
        public int StreetCount { get; set; }

        public List<VillagePlot> Plots { get; } = [];

        public PointOfInterest Poi => context.Poi;

        public float CenterX => context.CenterX;

        public float CenterY => context.CenterY;

        public float Radius => context.Radius;

        public ulong Seed => context.Seed ^ (ulong)salt;

        public StructureCatalog Structures => context.Structures;

        public int Houses
        {
            get
            {
                int count = 0;
                foreach (VillagePlot p in this.Plots)
                {
                    if (p.Role == VillageBuildingRole.House)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        // Enough homes first, then as many buildings as possible.
        public int Rank => (this.Houses >= MinHousesWanted ? 1000 : 0) + this.Plots.Count;

        public uint Hash(int i) => context.Hash(i + salt);

        public float Hash01(int i) => context.Hash01(i + salt);

        public bool OverlapsPlot(int minX, int minY, int maxX, int maxY, int margin)
        {
            foreach (VillagePlot p in this.Plots)
            {
                if (minX - margin <= p.OriginX + p.Width - 1 && maxX + margin >= p.OriginX &&
                    minY - margin <= p.OriginY + p.Height - 1 && maxY + margin >= p.OriginY)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private readonly record struct Candidate(VillagePlot Plot, int FrontX, int FrontY, float StreetX, float StreetY, float Score, int Index);

    /// <summary>
    /// Terrain, paths and plots of the site. Terrain is sampled lazily and remembered.
    /// </summary>
    private sealed class SiteTerrain
    {
        private const byte BuildableKnown = 1;
        private const byte Buildable = 2;
        private const byte PathFlag = 16;
        private const byte PlotFlag = 32;

        private readonly LandmarkPlanContext _context;
        private readonly int _x0;
        private readonly int _y0;
        private readonly int _size;
        private readonly byte[] _cells;

        public SiteTerrain(LandmarkPlanContext context)
        {
            _context = context;
            int r = (int)MathF.Ceiling(context.Radius) + 2;
            _x0 = context.Poi.TileX - r;
            _y0 = context.Poi.TileY - r;
            _size = (2 * r) + 1;
            _cells = new byte[_size * _size];
        }

        public int MinX => _x0 + 1;

        public int MinY => _y0 + 1;

        public int MaxX => _x0 + _size - 2;

        public int MaxY => _y0 + _size - 2;

        public bool IsBuildable(int x, int y)
        {
            int i = this.IndexOf(x, y);
            if (i < 0)
            {
                return false;
            }

            if ((_cells[i] & BuildableKnown) == 0)
            {
                _cells[i] |= (byte)(BuildableKnown | (_context.IsBuildableTile(x, y) ? Buildable : 0));
            }

            return (_cells[i] & Buildable) != 0;
        }

        public void ClearMarks()
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i] &= unchecked((byte)~(PathFlag | PlotFlag));
            }
        }

        public bool IsPath(int x, int y)
        {
            int i = this.IndexOf(x, y);
            return i >= 0 && (_cells[i] & PathFlag) != 0;
        }

        public bool IsPlot(int x, int y)
        {
            int i = this.IndexOf(x, y);
            return i >= 0 && (_cells[i] & PlotFlag) != 0;
        }

        // A tile is on a path when its centre lies within the path's half width plus half a tile.
        public void MarkPath(in LandmarkPath path)
        {
            float reach = (path.Width * 0.5f) + 0.45f;
            int minX = (int)MathF.Floor(MathF.Min(path.X0, path.X1) - reach);
            int maxX = (int)MathF.Floor(MathF.Max(path.X0, path.X1) + reach);
            int minY = (int)MathF.Floor(MathF.Min(path.Y0, path.Y1) - reach);
            int maxY = (int)MathF.Floor(MathF.Max(path.Y0, path.Y1) + reach);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int i = this.IndexOf(x, y);
                    if (i >= 0 && path.DistanceSquaredTo(x + 0.5f, y + 0.5f) <= reach * reach)
                    {
                        _cells[i] |= PathFlag;
                    }
                }
            }
        }

        public void MarkPlot(in VillagePlot plot)
        {
            for (int y = plot.OriginY; y < plot.OriginY + plot.Height; y++)
            {
                for (int x = plot.OriginX; x < plot.OriginX + plot.Width; x++)
                {
                    int i = this.IndexOf(x, y);
                    if (i >= 0)
                    {
                        _cells[i] |= PlotFlag;
                    }
                }
            }
        }

        private int IndexOf(int x, int y)
        {
            int lx = x - _x0;
            int ly = y - _y0;
            return (uint)lx < (uint)_size && (uint)ly < (uint)_size ? (ly * _size) + lx : -1;
        }
    }
}
