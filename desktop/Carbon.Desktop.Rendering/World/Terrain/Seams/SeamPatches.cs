// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Terrain.Seams;

/// <summary>
/// Loose patches of the other ground beyond the line, three to seven together within ten art pixels of it, with more
/// than a tile of bare ground to the next cluster.
/// </summary>
internal static class SeamPatches
{
    /// <summary>A cluster sits on one tile side in this many along a seam.</summary>
    public const int Spacing = 3;

    /// <summary>Gets whether the side carries a cluster.</summary>
    public static bool HasCluster(in SeamEdge seam) => ((seam.Along % Spacing) + Spacing) % Spacing == 0;

    /// <summary>Paints the patches that the cell of a tile of <paramref name="biome"/> holds.</summary>
    public static void Paint(ChunkMeshBuilder builder, in CellRect cell, in SeamEdge seam, ReadOnlySpan<sbyte> line, BiomeKind biome)
    {
        if (!HasCluster(in seam))
        {
            return;
        }

        // A cluster lies on one side: mostly the upper ground scattered over the lower, sometimes the other way.
        ShoreRandom random = new(seam.Seed);
        bool onWeak = random.Chance(72);
        if (biome != (onWeak ? seam.Weak : seam.Strong))
        {
            return;
        }

        ColorPair color = onWeak ? seam.StrongColor : seam.WeakColor;
        GroundEdge edge = seam.Edge;
        int toward = onWeak ? 1 : -1;
        int middle = random.Next(6, 15);
        for (int i = random.Next(3, 7); i > 0; i--)
        {
            int along = middle + random.Next(-6, 5);
            int width = random.Next(1, 3);
            int height = random.Next(1, 2);
            float position = edge.From + (along * ArtPixels.Size);
            int column = Math.Clamp(ArtPixels.At(position) - edge.FirstColumn, 0, line.Length - 1);
            int depth = line[column] + (toward * random.Next(3, 10 - width));
            float perp = ArtPixels.Snap(edge.PerpFrom) + (edge.Inland * depth * ArtPixels.Size);
            Vector2 at = edge.Upright
                ? new Vector2(perp, ArtPixels.Snap(position))
                : new Vector2(ArtPixels.Snap(position), perp);
            ColorRgba ground = color.At(along / edge.Pixels);
            cell.Fill(builder, at.X, at.Y, width * ArtPixels.Size, height * ArtPixels.Size, ground, TerrainShader.Ground);
        }
    }
}
