// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>The farm plots of one world (ADR-103).</summary>
public interface IWorldFarmingService
{
    /// <summary>Queues planting, watering, harvesting or clearing the plot on the tile for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitFarmActionAsync(ulong connectionId, FarmActionKind action, int tileX, int tileY);

    /// <summary>Fills one packet with the plots of a chunk from <paramref name="start"/> on; <see langword="false"/> when none are left.</summary>
    bool TryPopulateFarmPlotSync(ulong connectionId, int chunkX, int chunkY, int start, FarmPlotsChangedEvent packet);
}
