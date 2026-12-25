// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// Grass that hangs a pixel or two over the edge in clumps with bare gaps, lit from the upper left, and the roots in the
/// face of earth below it.
/// </summary>
internal static class TurfPainter
{
    private static readonly ColorRgba s_root = new(0x4A, 0x36, 0x2C, 255);
    private static readonly ColorRgba s_pebble = new(0x86, 0x6C, 0x4E, 255);

    public static void Paint(in ShoreBrush brush, in ShoreEdgeRecord record)
    {
        ShoreRandom random = new(record.Seed);
        GroundEdge edge = record.Edge;
        ColorRgba turf = record.Land.At(0.5f);
        float shade = edge.ShowsItsFace || edge.IsShaded ? 0.9f : 1.1f;

        // The ground runs out to the edge itself.
        brush.Strip(0f, edge.Pixels, -1, 0, turf);
        for (float along = random.Next(0, 3); along < edge.Pixels - 2f; along += random.Next(6, 10))
        {
            int length = random.Next(3, 6);
            int hang = random.Next(1, 2);
            brush.Strip(along, length, -1, hang, ColorShade.Of(turf, shade));
            brush.Strip(along + 1, length - 2, 1, 1, ColorShade.Of(turf, 1.12f));
        }

        if (!edge.ShowsItsFace)
        {
            return;
        }

        for (int i = random.Next(1, 2); i > 0; i--)
        {
            int along = random.Next(1, (int)edge.Pixels - 3);
            brush.Fill(brush.At(along, 1), 0, 0, 1, random.Next(2, 3), s_root);
        }

        if (random.Chance(45))
        {
            brush.Fill(brush.At(random.Next(2, (int)edge.Pixels - 4), 2), 0, 0, 2, 1, s_pebble);
        }
    }
}
