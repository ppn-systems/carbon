// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Terrain.Seams;

/// <summary>
/// Where snow lies over a green land it stands above it: a lit lip where its edge faces the light of the upper left, a
/// blue shade where it faces away, a half tone beyond the line, and patches of snow scattered into the green.
/// </summary>
internal static class SnowLip
{
    private const int FewestPatches = 3;
    private const int MostPatches = 7;
    private const int Within = 10;

    private static readonly ColorRgba s_shade = new(0x9A, 0xA6, 0xC8, 255);

    /// <summary>Gets whether the seam is one of snow over a green land.</summary>
    public static bool Lies(in SeamEdge seam) =>
        SnowLand.Is(seam.Strong) && SeamStrength.CastsShade(seam.Weak);

    /// <summary>Paints the lip and the half tone beside the line, as far as the cell holds them.</summary>
    public static void PaintEdge(
        ChunkMeshBuilder builder, in CellRect cell, in SeamEdge seam, ReadOnlySpan<sbyte> line, bool caps)
    {
        GroundEdge edge = seam.Edge;

        // The edge runs into the weaker ground: east or south of the snow it faces down or right, away from the light.
        bool shaded = edge.Inland > 0;
        int deep = shaded ? 2 : 1;
        ColorRgba lip = shaded ? s_shade : FreshSnow.Light;
        EdgeStrip.Paint(builder, in cell, in edge, line,
            new Strip(StripKind.Band, -1, deep, deep, 0u, 0, caps, new ColorPair(lip, lip), TerrainShader.Ground));
        EdgeStrip.Paint(builder, in cell, in edge, line,
            new Strip(StripKind.Band, 1, 1, 1, 0u, 0, caps, seam.WeakColor.Under(FreshSnow.Light, 0.5f), TerrainShader.Ground));
    }

    /// <summary>Paints the patches of snow that the cell of a green tile holds.</summary>
    public static void PaintPatches(
        ChunkMeshBuilder builder, in CellRect cell, in SeamEdge seam, ReadOnlySpan<sbyte> line, BiomeKind biome)
    {
        if (!seam.Cluster || biome != seam.Weak)
        {
            return;
        }

        ShoreRandom random = new(seam.Seed);
        GroundEdge edge = seam.Edge;
        int middle = random.Next(6, 15);
        for (int i = random.Next(FewestPatches, MostPatches); i > 0; i--)
        {
            int along = middle + random.Next(-7, 6);
            int width = random.Next(2, 5);
            int height = Math.Min(width, random.Next(2, 3));
            float position = edge.From + (along * ArtPixels.Size);
            int column = Math.Clamp(ArtPixels.At(position) - edge.FirstColumn, 0, line.Length - 1);

            // The patch starts at least two pixels beyond the line and ends within ten of it.
            int across = edge.Upright ? width : height;
            int near = line[column] + random.Next(2, Within - across);
            float perp = edge.Across(position, edge.Inland > 0 ? near : near + across);
            Vector2 at = edge.Upright ? new Vector2(perp, ArtPixels.Snap(position)) : new Vector2(ArtPixels.Snap(position), perp);
            Patch(builder, in cell, at, width, height, seam.StrongColor.At(along / edge.Pixels));
        }
    }

    // A low mound: its crown a pixel in from the sides and lit, its foot shaded.
    private static void Patch(ChunkMeshBuilder builder, in CellRect cell, Vector2 at, int width, int height, ColorRgba snow)
    {
        float pixel = ArtPixels.Size;
        float inset = width > 2 ? pixel : 0f;
        cell.Fill(builder, at.X + inset, at.Y, (width * pixel) - (2f * inset), pixel, FreshSnow.Light, TerrainShader.Ground);
        cell.Fill(builder, at.X, at.Y + pixel, width * pixel, (height - 1) * pixel, snow, TerrainShader.Ground);
        cell.Fill(builder, at.X + inset, at.Y + (height * pixel), (width * pixel) - (2f * inset), pixel, s_shade, TerrainShader.Ground);
    }
}
