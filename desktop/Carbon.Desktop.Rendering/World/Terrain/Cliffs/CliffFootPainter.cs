// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>The stepped shade and fallen stones at the foot of a ledge.</summary>
internal static class CliffFootPainter
{
    public const float ShadeNear = 6f;
    public const float ShadeFar = 6f;

    public static readonly ColorRgba Near = SunShadow.Shade(90);
    public static readonly ColorRgba Far = SunShadow.Shade(40);

    /// <summary>
    /// Stepped shade and fallen stones on a lower tile at the foot of the ledge straight north of it (the ledge's own
    /// tile cannot draw them: this tile's ground is baked after and would cover them).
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

        builder.AddRectangle(new RectangleF(x, y, tileSize, ShadeNear), Near);
        builder.AddRectangle(new RectangleF(x, y + ShadeNear, tileSize, ShadeFar), Far);

        CliffRock rock = CliffRock.For(north.Biome, art);
        uint h = CliffHash.Of(wtx, wty, 11);
        int stones = 2 + (int)(h % 2u);
        float slot = tileSize / stones;
        for (int i = 0; i < stones; i++)
        {
            uint sh = CliffHash.Of(wtx, wty, 20u + (uint)i);
            float sx = x + (i * slot) + (int)(sh % (uint)(slot - 5f));
            CliffStonePainter.Fallen(builder, sx, y + 1f + (int)((sh >> 8) % 4u), in rock);
        }
    }
}
