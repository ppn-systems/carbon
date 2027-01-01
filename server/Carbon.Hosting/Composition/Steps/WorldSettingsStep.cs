// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.Data.Stores.World;
using Carbon.Hosting.Composition.Runtime;
using Carbon.Hosting.Lifecycle;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;

namespace Carbon.Hosting.Composition.Steps;

/// <summary>
/// Holds what every stored world would be built from against what the database keeps (ADR-175 D1), before anything reads or
/// writes a world. All worlds are compared before the first new row, so a refused database is not written at all.
/// </summary>
internal static class WorldSettingsStep
{
    /// <summary>Checks the worlds and stores the rows of those the database does not know yet.</summary>
    /// <exception cref="RefusedStartException">A world grows from other values than the database keeps.</exception>
    public static async Task CheckAsync(WorldSettingsStore store, WorldTemplateCatalog worlds, ulong serverSeed)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(worlds);
        (List<WorldSettingsRecord> built, HashSet<string> ownSeeds) = BuiltFrom(worlds, serverSeed);
        WorldSettingsComparison first = await CompareAsync(store, built, ownSeeds).ConfigureAwait(false);
        List<WorldSettingsRecord> added = [.. first.Unknown.Where(row => KeepsChanges(worlds, row.WorldId))];
        if (added.Count > 0)
        {
            await store.AddAsync(added).ConfigureAwait(false);

            // Another server on the same database may have stored a world first.
            _ = await CompareAsync(store, built, ownSeeds).ConfigureAwait(false);
        }
    }

    // Every world with a row is compared, whatever its generator says now: the loader hands a world its rows by id.
    private static async Task<WorldSettingsComparison> CompareAsync(
        WorldSettingsStore store, List<WorldSettingsRecord> built, HashSet<string> ownSeeds)
    {
        WorldSettingsComparison compared = WorldSettingsComparison.Of(await store.LoadAllAsync().ConfigureAwait(false), built, ownSeeds);
        return compared.Differing.Count == 0
            ? compared
            : throw new RefusedStartException(
                HostExitCode.TerrainMismatch,
                $"This database holds {string.Join("; ", compared.Differing)}. Nothing in it was changed. " +
                "Start the server with the database's values, or give it a new database.");
    }

    private static bool KeepsChanges(WorldTemplateCatalog worlds, string worldId) =>
        worlds.All.Any(world => world.KeepsChanges && string.Equals(world.WorldId, worldId, StringComparison.OrdinalIgnoreCase));

    private static (List<WorldSettingsRecord> Built, HashSet<string> OwnSeeds) BuiltFrom(WorldTemplateCatalog worlds, ulong serverSeed)
    {
        List<WorldSettingsRecord> built = [];
        HashSet<string> ownSeeds = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < worlds.All.Count; i++)
        {
            WorldTemplate world = worlds.All[i];
            built.Add(new WorldSettingsRecord(
                world.WorldId, world.SeedOn(serverSeed), world.Frequency, world.TileSize, world.GeneratorKind,
                ProceduralWorldGenerator.GeneratorVersion));
            if (world.OwnSeed is not null)
            {
                _ = ownSeeds.Add(world.WorldId);
            }
        }

        return (built, ownSeeds);
    }
}
