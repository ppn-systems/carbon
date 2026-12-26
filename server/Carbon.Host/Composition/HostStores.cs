// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Application.World.Entropy;
using Carbon.Infrastructure.Persistence;

namespace Carbon.Host.Composition;

/// <summary>
/// The open database, the secret its world rolls with, and the lock of a local world. The lock is freed after the last
/// write of the stores.
/// </summary>
internal sealed class HostStores(FileStream? worldLock, PersistenceStores stores, GameplayEntropy entropy) : IDisposable
{
    /// <summary>Gets the stores.</summary>
    public PersistenceStores Stores { get; } = stores;

    /// <summary>Gets what gameplay rolls are keyed with (ADR-026).</summary>
    public GameplayEntropy Entropy { get; } = entropy;

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Stores.Dispose();
        worldLock?.Dispose();
    }
}
