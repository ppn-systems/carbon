// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Farming.Plots;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Farming;

/// <summary>The plot a hand can work on: one whose structure stands now. Call under the world lock.</summary>
internal sealed class FieldPlots
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly BuiltPlots _built;
    private readonly FarmPlotBook _book;

    public FieldPlots(ChunkWorld2D chunkWorld, BuiltPlots built, FarmPlotBook book)
    {
        _chunkWorld = chunkWorld;
        _built = built;
        _book = book;
    }

    public bool TryGetStanding(int tileX, int tileY, out FarmPlot plot)
    {
        _built.Follow(tileX, tileY, 1, 1);
        bool standing = _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) &&
            tile.Type == StructureKind.FarmPlot && !tile.IsDestroyed;
        plot = null!;
        return standing && _book.TryGet(tileX, tileY, out plot);
    }
}
