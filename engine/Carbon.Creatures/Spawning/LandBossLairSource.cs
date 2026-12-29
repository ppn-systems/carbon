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
    private const int MaxCells = 1024;

    private readonly ChunkWorld2D _world;
    private readonly BiomeKind[] _biomes;
    private readonly float _chance;
    private readonly float _minOriginDistanceSq;
    private readonly ulong _seed;
    private readonly ulong _salt;

    // The first probe of each cell whose ground suits an arena, or Probes. The seed settles that, so it is found ahead; what
    // players built is asked on the tick. Far probes cost the most, for each may need a river region of its own.
    private readonly CellsAhead<int> _firstArena;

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
        _firstArena = new CellsAhead<int>(world, MaxCells, this.FindFirstArena);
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
        int first = _firstArena.Get(cellX, cellY);
        if (first >= Probes)
        {
            return false;
        }

        // The same dice as FindFirstArena rolled: past the roll for the chance, which the cell won.
        DeterministicRandom rng = new(this.SeedOf(cellX, cellY));
        _ = rng.NextFloat();
        for (int probe = 0; probe < Probes; probe++)
        {
            (int tx, int ty) = NextProbe(ref rng, cellX, cellY);
            if (probe >= first && this.IsUnbuilt(tx, ty) && (probe == first || this.IsArena(tx, ty)))
            {
                anchor = this.CentreOf(tx, ty);
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public void Prepare(int cellX, int cellY) => _firstArena.Prepare(cellX, cellY);

    // Runs on any thread: reads only what the seed makes.
    private int FindFirstArena(int cellX, int cellY)
    {
        DeterministicRandom rng = new(this.SeedOf(cellX, cellY));
        if (rng.NextFloat() >= _chance)
        {
            return Probes;
        }

        for (int probe = 0; probe < Probes; probe++)
        {
            (int tx, int ty) = NextProbe(ref rng, cellX, cellY);
            if (this.IsArena(tx, ty))
            {
                return probe;
            }
        }

        return Probes;
    }

    private ulong SeedOf(int cellX, int cellY) => SpatialHash.MixCell(_seed ^ _salt, cellX, cellY);

    private static (int X, int Y) NextProbe(ref DeterministicRandom rng, int cellX, int cellY)
    {
        const int margin = ClearingRadiusTiles + 2;
        int tx = (cellX * CellTiles) + rng.NextInt(margin, CellTiles - margin);
        int ty = (cellY * CellTiles) + rng.NextInt(margin, CellTiles - margin);
        return (tx, ty);
    }

    private Vector2 CentreOf(int tx, int ty) => new((tx + 0.5f) * _world.TileSize, (ty + 0.5f) * _world.TileSize);

    private bool IsUnbuilt(int tx, int ty) =>
        !_world.Buildings.TryGetStructure(tx, ty, out _) &&
        !_world.Buildings.Roofs.IsRoofedAt(tx, ty) &&
        !_world.Buildings.FiresAndTraps.IsNearCampfire(tx, ty, ClearingRadiusTiles + 10);

    // Whether the seed makes an arena there: far enough from the spawn and from villages, dry, clear and of the boss's biome.
    private bool IsArena(int tx, int ty)
    {
        if (Vector2.DistanceSquared(this.CentreOf(tx, ty), _world.SpawnWorldPosition) < _minOriginDistanceSq ||
            (_world.Generator.Landmarks is { } landmarks && landmarks.IsNearAny(tx, ty, ClearingRadiusTiles + 20)))
        {
            return false;
        }

        MapTile center = _world.Ground.SampleTile(tx, ty);
        // Props are not asked for: an unloaded chunk has none, so a tree would move the lair away once a player came near.
        if (!center.IsDryGround || !this.MatchesBiome(center.Biome))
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

                MapTile neighbor = _world.Ground.SampleTile(tx + dx, ty + dy);
                if (!neighbor.IsDryGround)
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
