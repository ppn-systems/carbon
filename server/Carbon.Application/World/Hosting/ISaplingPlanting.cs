// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Hosting;

/// <summary>Plants the sapling a player holds.</summary>
internal interface ISaplingPlanting
{
    /// <summary>Plants on the tile, or says why not. Call under the world lock.</summary>
    OpStatus PlantSapling(PlayerState state, int tileX, int tileY);
}
