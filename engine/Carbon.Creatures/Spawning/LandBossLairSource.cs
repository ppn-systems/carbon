// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// Deterministic land boss lair resolver over <see cref="ChunkWorld2D"/> (ADR-048): splits the world into
/// <see cref="CellTiles"/>-wide cells, hashes candidates against the world seed and boss id, and anchors lairs in
/// open walkable clearings belonging to the configured target biomes well outside the starter zone.
/// </summary>
public sealed class LandBossLairSource : ILairSource
{
    /// <summary>Width of a land boss lair cell in tiles.</summary>
    public const int CellTiles = 512;

    /// <summary>Hashed candidate points tried per cell to locate a biome arena clearing.</summary>
    public const int Probes = 32;

    private const int ClearingRadiusTiles = 3;

    private readonly ChunkWorld2D _world;
    private readonly BiomeKind[] _biomes;
    private readonly float _chance;
    private readonly float _minOriginDistanceSq;
    private readonly ulong _seed;
    private readonly ulong _salt;

    /// <summary>Initializes a new instance of the <see cref="LandBossLairSource"/> class.</summary>
    /// <param name="world">Procedural chunked world.</param>
    /// <param name="config">Land boss lair configuration naming target <see cref="BossLairConfig.Biomes"/>.</param>
    public LandBossLairSource(ChunkWorld2D world, BossLairConfig config)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(config);

        if (config.Biomes.Count == 0)
        {
            throw new ArgumentException($"Land boss lair '{config.Monster}' must specify at least one biome.", nameof(config));
        }

        _biomes = new BiomeKind[config.Biomes.Count];
        for (int i = 0; i < config.Biomes.Count; i++)
        {
            if (!Enum.TryParse(config.Biomes[i], ignoreCase: true, out BiomeKind biome))
            {
                throw new ArgumentException($"Land boss lair '{config.Monster}' names unknown biome '{config.Biomes[i]}'.", nameof(config));
            }

            _biomes[i] = biome;
        }

        _world = world;
        _chance = config.LairChance is >= 0f and <= 1f ? config.LairChance : throw new ArgumentOutOfRangeException(nameof(config));
        float minOrigin = NearestLairDistance(config);
        _minOriginDistanceSq = minOrigin * minOrigin;
        _seed = world.Generator.Seed;
        _salt = ComputeSalt(config.Monster);
    }

    /// <summary>
    /// Gets how close to the world spawn a lair of this boss can be: well outside the starter zone, and farther the wider
    /// the ring is in which players wake it.
    /// </summary>
    /// <param name="config">Land boss lair configuration.</param>
    /// <returns>Distance from the spawn position in world units.</returns>
    public static float NearestLairDistance(BossLairConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return MathF.Max(1800f, config.ActivationRadius * 1.4f);
    }

    /// <inheritdoc/>
    public float CellSize => CellTiles * _world.TileSize;

    /// <inheritdoc/>
    public float ChunkSize => Chunk2D.Size * _world.TileSize;

    /// <inheritdoc/>
    public bool TryGetLair(int cellX, int cellY, out Vector2 anchor)
    {
        anchor = default;
        DeterministicRandom rng = new(SpatialHash.MixCell(_seed ^ _salt, cellX, cellY));
        if (rng.NextFloat() >= _chance)
        {
            return false;
        }

        int margin = ClearingRadiusTiles + 2;
        float tileSize = _world.TileSize;
        Vector2 origin = _world.SpawnWorldPosition;

        for (int probe = 0; probe < Probes; probe++)
        {
            int tx = (cellX * CellTiles) + rng.NextInt(margin, CellTiles - margin);
            int ty = (cellY * CellTiles) + rng.NextInt(margin, CellTiles - margin);
            Vector2 pos = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            if (Vector2.DistanceSquared(pos, origin) < _minOriginDistanceSq)
            {
                continue;
            }

            if (this.IsValidArena(tx, ty))
            {
                anchor = pos;
                return true;
            }
        }

        return false;
    }

    private bool IsValidArena(int tx, int ty)
    {
        if ((_world.Generator.Landmarks is { } landmarks && landmarks.IsNearAny(tx, ty, ClearingRadiusTiles + 20)) ||
            _world.Buildings.TryGetStructure(tx, ty, out _) ||
            _world.Buildings.IsRoofedAt(tx, ty) ||
            _world.Buildings.IsNearCampfire(tx, ty, ClearingRadiusTiles + 10))
        {
            return false;
        }

        MapTile center = _world.PeekTileAtWorld(tx, ty);
        // Props are not asked for: an unloaded chunk has none, so a tree would move the lair away once a player came near.
        if (!IsWalkableLand(in center) || !this.MatchesBiome(center.Biome))
        {
            return false;
        }

        for (int dy = -ClearingRadiusTiles; dy <= ClearingRadiusTiles; dy += ClearingRadiusTiles)
        {
            for (int dx = -ClearingRadiusTiles; dx <= ClearingRadiusTiles; dx += ClearingRadiusTiles)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                MapTile neighbor = _world.PeekTileAtWorld(tx + dx, ty + dy);
                if (!IsWalkableLand(in neighbor))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool MatchesBiome(BiomeKind biome)
    {
        for (int i = 0; i < _biomes.Length; i++)
        {
            if (_biomes[i] == biome)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWalkableLand(in MapTile tile) =>
        !tile.IsSolid && tile.Biome is not (BiomeKind.DeepOcean or BiomeKind.ShallowWater);

    private static ulong ComputeSalt(string monsterId)
    {
        ulong hash = 14695981039346656037UL;
        for (int i = 0; i < monsterId.Length; i++)
        {
            hash ^= monsterId[i];
            hash *= 1099511628211UL;
        }

        return hash;
    }
}
