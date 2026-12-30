// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What a player discovers by being somewhere. Call under the world lock.</summary>
internal interface ICodexDiscovery
{
    /// <summary>Records the biome the player stands in.</summary>
    void RecordBiomeLocked(PlayerState player, BiomeKind biome);

    /// <summary>Records what a player knows on entering.</summary>
    void SeedEntryStateLocked(PlayerState player, BiomeKind spawnBiome);
}
