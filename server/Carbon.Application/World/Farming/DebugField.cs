// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Farming.Plots;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Farming;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Farming;

/// <summary>
/// The field of <c>CARBON_DEBUG_FARM</c>: the ripe row lies just north of the spawn; the three western columns stay
/// watered.
/// </summary>
internal sealed class DebugField
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly PlotFootings _footings;
    private readonly FarmPlotBook _book;
    private readonly FieldClimate _climate;

    public DebugField(ChunkWorld2D chunkWorld, PlotFootings footings, FarmPlotBook book, FieldClimate climate)
    {
        _chunkWorld = chunkWorld;
        _footings = footings;
        _book = book;
        _climate = climate;
    }

    /// <summary>Call under the world lock.</summary>
    public void Plant(int spawnX, int spawnY)
    {
        ReadOnlySpan<int> percents = [100, 70, 40, 0];
        long now = _climate.UtcSeconds;
        for (int row = 0; row < percents.Length; row++)
        {
            for (int column = 0; column < (int)CropKind.Moonflower; column++)
            {
                int x = spawnX - 3 + column;
                int y = spawnY - 1 - row;
                _chunkWorld.Buildings.ForcePlaceStructure(x, y, StructureKind.FarmPlot);
                _footings.Follow(x, y);
                if (_book.TryGet(x, y, out FarmPlot plot))
                {
                    CropKind crop = (CropKind)(column + 1);
                    long grown = _climate.Rules.GrowSeconds(crop) * percents[row] / 100;
                    plot.Prepare(crop, grown, column < 3 ? now + _climate.Rules.WaterSeconds : 0, now);
                }
            }
        }
    }
}
