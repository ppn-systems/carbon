// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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

    /// <summary>
    /// Gets whether <paramref name="generatorKind"/> is built from the noise of a seed: every kind that has no generator of
    /// its own.
    /// </summary>
    public static bool IsProcedural(string generatorKind) =>
        !string.Equals(generatorKind, SkyhavenKind, StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(generatorKind, CavernKind, StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(generatorKind, TowerKind, StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(generatorKind, RiftKind, StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(generatorKind, WarfieldKind, StringComparison.OrdinalIgnoreCase);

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

        if (string.Equals(generatorKind, SkyhavenKind, StringComparison.OrdinalIgnoreCase))
        {
            return new SkyhavenGenerator(seed, frequency, tileSize, structures);
        }

        if (string.Equals(generatorKind, CavernKind, StringComparison.OrdinalIgnoreCase))
        {
            return new CavernWorldGenerator(seed, frequency, tileSize, structures, caves);
        }

        if (string.Equals(generatorKind, TowerKind, StringComparison.OrdinalIgnoreCase))
        {
            return new TowerGenerator(seed, frequency, tileSize, structures);
        }

        if (string.Equals(generatorKind, RiftKind, StringComparison.OrdinalIgnoreCase))
        {
            return new TowerGenerator(seed, frequency, tileSize, structures, rift: true);
        }

        if (string.Equals(generatorKind, WarfieldKind, StringComparison.OrdinalIgnoreCase))
        {
            return new WarfieldGenerator(seed, frequency, tileSize, structures);
        }

        return new ProceduralWorldGenerator(new WorldGenerationConfig(seed, frequency, tileSize), structures: structures);
    }
}
