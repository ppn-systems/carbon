// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
using Carbon.Application.Persistence;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Arenas;

/// <summary>Sends out the returns from the arenas, and saves what a run reached. Call outside the world lock.</summary>
internal sealed class ArenaDispatch(ArenaGrounds arenas, TowerLedger tower, RiftService rift, ILogger logger)
{
    /// <summary>Dispatches what the tick staged.</summary>
    public void Dispatch()
    {
        if (arenas.Dispatch())
        {
            _ = tower.SaveTowerBestAsync(ex => logger.StoreFailed(ex, "Tower progress"), CancellationToken.None);
            rift.SaveRiftProgress();
        }
    }
}
