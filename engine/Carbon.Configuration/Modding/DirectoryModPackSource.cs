// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Filesystem-backed <see cref="IModPackSource"/> delegating to <see cref="ModPackDiscovery"/> (ADR-069).
/// </summary>
public sealed class DirectoryModPackSource : IModPackSource
{
    private readonly string _modsDirectory;
    private readonly string? _archiveCacheRoot;

    /// <summary>Creates a mod source scanning <paramref name="modsDirectory"/>.</summary>
    public DirectoryModPackSource(string modsDirectory, string? archiveCacheRoot = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modsDirectory);
        _modsDirectory = modsDirectory;
        _archiveCacheRoot = archiveCacheRoot;
    }

    /// <inheritdoc />
    public IReadOnlyList<ModPackEntry> Discover() =>
        ModPackDiscovery.Discover(_modsDirectory, _archiveCacheRoot);
}
