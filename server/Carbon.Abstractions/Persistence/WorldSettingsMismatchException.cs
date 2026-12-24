// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Carbon.Abstractions.Persistence;

/// <summary>The server was started with terrain settings other than those of its database (ADR-128).</summary>
public sealed class WorldSettingsMismatchException : Exception
{
    /// <summary>The process exit code of a host that refused these settings.</summary>
    public const int ExitCode = 5;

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

    /// <summary>Throws unless the server was started with the settings the database keeps.</summary>
    /// <param name="stored">The settings of the database.</param>
    /// <param name="configured">The settings the server was started with.</param>
    /// <exception cref="WorldSettingsMismatchException">A value differs; the message names both.</exception>
    public static void ThrowIfDifferent(WorldSettingsRecord stored, WorldSettingsRecord configured)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(configured);
        if (stored == configured)
        {
            return;
        }

        List<string> differences = [];
        if (stored.Seed != configured.Seed)
        {
            differences.Add(string.Create(CultureInfo.InvariantCulture, $"world seed {stored.Seed}, not {configured.Seed} (CARBON_WORLD_SEED)"));
        }

        if (stored.Frequency != configured.Frequency)
        {
            differences.Add(string.Create(CultureInfo.InvariantCulture, $"frequency {stored.Frequency}, not {configured.Frequency}"));
        }

        if (stored.TileSize != configured.TileSize)
        {
            differences.Add(string.Create(CultureInfo.InvariantCulture, $"tile size {stored.TileSize}, not {configured.TileSize}"));
        }

        throw new WorldSettingsMismatchException(
            $"This database holds a world with {string.Join("; ", differences)}. Nothing in it was changed. " +
            "Start the server with the database's values, or give it a new database.");
    }
}
