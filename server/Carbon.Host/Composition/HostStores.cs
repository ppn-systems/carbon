// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Infrastructure.Persistence;

namespace Carbon.Host.Composition;

/// <summary>
/// The open database and the lock of a local world. The lock is freed after the last write of the stores.
/// </summary>
internal sealed class HostStores(FileStream? worldLock, PersistenceStores stores) : IDisposable
{
    /// <summary>Gets the stores.</summary>
    public PersistenceStores Stores { get; } = stores;

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Stores.Dispose();
        worldLock?.Dispose();
    }
}
