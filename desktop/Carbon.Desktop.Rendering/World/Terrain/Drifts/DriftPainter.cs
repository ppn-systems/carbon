// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Drifts;

/// <summary>
/// Lays the tongues of one side: clumps of uneven length with bare curb between, sand one to three cells deep and snow up
/// to four, heavier on the north and the west. A lip turned from the light throws a shade, one turned to it is lit.
/// </summary>
internal static class DriftPainter
{
    // The cells of a side that lie wholly in its tile.
    private const int Cells = 21;
    private const int ShortestTongue = 7;
    private const int LongestTongue = 14;

    private static readonly ColorRgba s_snowShade = new(0xBA, 0xC9, 0xE0, 255);
    private static readonly ColorRgba s_sandShade = SunShadow.Shade(72);

    /// <summary>Lays what drifts over one side.</summary>
    /// <param name="builder">The mesh.</param>
    /// <param name="edge">The side.</param>
    /// <param name="land">What drifts.</param>
    /// <param name="hash">A hash of the side in the world.</param>
    /// <param name="first">The ground at the west or north end of the side.</param>
    /// <param name="last">The ground at the other end.</param>
    /// <param name="light">The land's light tone.</param>
    public static void Paint(
        ChunkMeshBuilder builder, in DriftEdge edge, DriftLand land, uint hash, ColorRgba first, ColorRgba last, ColorRgba light)
    {
        bool snow = land == DriftLand.Snow;
        bool heavy = snow && edge.LipInShade;
        uint bare = snow ? (heavy ? 10u : 36u) : 24u;
        int shallowest = snow && heavy ? 3 : 2;
        int deepest = snow && heavy ? 4 : 3;
        Span<int> depth = stackalloc int[Cells];
        int at = (int)(hash % 4u);
        for (int i = 0; at <= Cells - ShortestTongue; i++)
        {
            uint roll = TileVariation.TileHash((int)(hash >> 3), i);
            if (roll % 100u < bare)
            {
                at += 3 + (int)((roll >> 8) % 5u);
                continue;
            }

            int length = Math.Min(ShortestTongue + (int)((roll >> 4) % (LongestTongue - ShortestTongue + 1)), Cells - at);
            Tongue(depth.Slice(at, length), shallowest + (int)((roll >> 12) % (uint)(deepest - shallowest + 1)), roll);
            at += length + (int)((roll >> 16) % 3u);
        }

        for (int from = 0, to = 1; from < Cells; from = to++)
        {
            while (to < Cells && depth[to] == depth[from])
            {
                to++;
            }

            if (depth[from] == 0)
            {
                continue;
            }

            if (snow)
            {
                Snow(builder, in edge, from, to, depth[from]);
            }
            else
            {
                ColorRgba body = ColorRgba.MixOpaque(first, last, (from + to) * 0.5f / Cells);
                Sand(builder, in edge, from, to, depth[from], body, light);
            }
        }
    }

    // A tongue rises to one crest, nearer one end than the other, as the wind left it, and runs out to a cell at both.
    private static void Tongue(Span<int> columns, int deep, uint roll)
    {
        float crest = 0.2f + (0.6f * ((roll >> 18) % 8u) / 7f);
        for (int i = 0; i < columns.Length; i++)
        {
            float along = (i + 0.5f) / columns.Length;
            float rise = along < crest ? along / crest : (1f - along) / (1f - crest);
            columns[i] = Math.Max(1, (int)MathF.Round(deep * MathF.Sqrt(rise)));
        }
    }

    private static void Sand(ChunkMeshBuilder builder, in DriftEdge edge, int from, int to, int deep, ColorRgba body, ColorRgba light)
    {
        edge.Fill(builder, from, to, 0, deep, body);
        if (edge.LipInShade)
        {
            edge.Fill(builder, from, to, deep, deep + 1, s_sandShade);
        }
        else
        {
            edge.Fill(builder, from, to, deep - 1, deep, ColorRgba.MixOpaque(body, light, 0.55f));
        }
    }

    // The bank straddles the side: a cell of it lies out on the ground, so no straight line is left under it.
    private static void Snow(ChunkMeshBuilder builder, in DriftEdge edge, int from, int to, int deep)
    {
        if (to - from > 2)
        {
            edge.Fill(builder, from + 1, to - 1, -1, 0, FreshSnow.Light);
        }

        int lower = edge.LipInShade ? deep - 1 : deep;
        edge.Fill(builder, from, to, 0, lower, FreshSnow.Light);
        if (lower < deep)
        {
            edge.Fill(builder, from, to, lower, deep, s_snowShade);
        }
    }
}
