// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Painters;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// The shores of a chunk: finds its edges once, then draws for each tile the 45 degree cuts, the land and water beside
/// the line and what stands there. A land tile draws the part inside its cell and the water tile the rest, both from
/// world coordinates alone.
/// </summary>
internal sealed class ShoreBaker(ChunkGroundSampler ground, ShoreEdgeFinder finder)
{
    private readonly ShoreEdges _edges = new();
    private readonly ShorePainter _painter = new();

    /// <summary>Gets the edges of the chunk of the last <see cref="Find"/>.</summary>
    public ShoreEdges Edges => _edges;

    /// <summary>Finds the edges of the chunk whose north west tile is (<paramref name="baseX"/>, <paramref name="baseY"/>).</summary>
    public void Find(int baseX, int baseY, float size, IVectorArtLibrary? art) => finder.Find(_edges, baseX, baseY, size, art);

    /// <summary>Gets whether a corner of the tile is water.</summary>
    public bool IsCut(int lx, int ly)
    {
        foreach (ref readonly ShoreEdgeRecord record in _edges.Of(lx, ly, out _))
        {
            if (record.IsCut)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Bakes the shore in the cell of one tile.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Bake(ChunkMeshBuilder builder, int lx, int ly, float x, float y, float size, IVectorArtLibrary? art)
    {
        CellRect cell = new(x, y, size);
        if (!WaterWading.IsWater(ground.Tile(lx, ly).Biome))
        {
            this.BakeCuts(builder, lx, ly, x, y, size, art);
        }

        _painter.Paint(builder, _edges, ground, lx, ly, in cell);
        ShoreDecorPainter.Paint(builder, _edges, lx, ly, in cell, art);
    }

    // The triangle of water between each cut and its corner of the land tile.
    private void BakeCuts(ChunkMeshBuilder builder, int lx, int ly, float x, float y, float size, IVectorArtLibrary? art)
    {
        foreach (ref readonly ShoreEdgeRecord record in _edges.Of(lx, ly, out _))
        {
            if (!record.IsCut)
            {
                continue;
            }

            (int cx, int cy) = TileSides.Corner(record.Side - TileSides.Count);
            ref readonly MapTile water = ref ground.Tile(lx + (cx * 2) - 1, ly);
            GroundEdge edge = record.Edge;
            builder.AddTriangle(
                new Vector2(x + (cx * size), y + (cy * size)), new Vector2(edge.From, edge.PerpFrom), new Vector2(edge.To, edge.PerpTo),
                ground.CornerColor(lx + cx, ly + cy, in water, art), record.Water.From, record.Water.To, TerrainShader.WaterGround);
        }
    }
}
