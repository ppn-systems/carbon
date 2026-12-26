// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// Sets the signs of the land into a picture in clusters: one of two to five signs in about half the 12 x 12 world squares,
/// so bare ground lies between them. A sign lies wholly inside its chunk with a tile to spare, and never on a building, a
/// road, a shore or the edge of the fog.
/// </summary>
internal static class LandSigns
{
    public const int Square = 12;

    private const int Size = Chunk2D.Size;
    private const int Margin = 1;
    private const int LandPercent = 36;
    private const int ShorePercent = 70;
    private const int OpenWaterPercent = 20;
    private const int PresenceSalt = 61;
    private const int PlaceSalt = 67;

    // Snow keeps its own white; the shade of a sign leans to the blue-violet of the ground's shadows.
    private static readonly ColorRgba s_snow = new(244, 248, 255, 255);

    public static void Stamp(in ChunkGround ground, ReadOnlySpan<bool> fog, Span<byte> picture)
    {
        Span<bool> taken = stackalloc bool[Size * Size];
        int originX = ground.ChunkX * Size;
        int originY = ground.ChunkY * Size;
        for (int sy = FloorDiv(originY, Square); sy <= FloorDiv(originY + Size - 1, Square); sy++)
        {
            for (int sx = FloorDiv(originX, Square); sx <= FloorDiv(originX + Size - 1, Square); sx++)
            {
                Cluster(in ground, fog, picture, taken, sx, sy);
            }
        }
    }

    private static void Cluster(in ChunkGround ground, ReadOnlySpan<bool> fog, Span<byte> picture, Span<bool> taken, int squareX, int squareY)
    {
        uint chance = TileHash.At(squareX, squareY, PresenceSalt);
        bool water = false;
        LandSign? sign = null;
        int wanted = 2 + (int)((chance >> 8) % 4);
        int set = 0;
        for (int attempt = 0; attempt < wanted * 4 && set < wanted; attempt++)
        {
            uint h = TileHash.At((squareX * 32) + attempt, squareY, PlaceSalt);
            int localX = (squareX * Square) + (int)(h % Square) - (ground.ChunkX * Size);
            int localY = (squareY * Square) + (int)((h >> 8) % Square) - (ground.ChunkY * Size);
            if ((uint)localX >= Size || (uint)localY >= Size)
            {
                continue;
            }

            // The first tile looked at says which land the cluster stands on.
            if (sign is null)
            {
                BiomeKind biome = (BiomeKind)ground.Biomes[(localY * Size) + localX];
                sign = LandSignSet.Of(biome);
                if (sign is null)
                {
                    continue;
                }

                water = WaterWading.IsWater(biome);
                int percent = water ? (NearShore(in ground, localX, localY) ? ShorePercent : OpenWaterPercent) : LandPercent;
                if (chance % 100 >= percent)
                {
                    return;
                }
            }

            if (Fits(in ground, fog, taken, sign, water, localX, localY))
            {
                Draw(sign, picture, taken, localX, localY);
                set++;
            }
        }
    }

    private static bool Fits(in ChunkGround ground, ReadOnlySpan<bool> fog, ReadOnlySpan<bool> taken, LandSign sign, bool water, int x, int y)
    {
        if (x < Margin || y < Margin || x + sign.Width > Size - Margin || y + sign.Height > Size - Margin)
        {
            return false;
        }

        for (int ty = y - Margin; ty < y + sign.Height + Margin; ty++)
        {
            for (int tx = x - Margin; tx < x + sign.Width + Margin; tx++)
            {
                int tile = (ty * Size) + tx;
                BiomeKind biome = (BiomeKind)ground.Biomes[tile];
                bool inner = tx >= x && ty >= y && tx < x + sign.Width && ty < y + sign.Height;
                if (WaterWading.IsWater(biome) != water || (inner && (LandSignSet.Of(biome) != sign || taken[tile])) ||
                    fog[((ty + InkEdge.Reach) * InkEdge.Padded) + tx + InkEdge.Reach] || IsBuilt(ground.Pixels, tile))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsBuilt(ReadOnlySpan<byte> pixels, int tile)
    {
        ColorRgba color = new(pixels[tile * 4], pixels[(tile * 4) + 1], pixels[(tile * 4) + 2], 255);
        return color == MinimapPalette.Roof || color == MinimapPalette.Wall || color == MinimapPalette.Paving;
    }

    private static bool NearShore(in ChunkGround ground, int x, int y)
    {
        const int BorderTiles = 5;
        for (int ty = Math.Max(0, y - BorderTiles); ty <= Math.Min(Size - 1, y + BorderTiles); ty++)
        {
            for (int tx = Math.Max(0, x - BorderTiles); tx <= Math.Min(Size - 1, x + BorderTiles); tx++)
            {
                if (!WaterWading.IsWater((BiomeKind)ground.Biomes[(ty * Size) + tx]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void Draw(LandSign sign, Span<byte> picture, Span<bool> taken, int x, int y)
    {
        for (int row = 0; row < sign.Height; row++)
        {
            for (int column = 0; column < sign.Width; column++)
            {
                int tile = ((y + row) * Size) + x + column;
                taken[tile] = true;
                char cell = sign.Rows[row][column];
                if (cell == '.')
                {
                    continue;
                }

                Span<byte> pixel = picture.Slice(tile * 4, 4);
                ColorRgba ground = new(pixel[0], pixel[1], pixel[2], 255);
                ColorRgba tone = cell switch
                {
                    '*' => s_snow,
                    '+' => Tone(ground, sign.Light),
                    '%' => Tone(ground, sign.Body),
                    _ => Tone(ground, sign.Shade),
                };
                pixel[0] = tone.R;
                pixel[1] = tone.G;
                pixel[2] = tone.B;
            }
        }
    }

    // Light bands turn to warm yellow, dark bands to blue-violet.
    private static ColorRgba Tone(ColorRgba ground, float factor) =>
        factor >= 1f
            ? MinimapPalette.Scale(new ColorRgba(ground.R, ground.G, (byte)(ground.B * (2f - factor)), 255), factor)
            : new ColorRgba(
                (byte)(ground.R * factor * (0.94f + (0.06f * factor))),
                (byte)(ground.G * factor * (0.96f + (0.04f * factor))),
                (byte)Math.Min(255f, (ground.B * factor) + ((1f - factor) * 34f)),
                255);

    private static int FloorDiv(int value, int by) => (int)Math.Floor(value / (double)by);
}
