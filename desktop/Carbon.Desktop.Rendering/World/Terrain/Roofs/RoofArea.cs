// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>Where the roof of a room is drawn, and the foot line it is sorted by with everything that stands.</summary>
internal sealed class RoofArea(float tileSize, HousesInView houses, IrregularRoofLayout layout)
{
    /// <summary>Gets the rectangle the roof of a rectangular room is drawn in.</summary>
    public RectangleF RectOf(in RoofRoom room)
    {
        float left = (room.MinX * tileSize) - RoofGeometry.Eave;
        float right = ((room.MaxX + 1) * tileSize) + RoofGeometry.Eave;
        float top = (room.MinY * tileSize) - RoofGeometry.Lift - RoofGeometry.Eave;
        float bottom = ((room.MaxY + 1) * tileSize) - HouseFrontLayout.Height;
        return new RectangleF(left, top, right - left, bottom - top);
    }

    /// <summary>Gets the rectangle one run of an irregular roof is drawn in.</summary>
    public RectangleF RectOf(in RoofRun run) =>
        new(run.X0 * tileSize, (run.Row * tileSize) - RoofGeometry.Lift + 1f, (run.X1 - run.X0) * tileSize, layout.HeightOf(in run));

    /// <summary>
    /// Gets whether the roof of a room is drawn over a body: it reaches into its box, and the body stands north of the
    /// foot line of that part of the roof.
    /// </summary>
    public bool Covers(int room, in RectangleF body)
    {
        RoofRoom info = houses.Room(room);
        float foot = body.Y + body.Height;
        if (info.IsRectangular)
        {
            return foot < (info.MaxY + 1) * tileSize && Meet(this.RectOf(in info), in body);
        }

        ReadOnlySpan<RoofRun> runs = layout.RunsOf(room);
        for (int i = 0; i < runs.Length; i++)
        {
            if (foot < (runs[i].Row + runs[i].Rows) * tileSize && Meet(this.RectOf(in runs[i]), in body))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Meet(in RectangleF a, in RectangleF b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;
}
