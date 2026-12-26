// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Landmarks.Villages;

/// <summary>
/// Lists the places along a village's straight streets where one building could face the street from either side, with the
/// score of each. An east-west and a north-south street are the same street turned: "along" runs with it, "cross" across it.
/// </summary>
internal static class VillageStreetPlaces
{
    public static void List(
        VillageDraft draft,
        List<LandmarkPath> streets,
        VillageBuildingTemplate template,
        VillageBuildingRole role,
        VillageStyle style,
        int order,
        List<VillageCandidate> output)
    {
        foreach (LandmarkPath street in streets)
        {
            bool horizontal = MathF.Abs(street.Y1 - street.Y0) < 1e-4f;
            bool vertical = MathF.Abs(street.X1 - street.X0) < 1e-4f;
            if (!horizontal && !vertical)
            {
                continue;
            }

            float from = horizontal ? street.X0 : street.Y0;
            float to = horizontal ? street.X1 : street.Y1;
            float across = horizontal ? street.Y0 : street.X0;
            int first = (int)MathF.Ceiling(MathF.Min(from, to) - 0.5f);
            int last = (int)MathF.Floor(MathF.Max(from, to) - 0.5f);
            (int crossMin, int crossMax) = VillageStreetLayout.CrossTileBounds(across, street.Width);

            for (int along = first; along <= last; along++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    // The entrance faces the street.
                    int turns = horizontal ? (side < 0 ? 0 : 2) : (side < 0 ? 3 : 1);
                    (int w, int h) = template.RotatedSize(turns);
                    VillagePlot probe = new(template, role, style, 0, 0, (byte)turns, (byte)w, (byte)h);
                    (int f0x, int f0y) = VillageBlueprint.FrontTile(probe);
                    int originAlong = along - (horizontal ? f0x : f0y);
                    int originCross = side < 0 ? crossMin - 1 - (horizontal ? h : w) : crossMax + 2;
                    VillagePlot plot = probe with
                    {
                        OriginX = horizontal ? originAlong : originCross,
                        OriginY = horizontal ? originCross : originAlong,
                    };
                    int fx = plot.OriginX + f0x;
                    int fy = plot.OriginY + f0y;
                    float score = Score(draft, role, fx, fy, output.Count, order);
                    float streetX = horizontal ? along + 0.5f : street.X0;
                    float streetY = horizontal ? street.Y0 : along + 0.5f;
                    output.Add(new VillageCandidate(plot, fx, fy, streetX, streetY, score, output.Count));
                }
            }
        }
    }

    // Lower is better. Shops sit close to the square; homes take any frontage, close to the street.
    private static float Score(VillageDraft draft, VillageBuildingRole role, int fx, int fy, int candidate, int order)
    {
        float ex = fx + 0.5f - draft.CenterX;
        float ey = fy + 0.5f - draft.CenterY;
        float distance = MathF.Sqrt((ex * ex) + (ey * ey));
        float noise = (draft.Hash(10_000 + (order * 8192) + candidate) & 0xFFFF) / 65535f;
        return role switch
        {
            VillageBuildingRole.Stall => distance,
            VillageBuildingRole.Smithy or VillageBuildingRole.Store or VillageBuildingRole.OreExchange or VillageBuildingRole.FoodMarket => distance + (noise * 4f),
            VillageBuildingRole.House => noise * 2f,
            VillageBuildingRole.Plaza or VillageBuildingRole.Shrine or _ => noise,
        };
    }
}
