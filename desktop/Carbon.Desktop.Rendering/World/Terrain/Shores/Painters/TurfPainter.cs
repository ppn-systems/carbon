// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Cliffs;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Painters;

/// <summary>
/// The edge of the turf, lit from the upper left. Over a face of earth it hangs a pixel or two in clumps with bare gaps,
/// roots below; where no face is seen a sunlit rim stands in broken clumps with blades out over the water.
/// </summary>
internal static class TurfPainter
{
    private static readonly ColorRgba s_root = new(0x4A, 0x36, 0x2C, 255);
    private static readonly ColorRgba s_pebble = new(0x86, 0x6C, 0x4E, 255);

    // What the sun turns a blade towards: well lighter than the darkest forest floor.
    private static readonly ColorRgba s_sun = new(0xD6, 0xEC, 0x86, 255);

    public static void Paint(in ShoreBrush brush, in ShoreEdgeRecord record)
    {
        ShoreRandom random = new(record.Seed);
        GroundEdge edge = record.Edge;
        ColorRgba turf = record.Land.At(0.5f);

        // The ground runs out to the edge itself.
        brush.Strip(0f, edge.Pixels, -1, 0, turf);
        if (!edge.ShowsItsFace)
        {
            Rim(in brush, in edge, turf, ref random);
            return;
        }

        for (float along = random.Next(0, 3); along < edge.Pixels - 2f; along += random.Next(6, 10))
        {
            int length = random.Next(3, 6);
            int hang = random.Next(1, 2);
            brush.Strip(along, length, -1, hang, CliffRock.Scale(turf, 0.9f));
            brush.Strip(along + 1, length - 2, 1, 1, CliffRock.Scale(turf, 1.12f));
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

    // Clumps of 3 to 6 pixels, 1 or 2 deep, with gaps, and here and there blades that stick out over the water.
    private static void Rim(in ShoreBrush brush, in GroundEdge edge, ColorRgba turf, ref ShoreRandom random)
    {
        ColorRgba lit = ColorRgba.MixOpaque(turf, s_sun, edge.IsShaded ? 0.34f : 0.5f);

        // East of the line the first pixel of water starts on it, on the other sides one pixel out.
        int first = edge.Inland < 0 ? 0 : 1;
        for (float along = random.Next(0, 2); along < edge.Pixels - 2f;)
        {
            int length = random.Next(3, 6);
            brush.Strip(along, length, 1, 1, lit);
            brush.Strip(along + 1, length - 2, 1, 2, lit);
            if (random.Chance(65))
            {
                float blade = along + random.Next(0, length - 1);
                for (int step = random.Next(2, 3) - 1; step >= 0; step--)
                {
                    brush.Fill(brush.At(blade, first + step), 0, 0, 1, 1, step == 0 ? turf : lit);
                }
            }

            along += length + random.Next(1, 3);
        }
    }
}
