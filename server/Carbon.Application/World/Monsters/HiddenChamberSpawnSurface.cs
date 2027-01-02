// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Monsters;

/// <summary>
/// The ground monsters may spawn on, less the floor behind a cracked wall that still stands (ADR-228 D11): nothing waits in
/// a closed chamber.
/// </summary>
internal sealed class HiddenChamberSpawnSurface(ChunkWorld2D world, ISpawnSurface ground) : ISpawnSurface
{
    public bool TrySampleSpawnBiome(Vector2 worldPosition, out BiomeKind biome) =>
        ground.TrySampleSpawnBiome(worldPosition, out biome) && !HiddenChambers.HidesPoint(world, worldPosition);

    public bool TrySampleGroupBiome(Vector2 worldPosition, out BiomeKind biome) =>
        ground.TrySampleGroupBiome(worldPosition, out biome) && !HiddenChambers.HidesPoint(world, worldPosition);

    public MineKind MineAt(Vector2 worldPosition) => ground.MineAt(worldPosition);

    public bool TrySampleSpawnWater(Vector2 worldPosition, out WaterDepthTier tier) => ground.TrySampleSpawnWater(worldPosition, out tier);

    public bool TrySampleSpawnLava(Vector2 worldPosition, int shoreTiles) => ground.TrySampleSpawnLava(worldPosition, shoreTiles);
}
