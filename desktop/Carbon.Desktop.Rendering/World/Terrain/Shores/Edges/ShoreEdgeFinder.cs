// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.VectorArt;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;

/// <summary>
/// Finds where land meets water at the same height: the straight sides of land tiles and the 45 degree cuts of their
/// corners, which way each corner of an edge turns and whether deep water lies near.
/// </summary>
internal sealed class ShoreEdgeFinder(ChunkGroundSampler ground)
{
    private const int DeepSearch = 2;

    // Corners of the chunk and a tile around it; each is searched once, though two edges end there.
    private const int CornerStride = Chunk2D.Size + 3;
    private readonly byte[] _corners = new byte[CornerStride * CornerStride];

    /// <summary>Gets whether the other kind of surface touches the tile.</summary>
    public bool IsNearWater(int lx, int ly, in MapTile self)
    {
        bool selfWater = WaterWading.IsWater(self.Biome);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (WaterWading.IsWater(ground.Tile(lx + dx, ly + dy).Biome) != selfWater)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether the water takes the half-tile triangle of a corner (0 NW, 1 NE, 2 SE, 3 SW): both edge neighbours of
    /// the corner and the diagonal one are water at the land tile's height.
    /// </summary>
    public bool IsCut(int lx, int ly, int corner)
    {
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        if (WaterWading.IsWater(tile.Biome))
        {
            return false;
        }

        (int cx, int cy) = TileSides.Corner(corner);
        int dx = (cx * 2) - 1;
        int dy = (cy * 2) - 1;
        return this.IsWaterAt(lx + dx, ly, tile.HeightLevel) && this.IsWaterAt(lx, ly + dy, tile.HeightLevel) &&
            this.IsWaterAt(lx + dx, ly + dy, tile.HeightLevel);
    }

    /// <summary>Gets whether a side of a land tile is a straight shore: water across it and no cut that replaces it.</summary>
    public bool IsOpenSide(int lx, int ly, int side)
    {
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        (int dx, int dy) = TileSides.Offset(side);
        return !WaterWading.IsWater(tile.Biome) && this.IsWaterAt(lx + dx, ly + dy, tile.HeightLevel) &&
            !this.IsCut(lx, ly, side) && !this.IsCut(lx, ly, (side + 1) % TileSides.Count);
    }

    /// <summary>Adds the edges of the chunk whose north west tile is (<paramref name="baseX"/>, <paramref name="baseY"/>).</summary>
    public void Find(ShoreEdges edges, int baseX, int baseY, float size, IVectorArtLibrary? art)
    {
        edges.Clear();
        Array.Clear(_corners);
        for (int ly = -1; ly <= Chunk2D.Size; ly++)
        {
            for (int lx = -1; lx <= Chunk2D.Size; lx++)
            {
                ref readonly MapTile tile = ref ground.Tile(lx, ly);
                if (ShoreStyles.Of(tile.Biome) is { } style && this.IsNearWater(lx, ly, in tile))
                {
                    this.AddTile(edges, style, lx, ly, baseX, baseY, size, art);
                }
            }
        }
    }

    private void AddTile(ShoreEdges edges, ShoreStyle style, int lx, int ly, int baseX, int baseY, float size, IVectorArtLibrary? art)
    {
        for (int corner = 0; corner < TileSides.Count; corner++)
        {
            if (this.IsCut(lx, ly, corner))
            {
                this.AddCut(edges, style, lx, ly, corner, baseX, baseY, size, art);
            }
        }

        for (int side = 0; side < TileSides.Count; side++)
        {
            if (this.IsOpenSide(lx, ly, side))
            {
                this.AddSide(edges, style, lx, ly, side, baseX, baseY, size, art);
            }
        }
    }

    private void AddSide(ShoreEdges edges, ShoreStyle style, int lx, int ly, int side, int baseX, int baseY, float size, IVectorArtLibrary? art)
    {
        bool upright = side is 1 or 3;
        (int dx, int dy) = TileSides.Offset(side);
        float x = (baseX + lx) * size;
        float y = (baseY + ly) * size;
        float perp = side switch { 0 => y, 1 => x + size, 2 => y + size, _ => x };
        float from = upright ? y : x;
        GroundEdge edge = new(from, from + size, perp, perp, -(dx + dy), upright)
        {
            RunsOnFrom = upright ? this.IsOpenSide(lx, ly - 1, side) : this.IsOpenSide(lx - 1, ly, side),
            RunsOnTo = upright ? this.IsOpenSide(lx, ly + 1, side) : this.IsOpenSide(lx + 1, ly, side),
        };

        // The two ends, west to east or north to south, as corner points of the tile grid.
        (int ax, int ay) = (side == 1 ? lx + 1 : lx, side == 2 ? ly + 1 : ly);
        (int bx, int by) = upright ? (ax, ay + 1) : (ax + 1, ay);
        ShoreCorners corners = new(
            this.Turn(lx, ly, side, -1), this.Turn(lx, ly, side, 1), this.LeastLine(ax, ay), this.LeastLine(bx, by));
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        ref readonly MapTile water = ref ground.Tile(lx + dx, ly + dy);
        edges.Add(new ShoreEdgeRecord(
            edge, style, tile.Biome, corners, lx, ly, side, TerrainSurface.Hash(baseX + lx, baseY + ly, 0x5A01u + (uint)side),
            new ColorPair(ground.CornerColor(ax, ay, in water, art), ground.CornerColor(bx, by, in water, art)),
            new ColorPair(ground.CornerColor(ax, ay, in tile, art), ground.CornerColor(bx, by, in tile, art)), tile.HeightLevel));
    }

    // +1 where the land turns the corner (its own side there is a shore too), -1 where the water does (land goes on
    // beside the water across), 0 where the coast runs on or a cut takes over.
    private int Turn(int lx, int ly, int side, int toward)
    {
        bool upright = side is 1 or 3;
        int next = upright ? (toward < 0 ? 0 : 2) : (toward < 0 ? 3 : 1);
        if (this.IsOpenSide(lx, ly, next))
        {
            return 1;
        }

        (int dx, int dy) = TileSides.Offset(side);
        (int ux, int uy) = TileSides.Offset(next);
        return this.IsOpenSide(lx + dx + ux, ly + dy + uy, (next + 2) % TileSides.Count) ? -1 : 0;
    }

    private void AddCut(ShoreEdges edges, ShoreStyle style, int lx, int ly, int corner, int baseX, int baseY, float size, IVectorArtLibrary? art)
    {
        (int cx, int cy) = TileSides.Corner(corner);
        float x = (baseX + lx) * size;
        float y = (baseY + ly) * size;

        // The hypotenuse runs from the corner's east-west neighbour corner to its north-south one. Cuts across from each
        // other would leave nothing of the tile (an islet of one), so they go only halfway.
        float leg = this.IsCut(lx, ly, (corner + 2) % TileSides.Count) ? 0.3f : 1f;
        Vector2 a = new(x + ((cx == 0 ? leg : 1f - leg) * size), y + (cy * size));
        Vector2 b = new(x + (cx * size), y + ((cy == 0 ? leg : 1f - leg) * size));
        (Vector2 west, Vector2 east) = a.X < b.X ? (a, b) : (b, a);
        // A diagonal coast is one cut after another, each a tile on and a tile up or down.
        int slope = east.Y > west.Y ? 1 : -1;
        GroundEdge edge = new(west.X, east.X, west.Y, east.Y, cy == 0 ? 1 : -1, Upright: false)
        {
            RunsOnFrom = leg == 1f && this.IsCut(lx - 1, ly - slope, corner),
            RunsOnTo = leg == 1f && this.IsCut(lx + 1, ly + slope, corner),
        };
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        ref readonly MapTile water = ref ground.Tile(lx + (cx * 2) - 1, ly);
        int westX = lx + (west == a ? 1 - cx : cx);
        int westY = ly + (west == a ? cy : 1 - cy);
        int eastX = lx + (west == a ? cx : 1 - cx);
        int eastY = ly + (west == a ? 1 - cy : cy);
        ShoreCorners corners = new(0, 0, this.LeastLine(westX, westY), this.LeastLine(eastX, eastY));
        edges.Add(new ShoreEdgeRecord(
            edge, style, tile.Biome, corners, lx, ly, TileSides.Count + corner, TerrainSurface.Hash(baseX + lx, baseY + ly, 0x5B01u + (uint)corner),
            new ColorPair(ground.CornerColor(westX, westY, in water, art), ground.CornerColor(eastX, eastY, in water, art)),
            new ColorPair(ground.CornerColor(westX, westY, in tile, art), ground.CornerColor(eastX, eastY, in tile, art)), tile.HeightLevel));
    }

    // Near deep water the depth is large at the tile edge already, so no line may leave the land there.
    private int LeastLine(int cornerX, int cornerY)
    {
        ref byte kept = ref _corners[((cornerY + 1) * CornerStride) + cornerX + 1];
        if (kept == 0)
        {
            kept = this.IsNearDeepWater(cornerX, cornerY) ? (byte)1 : (byte)2;
        }

        return kept == 1 ? 0 : -ShoreLine.Bound;
    }

    private bool IsNearDeepWater(int cornerX, int cornerY)
    {
        for (int dy = -1 - DeepSearch; dy <= DeepSearch; dy++)
        {
            for (int dx = -1 - DeepSearch; dx <= DeepSearch; dx++)
            {
                if (ground.Tile(cornerX + dx, cornerY + dy).Biome == BiomeKind.DeepOcean)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsWaterAt(int lx, int ly, int height)
    {
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        return tile.HeightLevel == height && WaterWading.IsWater(tile.Biome);
    }
}
