// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>The shade and fallen stones at the foot of a ledge.</summary>
internal static class CliffFootPainter
{
    private const float P = ArtPixels.Size;

    public const float ShadeNear = 2f * P;
    public const float ShadeFar = P;

    public static readonly ColorRgba Near = SunShadow.Shade(90);
    public static readonly ColorRgba Far = SunShadow.Shade(40);

    /// <summary>
    /// Shade and fallen stones on a lower tile at the foot of the ledge straight north of it (the ledge's own tile cannot
    /// draw them: this tile's ground is baked after and would cover them). The shade follows the foot of each stone.
    /// </summary>
    public static void Bake(CliffBaker.ISurroundings around, ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float x, float y, in MapTile tile, float tileSize, IVectorArtLibrary? art)
    {
        ref readonly MapTile north = ref around.TileAt(lx, ly - 1);
        if (north.HeightLevel <= tile.HeightLevel || north.Biome == BiomeKind.ShallowWater || WaterWading.IsWater(tile.Biome))
        {
            return;
        }

        // A chamfered (diagonal) corner has no straight foot: its face draws its own.
        if (CliffShape.IsChamfered(around, lx, ly - 1))
        {
            return;
        }

        int line = wty - 1;
        for (int k = CliffCourse.First(x); CliffCourse.Start(k, line, CliffFacePainter.FootSalt) < x + tileSize; k++)
        {
            float start = MathF.Max(CliffCourse.Start(k, line, CliffFacePainter.FootSalt), x);
            float end = MathF.Min(CliffCourse.Start(k + 1, line, CliffFacePainter.FootSalt), x + tileSize);
            if (end <= start)
            {
                continue;
            }

            float foot = y + CliffFaceStone.Of(k, line).Bottom;
            builder.AddRectangle(new RectangleF(start, foot, end - start, ShadeNear), Near);
            builder.AddRectangle(new RectangleF(start, foot + ShadeNear, end - start, ShadeFar), Far);
        }

        CliffRock rock = CliffRock.For(north.Biome, art);
        uint h = CliffHash.Of(wtx, wty, 11);
        int stones = 1 + (int)(h % 2u);
        float slot = tileSize / stones;
        for (int i = 0; i < stones; i++)
        {
            uint sh = CliffHash.Of(wtx, wty, 20u + (uint)i);
            float sx = x + (i * slot) + (int)(sh % (uint)(slot - 5f));
            CliffStonePainter.Fallen(builder, sx, y + 4f + (int)((sh >> 8) % 4u), in rock);
        }
    }
}
