// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Hydrology;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// Answers whether a monster may stand at a world position and which biome it is in. Implementations must be
/// deterministic for a given world state.
/// </summary>
public interface ISpawnSurface
{
    /// <summary>
    /// Samples <paramref name="worldPosition"/> for spawning.
    /// </summary>
    /// <param name="worldPosition">Candidate world position.</param>
    /// <param name="biome">Biome at the position.</param>
    /// <returns><see langword="false"/> if the position is blocked (solid tile, water, solid prop).</returns>
    bool TrySampleSpawnBiome(Vector2 worldPosition, out BiomeKind biome);

    /// <summary>Gets the kind of mine <paramref name="worldPosition"/> lies in; only caverns have one (ADR-194 D3).</summary>
    MineKind MineAt(Vector2 worldPosition) => MineKind.Stone;

    /// <summary>
    /// Samples <paramref name="worldPosition"/> for a group the world owns (treasure guards, ADR-088 D2): as
    /// <see cref="TrySampleSpawnBiome"/>, but what players build keeps nothing away.
    /// </summary>
    /// <param name="worldPosition">Candidate world position.</param>
    /// <param name="biome">Biome at the position.</param>
    /// <returns><see langword="false"/> if the ground itself blocks the position.</returns>
    bool TrySampleGroupBiome(Vector2 worldPosition, out BiomeKind biome) => this.TrySampleSpawnBiome(worldPosition, out biome);

    /// <summary>
    /// Samples <paramref name="worldPosition"/> for a water creature (ADR-032 D14): open water free of props and decks.
    /// Surfaces without water have none.
    /// </summary>
    /// <param name="worldPosition">Candidate world position.</param>
    /// <param name="tier">Depth tier of the water at the position.</param>
    /// <returns><see langword="true"/> in open water.</returns>
    bool TrySampleSpawnWater(Vector2 worldPosition, out WaterDepthTier tier)
    {
        tier = WaterDepthTier.Dry;
        return false;
    }

    /// <summary>
    /// Samples <paramref name="worldPosition"/> for one that lies under the lava: lava on every side for
    /// <paramref name="shoreTiles"/> tiles, free of props and of what keeps monsters off. Surfaces without lava have none.
    /// </summary>
    /// <param name="worldPosition">Candidate world position.</param>
    /// <param name="shoreTiles">How far the nearest shore must be.</param>
    /// <returns><see langword="true"/> deep in a lake of lava.</returns>
    bool TrySampleSpawnLava(Vector2 worldPosition, int shoreTiles) => false;
}
