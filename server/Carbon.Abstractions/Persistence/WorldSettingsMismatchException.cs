// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Carbon.Abstractions.Persistence;

/// <summary>A world would grow from other values than those its database keeps (ADR-175 D1).</summary>
public sealed class WorldSettingsMismatchException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="WorldSettingsMismatchException"/> class.</summary>
    public WorldSettingsMismatchException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="WorldSettingsMismatchException"/> class.</summary>
    /// <param name="message">The error message.</param>
    public WorldSettingsMismatchException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="WorldSettingsMismatchException"/> class.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The cause.</param>
    public WorldSettingsMismatchException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Throws unless every world the database keeps grows from what it did. A world only one side knows is not compared.
    /// </summary>
    /// <param name="stored">The rows of the database.</param>
    /// <param name="built">What the worlds of this server are built with.</param>
    /// <param name="withSeedOfTheirOwn">The ids of the worlds whose seed stands in <c>worlds.json</c>.</param>
    /// <exception cref="WorldSettingsMismatchException">A value differs; the one-line message names every one.</exception>
    public static void ThrowIfDifferent(
        IReadOnlyList<WorldSettingsRecord> stored, IReadOnlyList<WorldSettingsRecord> built, IReadOnlySet<string> withSeedOfTheirOwn)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(built);
        ArgumentNullException.ThrowIfNull(withSeedOfTheirOwn);

        List<string> worlds = [];
        for (int i = 0; i < built.Count; i++)
        {
            WorldSettingsRecord now = built[i];
            for (int j = 0; j < stored.Count; j++)
            {
                if (string.Equals(stored[j].WorldId, now.WorldId, StringComparison.OrdinalIgnoreCase)
                    && Differences(stored[j], now, withSeedOfTheirOwn.Contains(now.WorldId)) is { Count: > 0 } differences)
                {
                    worlds.Add($"world '{now.WorldId}' with {string.Join(", ", differences)}");
                }
            }
        }

        if (worlds.Count > 0)
        {
            throw new WorldSettingsMismatchException(
                $"This database holds {string.Join("; ", worlds)}. Nothing in it was changed. " +
                "Start the server with the database's values, or give it a new database.");
        }
    }

    private static List<string> Differences(WorldSettingsRecord stored, WorldSettingsRecord now, bool ownSeed)
    {
        List<string> differences = [];
        if (stored.Seed != now.Seed)
        {
            string where = ownSeed ? "worlds.json" : "CARBON_WORLD_SEED";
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

        return differences;
    }
}
