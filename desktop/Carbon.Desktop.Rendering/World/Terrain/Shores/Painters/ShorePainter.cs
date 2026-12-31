// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Painters;

/// <summary>
/// Paints the land and the water of the coast into one cell. Bands of all edges near the cell are laid outermost first,
/// so where two edges meet the nearer one wins, as a distance from the coast would.
/// </summary>
internal sealed class ShorePainter
{
    // The edges of the tiles around a cell: at most nine tiles of four.
    private const int MostNear = 36;

    private readonly int[] _near = new int[MostNear];
    private int _count;
    private int _layers;
    private bool _cut;

    /// <summary>Paints the cell of the tile (<paramref name="lx"/>, <paramref name="ly"/>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Paint(ChunkMeshBuilder builder, ShoreEdges edges, ChunkGroundSampler ground, int lx, int ly, in CellRect cell)
    {
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        bool water = WaterWading.IsWater(tile.Biome);

        // Nothing of a shore belongs on the abyss.
        if (tile.Biome == BiomeKind.SkyAbyss || !this.Gather(edges, lx, ly, tile.HeightLevel))
        {
            return;
        }

        if (water)
        {
            this.PaintWaterBands(builder, edges, lx, ly, in cell, caps: true);
            this.PaintSpits(builder, edges, lx, ly, in cell, water);
            this.PaintLandBands(builder, edges, lx, ly, in cell, water);
            return;
        }

        this.PaintSpits(builder, edges, lx, ly, in cell, water);
        this.PaintLandBands(builder, edges, lx, ly, in cell, water);
        this.PaintFloods(builder, edges, lx, ly, in cell);
        this.PaintWaterBands(builder, edges, lx, ly, in cell, caps: false);
    }

    private bool Gather(ShoreEdges edges, int lx, int ly, byte height)
    {
        _count = 0;
        _layers = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                ReadOnlySpan<ShoreEdgeRecord> found = edges.Of(lx + dx, ly + dy, out int first);
                for (int i = 0; i < found.Length && _count < MostNear; i++)
                {
                    // A cliff top or a lower floor beside the shore gets none of it.
                    if (found[i].Height != height)
                    {
                        continue;
                    }

                    _near[_count++] = first + i;
                    _layers = Math.Max(_layers, found[i].Style.Water.Length);
                    _layers = Math.Max(_layers, found[i].Style.Land.Length);
                }
            }
        }

        // A cut leaves water in a corner of the tile, where no neighbour's land may reach.
        _cut = false;
        foreach (ref readonly ShoreEdgeRecord own in edges.Of(lx, ly, out _))
        {
            _cut |= own.IsCut;
        }

        return _count > 0;
    }

    private static bool Shows(in ShoreBand band, in GroundEdge edge) => band.Facing switch
    {
        ShoreFacing.Front => edge.ShowsItsFace,
        ShoreFacing.Shaded => edge.IsShaded,
        ShoreFacing.Lit => !edge.IsShaded,
        ShoreFacing.Back => !edge.ShowsItsFace,
        ShoreFacing.Any or _ => true,
    };

    private static bool IsSoft(in ShoreBand band) => band.Most >= 8 && band.Facing == ShoreFacing.Any;

    private static bool Owns(in ShoreEdgeRecord record, int lx, int ly) =>
        (record.LandX == lx && record.LandY == ly) || record.IsAcross(lx, ly);

    private void PaintWaterBands(ChunkMeshBuilder builder, ShoreEdges edges, int lx, int ly, in CellRect cell, bool caps)
    {
        for (int layer = 0; layer < _layers; layer++)
        {
            for (int i = 0; i < _count; i++)
            {
                ref readonly ShoreEdgeRecord record = ref edges.Record(_near[i]);
                ShoreBand[] bands = record.Style.Water;
                if (layer >= bands.Length || (!caps && !Owns(in record, lx, ly)))
                {
                    continue;
                }

                ShoreBand band = bands[layer];
                GroundEdge edge = record.Edge;
                if (!Shows(in band, in edge))
                {
                    continue;
                }

                Strip strip = new(
                    StripKind.Band, -1, band.Least, band.Most, band.Salt, band.Beyond, caps,
                    record.Water.Under(band.Color, band.Cover), TerrainShader.WaterGround)
                {
                    FromEdge = caps && IsSoft(in band),
                };
                EdgeStrip.Paint(builder, in cell, in edge, edges.Line(_near[i]), in strip, edges.Swing(_near[i], layer, water: true));
            }
        }
    }

    private void PaintLandBands(ChunkMeshBuilder builder, ShoreEdges edges, int lx, int ly, in CellRect cell, bool water)
    {
        for (int layer = 0; layer < _layers; layer++)
        {
            for (int i = 0; i < _count; i++)
            {
                ref readonly ShoreEdgeRecord record = ref edges.Record(_near[i]);
                ShoreBand[] bands = record.Style.Land;

                // On the water only the land that reaches over its own edge is land at all.
                if (layer >= bands.Length || (water && !record.IsAcross(lx, ly)) || (_cut && !Owns(in record, lx, ly)))
                {
                    continue;
                }

                ShoreBand band = bands[layer];
                GroundEdge edge = record.Edge;
                if (!Shows(in band, in edge))
                {
                    continue;
                }

                Strip strip = new(
                    StripKind.Band, 1, band.Least, band.Most, band.Salt, band.Beyond, !water,
                    record.Land.Under(band.Color, band.Cover), TerrainShader.Ground)
                {
                    // On a cut the band starts at the drawn line: from the slanted edge it would leave bare ground.
                    FromEdge = !water && !record.IsCut && IsSoft(in band),
                };
                EdgeStrip.Paint(builder, in cell, in edge, edges.Line(_near[i]), in strip, edges.Swing(_near[i], layer, water: false));
            }
        }
    }

    // Land pushed out over the water, or the ground beside the slant of a cut.
    private void PaintSpits(ChunkMeshBuilder builder, ShoreEdges edges, int lx, int ly, in CellRect cell, bool water)
    {
        for (int i = 0; i < _count; i++)
        {
            ref readonly ShoreEdgeRecord record = ref edges.Record(_near[i]);
            if (water ? !record.IsAcross(lx, ly) : !(record.IsCut && Owns(in record, lx, ly)))
            {
                continue;
            }

            GroundEdge edge = record.Edge;
            EdgeStrip.Paint(builder, in cell, in edge, edges.Line(_near[i]),
                new Strip(StripKind.Spit, 0, 0, 0, 0u, 0, false, record.Land, TerrainShader.Ground));
        }
    }

    private void PaintFloods(ChunkMeshBuilder builder, ShoreEdges edges, int lx, int ly, in CellRect cell)
    {
        for (int i = 0; i < _count; i++)
        {
            ref readonly ShoreEdgeRecord record = ref edges.Record(_near[i]);
            if (!Owns(in record, lx, ly))
            {
                continue;
            }

            GroundEdge edge = record.Edge;
            EdgeStrip.Paint(builder, in cell, in edge, edges.Line(_near[i]),
                new Strip(StripKind.Flood, 0, 0, 0, 0u, 0, false, record.Water, TerrainShader.WaterGround));
        }
    }
}
