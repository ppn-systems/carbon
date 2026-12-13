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
    /// <summary>Generator kind identifier for procedural surface Overworld maps.</summary>
    public const string ProceduralKind = "procedural";

    /// <summary>Generator kind identifier for the hand-crafted Skyhaven hub.</summary>
    public const string SkyhavenKind = "skyhaven";

    /// <summary>Generator kind identifier for procedural subterranean cavern maps.</summary>
    public const string CavernKind = "cavern";

    /// <summary>Creates an <see cref="IWorldGenerator"/> matching <paramref name="generatorKind"/>.</summary>
    public static IWorldGenerator Create(
        string generatorKind,
        ulong seed,
        float frequency,
        float tileSize,
        StructureCatalog structures)
    {
        ArgumentNullException.ThrowIfNull(structures);

        if (string.Equals(generatorKind, SkyhavenKind, StringComparison.OrdinalIgnoreCase))
        {
            return new SkyhavenGenerator(seed, frequency, tileSize, structures);
        }

        if (string.Equals(generatorKind, CavernKind, StringComparison.OrdinalIgnoreCase))
        {
            return new CavernWorldGenerator(seed, frequency, tileSize, structures);
        }

        return new ProceduralWorldGenerator(new WorldGenerationConfig(seed, frequency, tileSize), structures: structures);
    }
}
