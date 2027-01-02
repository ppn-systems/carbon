// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;

namespace Carbon.Creatures.Spawning;

/// <summary>Which species live at a position: of the land's biome, of a mine, or of a depth of water.</summary>
internal sealed class SpawnHabitats
{
    private readonly ISpawnSurface _surface;
    private readonly SpeciesSpawnTables _species;

    /// <summary>Initializes a new instance of the <see cref="SpawnHabitats"/> class.</summary>
    public SpawnHabitats(ISpawnSurface surface, SpeciesSpawnTables species)
    {
        _surface = surface;
        _species = species;
    }

    /// <summary>Gets the species of the mine at <paramref name="position"/>.</summary>
    public SpeciesSpawnTables.Table? Mine(Vector2 position) => _species.Mine(_surface.MineAt(position));

    /// <summary>
    /// Looks for a place to stand on land or to swim in water at <paramref name="position"/>.
    /// </summary>
    /// <returns><see langword="false"/> when nothing spawns there; the table may still be <see langword="null"/> when true.</returns>
    public bool TryFind(Vector2 position, out bool isLand, out SpeciesSpawnTables.Table? table)
    {
        if (_surface.TrySampleSpawnBiome(position, out BiomeKind biome))
        {
            isLand = true;
            table = biome == BiomeKind.Cavern ? this.Mine(position) : _species.Land(biome);
            return true;
        }

        isLand = false;
        if (biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater &&
            _surface.TrySampleSpawnWater(position, out WaterDepthTier tier))
        {
            table = _species.Water(tier); // ADR-032 D14: water creatures of that depth tier
            return true;
        }

        table = null;
        return false;
    }

    /// <summary>Gets what may lie in the lava at <paramref name="position"/>, or <see langword="null"/> where that is no lake.</summary>
    public SpeciesSpawnTables.Table? Lake(Vector2 position, LavaLakeConfig? lake) =>
        lake is not null && _species.Lake is { } table && _surface.TrySampleSpawnLava(position, lake.ShoreTiles) ? table : null;

    /// <summary>Whether a monster of <paramref name="def"/> can be at <paramref name="position"/>, on land or in water.</summary>
    public bool CanHold(Vector2 position, bool isLand, MonsterDefinition def) => isLand
        ? _surface.TrySampleSpawnBiome(position, out _)
        : _surface.TrySampleSpawnWater(position, out WaterDepthTier tier) && def.Habitat is { } habitat && habitat.Contains(tier);
}
