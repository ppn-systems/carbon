// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Host.Lifecycle;
using Carbon.Maps.Worlds;

namespace Carbon.Host.Composition;

/// <summary>
/// Holds what every stored world would be built from against what the database keeps (ADR-175 D1), before anything reads or
/// writes a world. All worlds are compared before the first new row, so a refused database is not written at all.
/// </summary>
internal static class WorldSettingsStep
{
    /// <summary>Checks the worlds and stores the rows of those the database does not know yet.</summary>
    /// <exception cref="RefusedStartException">A world grows from other values than the database keeps.</exception>
    public static async Task CheckAsync(IWorldSettingsStore store, WorldTemplateCatalog worlds, ulong serverSeed)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(worlds);
        (List<WorldSettingsRecord> built, HashSet<string> ownSeeds) = BuiltFrom(worlds, serverSeed);
        try
        {
            IReadOnlyList<WorldSettingsRecord> stored = await store.LoadAllAsync().ConfigureAwait(false);
            WorldSettingsMismatchException.ThrowIfDifferent(stored, built, ownSeeds);
            List<WorldSettingsRecord> unknown = built.FindAll(world => !Knows(stored, world.WorldId));
            if (unknown.Count > 0)
            {
                await store.AddAsync(unknown).ConfigureAwait(false);

                // Another server on the same database may have stored a world first.
                WorldSettingsMismatchException.ThrowIfDifferent(await store.LoadAllAsync().ConfigureAwait(false), built, ownSeeds);
            }
        }
        catch (WorldSettingsMismatchException refused)
        {
            throw new RefusedStartException(HostExitCode.TerrainMismatch, refused.Message, refused);
        }
    }

    private static (List<WorldSettingsRecord> Built, HashSet<string> OwnSeeds) BuiltFrom(WorldTemplateCatalog worlds, ulong serverSeed)
    {
        List<WorldSettingsRecord> built = [];
        HashSet<string> ownSeeds = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < worlds.All.Count; i++)
        {
            WorldTemplate world = worlds.All[i];
            if (!world.KeepsChanges)
            {
                continue;
            }

            built.Add(new WorldSettingsRecord(world.WorldId, world.SeedOn(serverSeed), world.Frequency, world.TileSize, world.GeneratorKind));
            if (world.OwnSeed is not null)
            {
                _ = ownSeeds.Add(world.WorldId);
            }
        }

        return (built, ownSeeds);
    }

    private static bool Knows(IReadOnlyList<WorldSettingsRecord> stored, string worldId)
    {
        for (int i = 0; i < stored.Count; i++)
        {
            if (string.Equals(stored[i].WorldId, worldId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
