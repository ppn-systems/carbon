// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Terrain.Seams;

/// <summary>
/// The seams between land biomes at one height: the line moves into both sides, patches lie beyond it and each side's
/// plants reach over it; snow over a green land has a lip of its own. Everything comes from world coordinates and stays
/// inside the cell that bakes it, so chunks agree without knowing each other.
/// </summary>
internal sealed class SeamBaker(ChunkGroundSampler ground)
{
    private static readonly ColorRgba s_dark = new(0x12, 0x16, 0x28, 255);
    private const float Shade = 0.24f;

    private readonly SeamEdges _edges = new();

    /// <summary>Finds the seams of the chunk whose north west tile is (<paramref name="baseX"/>, <paramref name="baseY"/>).</summary>
    public void Find(int baseX, int baseY, float size, IVectorArtLibrary? art) => _edges.Find(ground, baseX, baseY, size, art);

    /// <summary>Bakes what crosses the seams into the cell of one tile.</summary>
    /// <param name="builder">The mesh.</param>
    /// <param name="lx">The tile, local to the chunk.</param>
    /// <param name="ly">The tile, local to the chunk.</param>
    /// <param name="x">Its left side in world units.</param>
    /// <param name="y">Its top.</param>
    /// <param name="size">Its side.</param>
    /// <param name="art">The art, for the plants.</param>
    /// <param name="detail">Whether patches and plants are drawn, or the line alone.</param>
    /// <param name="cut">Whether a corner of the tile is water: then only its own sides reach it, to their ends.</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Bake(
        ChunkMeshBuilder builder, int lx, int ly, float x, float y, float size, IVectorArtLibrary? art, bool detail, bool cut = false)
    {
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        if (!SeamStrength.Takes(in tile))
        {
            return;
        }

        CellRect cell = new(x, y, size);
        BiomeKind biome = tile.Biome;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                ReadOnlySpan<SeamEdge> seams = _edges.Of(lx + dx, ly + dy, out int first);
                for (int i = 0; i < seams.Length; i++)
                {
                    ref readonly SeamEdge seam = ref seams[i];
                    bool side = (dx == 0 && dy == 0) || (dx == -1 && dy == 0 && seam.Edge.Upright) ||
                        (dx == 0 && dy == -1 && !seam.Edge.Upright);
                    if (seam.Height == tile.HeightLevel && (side || !cut))
                    {
                        this.PaintLine(builder, in cell, in seam, _edges.Line(first + i), biome, caps: !cut);
                    }
                }
            }
        }

        if (detail && !cut)
        {
            this.PaintDetail(builder, in cell, lx, ly, biome, art);
        }
    }

    // The line, round the corners: the upper ground over this tile, or the lower one into it.
    private void PaintLine(
        ChunkMeshBuilder builder, in CellRect cell, in SeamEdge seam, ReadOnlySpan<sbyte> line, BiomeKind biome, bool caps)
    {
        GroundEdge edge = seam.Edge;
        if (biome == seam.Weak)
        {
            EdgeStrip.Paint(builder, in cell, in edge, line,
                new Strip(StripKind.Flood, 0, 0, 0, 0u, 0, caps, seam.StrongColor, TerrainShader.Ground));
        }
        else if (biome == seam.Strong)
        {
            EdgeStrip.Paint(builder, in cell, in edge, line,
                new Strip(StripKind.Spit, 0, 0, 0, 0u, 0, caps, seam.WeakColor, TerrainShader.Ground));
        }

        if ((biome == seam.Weak || biome == seam.Strong) && SnowLip.Lies(in seam))
        {
            SnowLip.PaintEdge(builder, in cell, in seam, line, caps);
        }

        // Grass stands above the ground south of it and shades a pixel of it.
        if (!edge.Upright && edge.Inland > 0 && (biome == seam.Weak || biome == seam.Strong) && SeamStrength.CastsShade(seam.Strong))
        {
            EdgeStrip.Paint(builder, in cell, in edge, line, new Strip(StripKind.Band, 1, 1, 1, 0u, 0, false, seam.WeakColor.Under(s_dark, Shade), TerrainShader.Ground));
        }
    }

    // The sides of this tile: its own east and south, and the west and north ones kept by its neighbours.
    private void PaintDetail(ChunkMeshBuilder builder, in CellRect cell, int lx, int ly, BiomeKind biome, IVectorArtLibrary? art)
    {
        for (int i = 0; i < 3; i++)
        {
            ReadOnlySpan<SeamEdge> seams = _edges.Of(lx - (i == 1 ? 1 : 0), ly - (i == 2 ? 1 : 0), out int first);
            for (int k = 0; k < seams.Length; k++)
            {
                SeamEdge seam = seams[k];

                // Of the western neighbour only its east side is shared with this tile, of the northern one its south side.
                if ((i == 1 && !seam.Edge.Upright) || (i == 2 && seam.Edge.Upright))
                {
                    continue;
                }

                if (SnowLip.Lies(in seam))
                {
                    SnowLip.PaintPatches(builder, in cell, in seam, _edges.Line(first + k), biome);
                }
                else
                {
                    SeamPatches.Paint(builder, in cell, in seam, _edges.Line(first + k), biome);
                }

                if (art is not null)
                {
                    SeamPlants.Stamp(builder, cell.Left, cell.Top, cell.Size, in seam, biome, art);
                }
            }
        }
    }
}
