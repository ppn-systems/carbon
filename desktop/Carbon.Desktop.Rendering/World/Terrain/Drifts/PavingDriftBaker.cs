// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Terrain.Drifts;

/// <summary>
/// Where the paving of a sandy or a snowy land ends, what of the land lies over its curb: the counterpart of the grass
/// tufts of green lands. Only open ground at the paving's own height drifts, never a floor under a roof.
/// </summary>
internal sealed class PavingDriftBaker(ChunkGroundSampler ground)
{
    /// <summary>Bakes the drifts of one paved tile, after its paving.</summary>
    /// <param name="builder">The mesh.</param>
    /// <param name="world">The world.</param>
    /// <param name="lx">The tile, local to the chunk the ground was read for.</param>
    /// <param name="ly">The tile, local to the chunk.</param>
    /// <param name="corner">Its upper left corner in world units.</param>
    /// <param name="tile">The tile in the world.</param>
    /// <param name="art">The art, for the colours of the land.</param>
    public void Bake(
        ChunkMeshBuilder builder, ChunkWorld2D world, int lx, int ly, Vector2 corner, (int X, int Y) tile, IVectorArtLibrary? art)
    {
        if (world.Buildings.Roofs.IsRoofedAt(tile.X, tile.Y))
        {
            return;
        }

        float s = world.TileSize;
        for (int side = 0; side < 4; side++)
        {
            (int dx, int dy) = side switch { 0 => (0, -1), 1 => (0, 1), 2 => (-1, 0), _ => (1, 0) };
            int tx = tile.X + dx;
            int ty = tile.Y + dy;
            ref readonly MapTile beyond = ref ground.Tile(lx + dx, ly + dy);
            DriftLand land = LandOf(beyond.Biome);
            if (land == DriftLand.None || beyond.HeightLevel != ground.Tile(lx, ly).HeightLevel ||
                world.Buildings.TryGetStructure(tx, ty, out _) || world.Buildings.Roofs.IsRoofedAt(tx, ty))
            {
                continue;
            }

            // The side's two ends, in corners of the chunk and in world units.
            int firstX = lx + Math.Max(0, dx);
            int firstY = ly + Math.Max(0, dy);
            Vector2 along = dx == 0 ? Vector2.UnitX : Vector2.UnitY;
            DriftEdge edge = new(corner + new Vector2(Math.Max(0, dx) * s, Math.Max(0, dy) * s), along, new Vector2(-dx, -dy));
            DriftPainter.Paint(
                builder,
                in edge,
                land,
                TileVariation.TileHash(tile.X, (tile.Y * 4) + side),
                ground.CornerColor(firstX, firstY, in beyond, art),
                ground.CornerColor(firstX + (int)along.X, firstY + (int)along.Y, in beyond, art),
                LightOf(beyond.Biome, art));
        }
    }

    private static DriftLand LandOf(BiomeKind biome) => biome switch
    {
        BiomeKind.BeachSand or BiomeKind.DuneDesert => DriftLand.Sand,
        BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks => DriftLand.Snow,
        BiomeKind.LushPlains or BiomeKind.BlossomWoods or BiomeKind.Savanna or BiomeKind.AncientForest or
        BiomeKind.TropicalJungle or BiomeKind.MistySwamp or BiomeKind.RedMesa or BiomeKind.VolcanicAshland or
        BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.SkyAbyss or BiomeKind.Cavern or _ => DriftLand.None,
    };

    // The lightest of the colours the land is painted in.
    private static ColorRgba LightOf(BiomeKind biome, IVectorArtLibrary? art)
    {
        Vector3 light = new(232f, 208f, 160f);
        if (art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? land))
        {
            light = Vector3.Zero;
            foreach (Vector3 colour in land.Surface.Colors)
            {
                light = colour.X + colour.Y + colour.Z > light.X + light.Y + light.Z ? colour : light;
            }
        }

        return TerrainSurface.ToColor(light);
    }
}
