// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Landmarks.Villages;

/// <summary>
/// Where the signs of a village stand (ADR-152 D4): beside the outer end of each main street that reaches far enough from
/// the square, on dry ground of the village's level, off every path, paved tile and plot. A street with no such tile has no
/// sign. Nothing else of the plan moves for them.
/// </summary>
internal static class VillageSigns
{
    /// <summary>A main street that ends nearer than this to the centre is no entrance, in tiles.</summary>
    internal const float EntranceTiles = 12f;

    // How far back along the street from its end, and how far from its centre line, a sign is looked for.
    private const int BackTiles = 4;
    private const int FirstSide = 2;
    private const int LastSide = 3;

    public static void Place(
        LandmarkPlanContext context,
        VillageSiteTerrain terrain,
        VillageDraft draft,
        List<LandmarkPath> paths,
        IReadOnlySet<(int X, int Y)> paved)
    {
        foreach (LandmarkPath street in paths)
        {
            if (street.Width < VillageStreetLayout.MainStreetWidth)
            {
                continue;
            }

            float dx = street.X1 - context.CenterX;
            float dy = street.Y1 - context.CenterY;
            if ((dx * dx) + (dy * dy) < EntranceTiles * EntranceTiles)
            {
                continue;
            }

            if (TryFind(context, terrain, draft, paths, paved, in street, out (int X, int Y) sign))
            {
                context.AddSign(sign.X, sign.Y);
            }
        }
    }

    private static bool TryFind(
        LandmarkPlanContext context,
        VillageSiteTerrain terrain,
        VillageDraft draft,
        List<LandmarkPath> paths,
        IReadOnlySet<(int X, int Y)> paved,
        in LandmarkPath street,
        out (int X, int Y) found)
    {
        bool horizontal = MathF.Abs(street.Y1 - street.Y0) < 1e-4f;
        int endX = (int)MathF.Floor(street.X1);
        int endY = (int)MathF.Floor(street.Y1);
        int backX = horizontal ? Math.Sign(street.X0 - street.X1) : 0;
        int backY = horizontal ? 0 : Math.Sign(street.Y0 - street.Y1);

        // North of an east-west street, so the board stands clear of the way; either side of a north-south one.
        int first = horizontal || (context.Hash(3100 + endX + (endY * 31)) & 1) == 0 ? -1 : 1;
        for (int side = FirstSide; side <= LastSide; side++)
        {
            for (int back = 0; back < BackTiles; back++)
            {
                for (int turn = 0; turn < 2; turn++)
                {
                    int sign = turn == 0 ? first : -first;
                    int x = endX + (backX * back) + (horizontal ? 0 : sign * side);
                    int y = endY + (backY * back) + (horizontal ? sign * side : 0);
                    if (IsFree(context, terrain, draft, paths, paved, x, y))
                    {
                        found = (x, y);
                        return true;
                    }
                }
            }
        }

        found = default;
        return false;
    }

    private static bool IsFree(
        LandmarkPlanContext context,
        VillageSiteTerrain terrain,
        VillageDraft draft,
        List<LandmarkPath> paths,
        IReadOnlySet<(int X, int Y)> paved,
        int x,
        int y)
    {
        if (!terrain.IsBuildable(x, y) || paved.Contains((x, y)) || draft.OverlapsPlot(x, y, x, y, margin: 0) ||
            !draft.WithinRadius(x + 0.5f, y + 0.5f, context.Radius))
        {
            return false;
        }

        foreach (LandmarkPath path in paths)
        {
            float reach = path.Reach;
            if (path.DistanceSquaredTo(x + 0.5f, y + 0.5f) <= reach * reach)
            {
                return false;
            }
        }

        return true;
    }
}
