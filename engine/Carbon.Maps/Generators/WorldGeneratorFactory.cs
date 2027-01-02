// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;

namespace Carbon.Maps.Generators;

/// <summary>
/// Creates deterministic <see cref="IWorldGenerator"/> instances for a configured zone generator kind and
/// synced <see cref="StructureCatalog"/> so both server and client construct identical worlds (ADR-050, ADR-076).
/// </summary>
public static class WorldGeneratorFactory
{
    // Every kind there is, named once.
    private static readonly FrozenDictionary<string, Builder> s_builders = new Dictionary<string, Builder>
    {
        [WorldGeneratorKinds.Procedural] = static (seed, frequency, tileSize, structures, _) =>
            new ProceduralWorldGenerator(new WorldGenerationConfig(seed, frequency, tileSize), structures: structures),
        [WorldGeneratorKinds.Skyhaven] = static (seed, frequency, tileSize, structures, _) => new SkyhavenGenerator(seed, frequency, tileSize, structures),
        [WorldGeneratorKinds.Cavern] = static (seed, frequency, tileSize, structures, caves) => new CavernWorldGenerator(seed, frequency, tileSize, structures, caves),
        [WorldGeneratorKinds.Tower] = static (seed, frequency, tileSize, structures, _) => new TowerGenerator(seed, frequency, tileSize, structures),
        [WorldGeneratorKinds.Rift] = static (seed, frequency, tileSize, structures, _) => new TowerGenerator(seed, frequency, tileSize, structures, rift: true),
        [WorldGeneratorKinds.Warfield] = static (seed, frequency, tileSize, structures, _) => new WarfieldGenerator(seed, frequency, tileSize, structures),
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private delegate IWorldGenerator Builder(
        ulong seed, float frequency, float tileSize, StructureCatalog structures, Landmarks.CaveEntranceResolver? caves);

    /// <summary>Gets whether <paramref name="generatorKind"/> is the surface, built from the noise of a seed.</summary>
    public static bool IsProcedural(string generatorKind) =>
        string.Equals(generatorKind, WorldGeneratorKinds.Procedural, StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets whether there is a generator of this kind.</summary>
    public static bool IsKnown(string generatorKind) => generatorKind is not null && s_builders.ContainsKey(generatorKind);

    /// <summary>Creates an <see cref="IWorldGenerator"/> matching <paramref name="generatorKind"/>.</summary>
    /// <param name="generatorKind">Configured zone generator kind.</param>
    /// <param name="seed">Deterministic world seed.</param>
    /// <param name="frequency">Macro spatial noise frequency.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="structures">Synced structure catalog.</param>
    /// <param name="caves">Optional shared Overworld <see cref="Landmarks.CaveEntranceResolver"/> for cavern worlds.</param>
    /// <returns>An <see cref="IWorldGenerator"/> instance.</returns>
    /// <exception cref="ArgumentException">Thrown for a kind there is no generator of.</exception>
    public static IWorldGenerator Create(
        string generatorKind,
        ulong seed,
        float frequency,
        float tileSize,
        StructureCatalog structures,
        Landmarks.CaveEntranceResolver? caves = null)
    {
        ArgumentNullException.ThrowIfNull(structures);

        return generatorKind is not null && s_builders.TryGetValue(generatorKind, out Builder? build)
            ? build(seed, frequency, tileSize, structures, caves)
            : throw new ArgumentException($"There is no world generator '{generatorKind}'.", nameof(generatorKind));
    }
}
