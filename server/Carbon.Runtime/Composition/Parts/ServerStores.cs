// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Application.Data;

namespace Carbon.Runtime.Composition.Parts;

/// <summary>
/// The open database and the lock of a local world. The lock is freed after the last write of the database.
/// </summary>
internal sealed class ServerStores(FileStream? worldLock, CarbonDatabase database) : IDisposable
{
    /// <summary>Gets the database.</summary>
    public CarbonDatabase Database { get; } = database;

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Database.Dispose();
        worldLock?.Dispose();
    }
}
