// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Painters;

/// <summary>Clumps of reeds standing in the water, which bend with the wind.</summary>
internal static class ReedPainter
{
    private static readonly ColorRgba s_stalk = new(0x78, 0x92, 0x4C, 255);
    private static readonly ColorRgba s_stalkDark = new(0x4E, 0x66, 0x38, 255);
    private static readonly ColorRgba s_head = new(0x6A, 0x46, 0x2C, 255);
    private static readonly ColorRgba s_foot = new(0x16, 0x20, 0x28, 110);

    public static void Paint(ChunkMeshBuilder builder, in ShoreBrush brush, in ShoreEdgeRecord record)
    {
        ShoreRandom random = new(record.Seed ^ 0x2EEDu);
        if (!random.Chance(30))
        {
            return;
        }

        int along = random.Next(3, 14);
        int stalks = random.Next(3, 5);
        Vector2 foot = brush.At(along + 2, random.Next(2, 4));
        brush.Fill(foot, -3, 0, (stalks * 2) + 2, 2, s_foot);
        int first = builder.VertexCount;
        for (int i = 0; i < stalks; i++)
        {
            int height = random.Next(5, 9);
            int x = (i * 2) - 2;
            brush.Fill(foot, x, -height, 1, height, (i & 1) == 0 ? s_stalk : s_stalkDark);
            if (random.Chance(55))
            {
                brush.Fill(foot, x, -height, 1, 3, s_head);
            }
        }

        if (builder.VertexCount > first)
        {
            builder.BendAboveFoot(first, ArtPixels.Size * 2f);
        }
    }
}
