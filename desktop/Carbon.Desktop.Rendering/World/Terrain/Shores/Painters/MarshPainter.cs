// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Painters;

/// <summary>The edge of a swamp: puddles in the mud and patches of scum on the water, in clusters with bare stretches.</summary>
internal static class MarshPainter
{
    private static readonly ColorRgba s_glint = new(0x8A, 0x9A, 0x86, 255);
    private static readonly ColorRgba s_scum = new(0x6E, 0x7D, 0x3A, 255);
    private static readonly ColorRgba s_scumLit = new(0x8C, 0x9C, 0x4A, 255);
    private static readonly ColorRgba s_scumDark = new(0x4C, 0x5A, 0x30, 255);

    public static void Puddles(in ShoreBrush brush, in ShoreEdgeRecord record)
    {
        ShoreRandom random = new(record.Seed ^ 0x9D1u);
        if (!random.Chance(55))
        {
            return;
        }

        ColorRgba water = ColorRgba.MixOpaque(record.Water.At(0.5f), new ColorRgba(0x2A, 0x30, 0x24, 255), 0.55f);
        for (int i = random.Next(1, 3); i > 0; i--)
        {
            Vector2 at = brush.At(random.Next(2, 16), -random.Next(2, 6));
            int width = random.Next(3, 5);
            brush.Fill(at, 1, 0, width - 1, 1, water);
            brush.Fill(at, 0, 1, width + 1, 1, water);
            brush.Fill(at, 1, 2, width - 2, 1, water);
            brush.Fill(at, 1, 1, 2, 1, s_glint);
        }
    }

    public static void Scum(in ShoreBrush brush, in ShoreEdgeRecord record)
    {
        ShoreRandom random = new(record.Seed ^ 0x5C0u);
        if (!random.Chance(50))
        {
            return;
        }

        int middle = random.Next(4, 17);
        for (int i = random.Next(5, 8); i > 0; i--)
        {
            int offset = random.Next(-5, 4);
            int @out = random.Next(1, 7);
            int width = random.Next(2, 4);

            // A patch and its shadow end where the side does.
            Vector2 at = brush.At(Math.Clamp(middle + offset, 0, Math.Max(0, (int)record.Edge.Pixels - width - 1)), @out);
            brush.Fill(at, 1, 1, width, 1, s_scumDark);
            brush.Fill(at, 0, 0, width, 1, s_scum);
            if (width > 2)
            {
                brush.Fill(at, 0, -1, 2, 1, s_scumLit);
            }
        }
    }
}
