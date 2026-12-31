// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Application.Persistence;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Rift.Rewards;

/// <summary>Reads the progress of characters before an offer judges it. A store that fails is logged, not thrown.</summary>
internal sealed class RiftProgressLoads(RiftLedger ledger, ILogger? logger)
{
    public async ValueTask<bool> TryLoadAsync(params IReadOnlyList<Guid> characterIds)
    {
        try
        {
            for (int i = 0; i < characterIds.Count; i++)
            {
                await ledger.LoadAsync(characterIds[i]).ConfigureAwait(false);
            }

            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger?.StoreFailed(ex, "Rift progress");
            return false;
        }
    }
}
