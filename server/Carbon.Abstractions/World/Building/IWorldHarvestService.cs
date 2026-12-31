// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Building;

/// <summary>Harvesting the natural props of one world.</summary>
public interface IWorldHarvestService
{
    /// <summary>Queues one blow at the prop on the tile for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitHarvestPropAsync(ulong connectionId, int tileX, int tileY);
}
