// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Host.Lifecycle;

/// <summary>A local world's lives: each end is stored first, then the world's end file is told.</summary>
internal sealed class MarkedLifeStore(ILifeStore lives, OwnerEnd owner) : ILifeStore
{
    public async Task EndLifeAsync(LifeEnd life, CancellationToken ct = default)
    {
        await lives.EndLifeAsync(life, ct).ConfigureAwait(false);
        await owner.TakeAsync(life).ConfigureAwait(false);
    }
}
