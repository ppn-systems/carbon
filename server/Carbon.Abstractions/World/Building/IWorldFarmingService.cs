// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Maps.Farming.S2C;

namespace Carbon.Abstractions.World.Building;

/// <summary>The farm plots of one world (ADR-103).</summary>
public interface IWorldFarmingService
{
    /// <summary>Queues one planting of the held seed of a plot (ADR-117); completes after the next tick (ADR-017).</summary>
    ValueTask<WorldMutationOutcome> SubmitPlantAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Queues one watering of a plot (ADR-117); completes after the next tick (ADR-017).</summary>
    ValueTask<WorldMutationOutcome> SubmitWaterAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Queues one harvest of a plot (ADR-117); completes after the next tick (ADR-017).</summary>
    ValueTask<WorldMutationOutcome> SubmitHarvestAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Queues one pulling up of a plot (ADR-117); completes after the next tick (ADR-017).</summary>
    ValueTask<WorldMutationOutcome> SubmitClearPlotAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Fills one packet with the plots of a chunk from <paramref name="start"/> on; <see langword="false"/> when none are left.</summary>
    bool TryPopulateFarmPlotSync(ulong connectionId, int chunkX, int chunkY, int start, FarmPlotsChangedEvent packet);
}
