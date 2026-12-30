// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Tower;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Hosting;

/// <summary>Sends out the returns from the arenas, and saves what a run reached. Call outside the world lock.</summary>
internal sealed class ArenaDispatch(ArenaWayHome wayHome, TowerLedger tower, RiftProgressSaves? rift, ILogger logger)
{
    /// <summary>Dispatches what the tick staged.</summary>
    public void Dispatch()
    {
        if (wayHome.Dispatch())
        {
            _ = tower.SaveTowerBestAsync(logger, CancellationToken.None);
            rift?.Start();
        }
    }
}
