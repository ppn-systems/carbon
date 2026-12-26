// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Generators;

/// <summary>
/// Creates deterministic <see cref="IWorldGenerator"/> instances for a configured zone generator kind and
/// synced <see cref="StructureCatalog"/> so both server and client construct identical worlds (ADR-050, ADR-076).
/// </summary>
public static class WorldGeneratorFactory
{
    /// <summary>Generator kind identifier for the hand-crafted Skyhaven hub.</summary>
    public const string SkyhavenKind = "skyhaven";

    /// <summary>Generator kind identifier for procedural subterranean cavern maps.</summary>
    public const string CavernKind = "cavern";

    /// <summary>Generator kind identifier for the challenge tower arenas (ADR-095).</summary>
    public const string TowerKind = "tower";

    /// <summary>Generator kind identifier for the party rift rooms (ADR-106).</summary>
    public const string RiftKind = "rift";

    /// <summary>Generator kind identifier for the guild war battlefield (ADR-097).</summary>
    public const string WarfieldKind = "warfield";

    // Every kind with a generator of its own, named once; any other kind is the open world.
    private static readonly FrozenDictionary<string, Builder> s_fixed = new Dictionary<string, Builder>
    {
        [SkyhavenKind] = static (seed, frequency, tileSize, structures, _) => new SkyhavenGenerator(seed, frequency, tileSize, structures),
        [CavernKind] = static (seed, frequency, tileSize, structures, caves) => new CavernWorldGenerator(seed, frequency, tileSize, structures, caves),
        [TowerKind] = static (seed, frequency, tileSize, structures, _) => new TowerGenerator(seed, frequency, tileSize, structures),
        [RiftKind] = static (seed, frequency, tileSize, structures, _) => new TowerGenerator(seed, frequency, tileSize, structures, rift: true),
        [WarfieldKind] = static (seed, frequency, tileSize, structures, _) => new WarfieldGenerator(seed, frequency, tileSize, structures),
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private delegate IWorldGenerator Builder(
        ulong seed, float frequency, float tileSize, StructureCatalog structures, Caverns.CaveEntranceResolver? caves);

    /// <summary>
    /// Gets whether <paramref name="generatorKind"/> is built from the noise of a seed: every kind that has no generator of
    /// its own.
    /// </summary>
    public static bool IsProcedural(string generatorKind) => generatorKind is null || !s_fixed.ContainsKey(generatorKind);

    /// <summary>Creates an <see cref="IWorldGenerator"/> matching <paramref name="generatorKind"/>.</summary>
    /// <param name="generatorKind">Configured zone generator kind.</param>
    /// <param name="seed">Deterministic world seed.</param>
    /// <param name="frequency">Macro spatial noise frequency.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="structures">Synced structure catalog.</param>
    /// <param name="caves">Optional shared Overworld <see cref="Caverns.CaveEntranceResolver"/> for cavern worlds.</param>
    /// <returns>An <see cref="IWorldGenerator"/> instance.</returns>
    public static IWorldGenerator Create(
        string generatorKind,
        ulong seed,
        float frequency,
        float tileSize,
        StructureCatalog structures,
        Caverns.CaveEntranceResolver? caves = null)
    {
        ArgumentNullException.ThrowIfNull(structures);

        if (generatorKind is not null && s_fixed.TryGetValue(generatorKind, out Builder? build))
        {
            return build(seed, frequency, tileSize, structures, caves);
        }

        return new ProceduralWorldGenerator(new WorldGenerationConfig(seed, frequency, tileSize), structures: structures);
    }
}
