// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Hosting.Launch.Settings;

/// <summary>Where the world is kept.</summary>
public sealed record DatabaseSettings
{
    /// <summary>Gets the directory containing the <c>Nalix.Database</c> WAL segments and snapshots.</summary>
    public required string Directory { get; init; }
}
