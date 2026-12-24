// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// The border between two land biomes at the same height: the stronger one spills into the cell of the weaker one as a
/// ragged strip, tufts and loose specks. Everything is hashed from world coordinates and stays inside the receiving
/// cell, so chunks agree without knowing each other.
/// </summary>
internal sealed class BiomeBorderBaker(ChunkGroundSampler ground)
{
    private const int Segments = 8;
    private const float SegmentUnits = 4f;
    private static readonly ColorRgba s_shade = new(0, 0, 0, 64);

    /// <summary>
    /// Gets how strongly a biome spills over a neighbour (higher wins): snow, grass, forest, swamp, sand, rock, ash.
    /// Zero for water and for the biomes that neither give nor take.
    /// </summary>
    public static int Strength(BiomeKind biome)
    {
        int family = biome switch
        {
            BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks => 7,
            BiomeKind.LushPlains or BiomeKind.BlossomWoods or BiomeKind.Savanna => 6,
            BiomeKind.AncientForest or BiomeKind.TropicalJungle => 5,
            BiomeKind.MistySwamp => 4,
            BiomeKind.BeachSand or BiomeKind.DuneDesert => 3,
            BiomeKind.RedMesa => 2,
            BiomeKind.VolcanicAshland => 1,
            BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.SkyAbyss or BiomeKind.Cavern or _ => 0,
        };

        // Two biomes of one family still have one winner.
        return family == 0 ? 0 : (family * 32) + (int)biome;
    }

    /// <summary>Gets whether a biome casts a shade where it lies over a neighbour (grass stands above the ground).</summary>
    public static bool CastsShade(BiomeKind biome) => biome is BiomeKind.LushPlains or BiomeKind.BlossomWoods or
        BiomeKind.Savanna or BiomeKind.AncientForest or BiomeKind.TropicalJungle or BiomeKind.MistySwamp;

    /// <summary>Bakes what the stronger neighbours of one tile spill into it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Bake(ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float x, float y, in MapTile tile, float size, IVectorArtLibrary? art)
    {
        int own = Strength(tile.Biome);
        if (own == 0 || tile.IsSolid)
        {
            return;
        }

        for (int side = 0; side < 4; side++)
        {
            (int dx, int dy) = side switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };
            ref readonly MapTile neighbour = ref ground.Tile(lx + dx, ly + dy);
            if (this.Spills(in neighbour, in tile, own))
            {
                this.BakeSide(builder, side, lx, ly, wtx, wty, x, y, in neighbour, size, art);
            }
        }

        for (int corner = 0; corner < 4; corner++)
        {
            int cx = corner is 1 or 2 ? 1 : 0;
            int cy = corner >= 2 ? 1 : 0;
            int dx = (cx * 2) - 1;
            int dy = (cy * 2) - 1;
            ref readonly MapTile diagonal = ref ground.Tile(lx + dx, ly + dy);

            // A side neighbour that already spills covers the corner.
            if (!this.Spills(in diagonal, in tile, own) ||
                this.Spills(in ground.Tile(lx + dx, ly), in tile, own) ||
                this.Spills(in ground.Tile(lx, ly + dy), in tile, own))
            {
                continue;
            }

            float unit = size / 32f;
            ColorRgba color = ground.CornerColor(lx + cx, ly + cy, in diagonal, art);
            Vector2 at = new(x + (cx * size), y + (cy * size));
            uint h = TerrainSurface.Hash(wtx + cx, wty + cy, 0xC0A7u);
            int reach = 4 + (2 * (int)(h % 3u));
            for (int step = 0; step < reach / 2; step++)
            {
                Piece(builder, at, -dx * unit, -dy * unit, 0f, reach - (step * 2), step * 2, (step * 2) + 2, color, TerrainShader.Ground);
            }
        }
    }

    private bool Spills(in MapTile from, in MapTile onto, int ontoStrength) =>
        from.HeightLevel == onto.HeightLevel && !from.IsSolid && from.Biome != onto.Biome && Strength(from.Biome) > ontoStrength;

    // A rectangle given from a corner in two directions (signed world units per tile unit).
    private static void Piece(
        ChunkMeshBuilder builder, Vector2 origin, float unitX, float unitY, float x0, float x1, float y0, float y1, ColorRgba color, float mark)
    {
        Vector2 a = origin + new Vector2(x0 * unitX, y0 * unitY);
        Vector2 b = origin + new Vector2(x1 * unitX, y1 * unitY);
        builder.AddRectangle(new RectangleF(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y), MathF.Abs(b.X - a.X), MathF.Abs(b.Y - a.Y)), color, mark);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void BakeSide(
        ChunkMeshBuilder builder, int side, int lx, int ly, int wtx, int wty, float x, float y, in MapTile from, float size, IVectorArtLibrary? art)
    {
        float unit = size / 32f;
        bool horizontal = side is 0 or 2;
        int c0x = side == 1 ? lx + 1 : lx;
        int c0y = side == 2 ? ly + 1 : ly;
        ColorRgba first = ground.CornerColor(c0x, c0y, in from, art);
        ColorRgba last = ground.CornerColor(horizontal ? c0x + 1 : c0x, horizontal ? c0y : c0y + 1, in from, art);

        Vector2 origin = new(side == 1 ? x + size : x, side == 2 ? y + size : y);
        Vector2 along = (horizontal ? Vector2.UnitX : Vector2.UnitY) * unit;
        Vector2 inward = side switch { 0 => Vector2.UnitY, 1 => -Vector2.UnitX, 2 => -Vector2.UnitY, _ => Vector2.UnitX } * unit;
        bool shaded = CastsShade(from.Biome);

        uint h = TerrainSurface.Hash(wtx, wty, 0xB0D3u + (uint)side);
        Span<int> depth = stackalloc int[Segments];
        for (int i = 0; i < Segments; i++)
        {
            depth[i] = 2 + (4 * (int)(Draw(ref h) % 3u));
        }

        // The strip, merged over equal depths.
        for (int i = 0; i < Segments;)
        {
            int end = i + 1;
            while (end < Segments && depth[end] == depth[i])
            {
                end++;
            }

            float a0 = i * SegmentUnits;
            float a1 = end * SegmentUnits;
            if (shaded && side == 0)
            {
                Band(builder, origin, along, inward, a0, a1, depth[i], depth[i] + 2, s_shade, s_shade, 0f);
            }

            Band(builder, origin, along, inward, a0, a1, 0f, depth[i], Lerp(first, last, a0 / 32f), Lerp(first, last, a1 / 32f), TerrainShader.Ground);
            i = end;
        }

        int tufts = 5 + (int)(Draw(ref h) % 5u);
        for (int i = 0; i < tufts; i++)
        {
            int width = 2 + (int)(Draw(ref h) % 3u);
            float at = MathF.Min(32f - width, MathF.Floor((i + ((Draw(ref h) & 0xFF) / 256f)) * 32f / tufts));
            int d = depth[Math.Min(Segments - 1, (int)(at / SegmentUnits))];
            ColorRgba color = Lerp(first, last, at / 32f);
            int height = 2 + (int)(Draw(ref h) % 2u);
            this.Loose(builder, origin + (along * at), horizontal, inward, width, d - 1, d + height, Light(color), shaded);
        }

        int specks = 2 + (int)(Draw(ref h) % 3u);
        for (int i = 0; i < specks; i++)
        {
            float at = Draw(ref h) % 30u;
            int d = depth[Math.Min(Segments - 1, (int)(at / SegmentUnits))];
            int far = d + 4 + (int)(Draw(ref h) % 8u);
            far = Math.Min(far, 14);
            this.Loose(builder, origin + (along * at), horizontal, inward, 2, far, far + 2, Lerp(first, last, at / 32f), shaded);
        }
    }

    // One tuft or speck: `width` units along the edge, from `near` to `far` units into the cell, with its shade below.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Loose(
        ChunkMeshBuilder builder, Vector2 at, bool horizontal, Vector2 inward, float width, float near, float far, ColorRgba color, bool shaded)
    {
        float unit = inward.Length();
        Vector2 a = at + (inward * near);
        Vector2 b = at + (inward * far) + ((horizontal ? Vector2.UnitX : Vector2.UnitY) * (width * unit));
        Vector2 min = Vector2.Min(a, b);
        Vector2 max = Vector2.Max(a, b);
        if (shaded)
        {
            builder.AddRectangle(new RectangleF(min.X, max.Y, max.X - min.X, 2f * unit), s_shade);
        }

        builder.AddRectangle(new RectangleF(min.X, min.Y, max.X - min.X, max.Y - min.Y), color, TerrainShader.Ground);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Band(
        ChunkMeshBuilder builder, Vector2 origin, Vector2 along, Vector2 inward, float a0, float a1, float near, float far,
        ColorRgba first, ColorRgba last, float mark)
    {
        Vector2 p0 = origin + (along * a0) + (inward * near);
        Vector2 p1 = origin + (along * a1) + (inward * near);
        Vector2 p2 = origin + (along * a1) + (inward * far);
        Vector2 p3 = origin + (along * a0) + (inward * far);
        builder.AddTriangle(p0, p1, p2, first, last, last, mark);
        builder.AddTriangle(p0, p2, p3, first, last, first, mark);
    }

    private static uint Draw(ref uint h)
    {
        h ^= h << 13;
        h ^= h >> 17;
        h ^= h << 5;
        return h;
    }

    private static ColorRgba Lerp(ColorRgba a, ColorRgba b, float t) => new(
        (byte)(a.R + ((b.R - a.R) * t)), (byte)(a.G + ((b.G - a.G) * t)), (byte)(a.B + ((b.B - a.B) * t)), 255);

    private static ColorRgba Light(ColorRgba c) => new(
        (byte)Math.Min(255f, c.R * 1.07f), (byte)Math.Min(255f, c.G * 1.07f), (byte)Math.Min(255f, c.B * 1.04f), 255);
}
