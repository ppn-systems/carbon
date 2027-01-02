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
        if (MathF.Abs(frequency - ProceduralWorldGenerator.DefaultFrequency) < 1e-7f &&
            MathF.Abs(tileSize - WorldGenerationConfig.DefaultTileSize) < 1e-4f)
        {
            if (WorldGeneratorFactory.IsProcedural(generatorKind))
            {
                return this.CreateWorldGenerator(seed);
            }

            if (string.Equals(generatorKind, WorldGeneratorKinds.Cavern, StringComparison.OrdinalIgnoreCase))
            {
                return new CavernWorldGenerator(this.CreateWorldGenerator(seed));
            }
        }

        return WorldGeneratorFactory.Create(generatorKind, seed, frequency, tileSize, structures);
    }

    private StructureCatalog Synced() =>
        _structures.Current ?? throw new InvalidOperationException("structures.json has not been synced from the server yet.");
}
