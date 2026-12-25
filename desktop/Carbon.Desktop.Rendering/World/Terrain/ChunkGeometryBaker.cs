// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Data;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Bakes the static geometry of one terrain chunk (ground, decals, cliffs, ramps, structures, player bridges) into a
/// <see cref="ChunkMeshBuilder"/>. Pure CPU work with no GPU calls, so it runs headless in tests. Owns its scratch
/// buffers, so two renderers never share bake state (audit TS-11). Not thread-safe: one bake at a time per instance.
/// </summary>
internal sealed partial class ChunkGeometryBaker : CliffBaker.ISurroundings
{
    private readonly CliffBaker _cliffs;

    ref readonly MapTile CliffBaker.ISurroundings.TileAt(int lx, int ly) => ref this.BakeTile(lx, ly);

    ColorRgba CliffBaker.ISurroundings.CornerColorAt(int cx, int cy, in MapTile tile, IVectorArtLibrary? art) => this.CornerColor(cx, cy, in tile, art);

    // Waterfall edges and ripple spots found while baking the current chunk.
    private readonly List<WaterfallEdge> _waterfalls = new();
    private readonly List<RippleSpot> _ripples = new();

    /// <summary>Gets the waterfall edges found by the last <see cref="Bake"/>.</summary>
    public IReadOnlyList<WaterfallEdge> Waterfalls => _waterfalls;

    /// <summary>Gets the ripple spots found by the last <see cref="Bake"/>.</summary>
    public IReadOnlyList<RippleSpot> Ripples => _ripples;
}
