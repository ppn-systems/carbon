// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;

namespace Carbon.App.Networking.World;

/// <summary>
/// The local world generators, built with the structures.json the server synced. A generator caches its own world's
/// river regions, so one is kept per seed and catalog: re-entries into the same world share it (ADR-045 D7).
/// </summary>
/// <param name="structures">The synced structures.</param>
internal sealed class ZoneGenerators(SyncedStructureCatalog structures)
{
    private readonly SyncedStructureCatalog _structures = structures ?? throw new ArgumentNullException(nameof(structures));
    private readonly Lock _gate = new();
    private ProceduralWorldGenerator? _generator;
    private ulong _generatorSeed;
    private StructureCatalog? _generatorStructures;

    /// <summary>
    /// Gets the local world generator for <paramref name="seed"/>, creating it the first time. Villages are planned from
    /// <c>structures.json</c> footprints, so the generator takes the server's synced catalog; entering the world waits for
    /// the config sync. The same seed and catalog return the same generator.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown before the first config sync.</exception>
    public ProceduralWorldGenerator CreateWorldGenerator(ulong seed)
    {
        StructureCatalog structures = this.Synced();
        lock (_gate)
        {
            if (_generator is null || _generatorSeed != seed || !ReferenceEquals(_generatorStructures, structures))
            {
                _generator = new(seed, structures: structures);
                _generatorSeed = seed;
                _generatorStructures = structures;
            }

            return _generator;
        }
    }

    /// <summary>
    /// Gets the generator of a zone: the kept one when it is the ordinary procedural world of its seed, and a mine under
    /// that world takes its entrances from the kept one.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown before the first config sync.</exception>
    public IWorldGenerator CreateZoneGenerator(string generatorKind, ulong seed, float frequency, float tileSize)
    {
        StructureCatalog structures = this.Synced();
        if (WorldGeneratorFactory.IsProcedural(generatorKind) && IsOfTheKept(frequency, tileSize))
        {
            return this.CreateWorldGenerator(seed);
        }

        // A world under the ground takes the entrances of the surface above it, so that no second surface is built.
        if (WorldGeneratorKinds.IsUnderground(generatorKind) && IsOfTheKept(frequency, tileSize))
        {
            ProceduralWorldGenerator surface = this.CreateWorldGenerator(seed);
            return string.Equals(generatorKind, WorldGeneratorKinds.Underworld, StringComparison.OrdinalIgnoreCase)
                ? new UnderworldWorldGenerator(surface)
                : new CavernWorldGenerator(surface);
        }

        return WorldGeneratorFactory.Create(generatorKind, seed, frequency, tileSize, structures);
    }

    // The kept surface is built with the defaults; only a zone of exactly those values lies over or on it.
    private static bool IsOfTheKept(float frequency, float tileSize) =>
        frequency.Equals(ProceduralWorldGenerator.DefaultFrequency) && tileSize.Equals(WorldGenerationConfig.DefaultTileSize);

    private StructureCatalog Synced() =>
        _structures.Current ?? throw new InvalidOperationException("structures.json has not been synced from the server yet.");
}
