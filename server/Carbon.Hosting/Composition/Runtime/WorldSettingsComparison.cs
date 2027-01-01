// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Abstractions.Persistence.World;

namespace Carbon.Hosting.Composition.Runtime;

/// <summary>One pass over the worlds of this server and the rows the database keeps of them (ADR-175 D1).</summary>
/// <param name="Differing">Each world that would grow from other values than its row, with every value that differs.</param>
/// <param name="Unknown">The worlds the database has no row of.</param>
internal sealed record WorldSettingsComparison(IReadOnlyList<string> Differing, IReadOnlyList<WorldSettingsRecord> Unknown)
{
    /// <summary>Compares what the worlds are built with to the rows. A row of a world that is gone is not compared.</summary>
    /// <param name="stored">The rows of the database.</param>
    /// <param name="built">What the worlds of this server are built with.</param>
    /// <param name="withSeedOfTheirOwn">The ids of the worlds whose seed stands in <c>worlds.json</c>.</param>
    public static WorldSettingsComparison Of(
        IReadOnlyList<WorldSettingsRecord> stored, IReadOnlyList<WorldSettingsRecord> built, IReadOnlySet<string> withSeedOfTheirOwn)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(built);
        ArgumentNullException.ThrowIfNull(withSeedOfTheirOwn);

        Dictionary<string, WorldSettingsRecord> rows = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < stored.Count; i++)
        {
            rows[stored[i].WorldId] = stored[i];
        }

        List<string> differing = [];
        List<WorldSettingsRecord> unknown = [];
        for (int i = 0; i < built.Count; i++)
        {
            WorldSettingsRecord now = built[i];
            if (!rows.TryGetValue(now.WorldId, out WorldSettingsRecord? row))
            {
                unknown.Add(now);
            }
            else if (Differences(row, now, withSeedOfTheirOwn.Contains(now.WorldId)) is { Count: > 0 } differences)
            {
                differing.Add($"world '{now.WorldId}' with {string.Join(", ", differences)}");
            }
        }

        return new WorldSettingsComparison(differing, unknown);
    }

    private static List<string> Differences(WorldSettingsRecord stored, WorldSettingsRecord now, bool ownSeed)
    {
        List<string> differences = [];
        if (stored.Seed != now.Seed)
        {
            // A world without a seed of its own may have lost the one worlds.json gave it.
            string where = ownSeed ? "worlds.json" : "CARBON_WORLD_SEED, or worldSeed in worlds.json";
            differences.Add(string.Create(CultureInfo.InvariantCulture, $"world seed {stored.Seed}, not {now.Seed} ({where})"));
        }

        if (stored.Frequency != now.Frequency)
        {
            differences.Add(string.Create(CultureInfo.InvariantCulture, $"frequency {stored.Frequency}, not {now.Frequency} (worlds.json)"));
        }

        if (stored.TileSize != now.TileSize)
        {
            differences.Add(string.Create(CultureInfo.InvariantCulture, $"tile size {stored.TileSize}, not {now.TileSize} (worlds.json)"));
        }

        if (!string.Equals(stored.Generator, now.Generator, StringComparison.OrdinalIgnoreCase))
        {
            differences.Add($"generator '{stored.Generator}', not '{now.Generator}' (worlds.json)");
        }

        if (stored.GeneratorVersion != now.GeneratorVersion)
        {
            // No setting changes it: this build would drop every stored change of another version.
            differences.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"generator version {stored.GeneratorVersion}, not {now.GeneratorVersion} (this build of the server)"));
        }

        return differences;
    }
}
