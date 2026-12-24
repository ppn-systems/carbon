// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>The line where land meets water: its 45 degree cuts and the direction toward it.</summary>
internal sealed class ShorelineBaker(ChunkGroundSampler ground)
{
    // The direction from a water tile toward the land beside it (sum of the land side neighbours, normalised), or
    // zero when no side touches land.
    /// <summary>Gets the direction from a water tile toward the land beside it, or zero.</summary>
    public Vector2 ToShore(int lx, int ly)
    {
        Vector2 sum = Vector2.Zero;
        for (int i = 0; i < 4; i++)
        {
            int dx = i switch { 0 => 1, 1 => -1, _ => 0 };
            int dy = i switch { 2 => 1, 3 => -1, _ => 0 };
            MapTile n = ground.Tile(lx + dx, ly + dy);
            if (!TerrainSurface.IsWater(n.Biome))
            {
                sum += new Vector2(dx, dy);
            }
        }

        return sum == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(sum);
    }

    /// <summary>Gets whether the other kind of surface touches the tile.</summary>
    public bool IsNearWater(int lx, int ly, in MapTile self)
    {
        bool selfWater = TerrainSurface.IsWater(self.Biome);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (TerrainSurface.IsWater(ground.Tile(lx + dx, ly + dy).Biome) != selfWater)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Marching-squares style corner cut: when both edge neighbours of a corner (and the diagonal one) are the
    // other kind of surface (water against land) at the same height, the water takes the half-tile triangle of
    // the corner, shaded with the water's own corner colours. A staircase shoreline becomes a straight 45
    // degree line. Land/land and water/water borders need no cut: they blend through the corner colours.
    /// <summary>Bakes the 45 degree water corners of one land tile.</summary>
    public void BakeCuts(
        ChunkMeshBuilder builder, int lx, int ly, float x, float y, in MapTile tile, float s, IVectorArtLibrary? art)
    {
        if (TerrainSurface.IsWater(tile.Biome))
        {
            return;
        }

        ref readonly MapTile n = ref ground.Tile(lx, ly - 1);
        ref readonly MapTile so = ref ground.Tile(lx, ly + 1);
        ref readonly MapTile w = ref ground.Tile(lx - 1, ly);
        ref readonly MapTile e = ref ground.Tile(lx + 1, ly);

        TryCut(builder, in tile, in n, in w, in ground.Tile(lx - 1, ly - 1), (lx, ly), (lx + 1, ly), (lx, ly + 1), new Vector2(x, y), new Vector2(x + s, y), new Vector2(x, y + s), art);
        TryCut(builder, in tile, in n, in e, in ground.Tile(lx + 1, ly - 1), (lx + 1, ly), (lx + 1, ly + 1), (lx, ly), new Vector2(x + s, y), new Vector2(x + s, y + s), new Vector2(x, y), art);
        TryCut(builder, in tile, in so, in w, in ground.Tile(lx - 1, ly + 1), (lx, ly + 1), (lx, ly), (lx + 1, ly + 1), new Vector2(x, y + s), new Vector2(x, y), new Vector2(x + s, y + s), art);
        TryCut(builder, in tile, in so, in e, in ground.Tile(lx + 1, ly + 1), (lx + 1, ly + 1), (lx, ly + 1), (lx + 1, ly), new Vector2(x + s, y + s), new Vector2(x, y + s), new Vector2(x + s, y), art);

        void TryCut(
            ChunkMeshBuilder b,
            in MapTile self,
            in MapTile a,
            in MapTile c,
            in MapTile diag,
            (int X, int Y) k0,
            (int X, int Y) k1,
            (int X, int Y) k2,
            Vector2 corner,
            Vector2 p1,
            Vector2 p2,
            IVectorArtLibrary? repo)
        {
            if (!TerrainSurface.IsWater(a.Biome) || !TerrainSurface.IsWater(c.Biome) || !TerrainSurface.IsWater(diag.Biome) ||
                a.HeightLevel != self.HeightLevel || c.HeightLevel != self.HeightLevel || diag.HeightLevel != self.HeightLevel)
            {
                return;
            }

            b.AddTriangle(
                corner,
                p1,
                p2,
                ground.CornerColor(k0.X, k0.Y, in a, repo),
                ground.CornerColor(k1.X, k1.Y, in a, repo),
                ground.CornerColor(k2.X, k2.Y, in a, repo));
        }
    }
}
