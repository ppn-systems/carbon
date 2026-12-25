// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common;

namespace Carbon.Application.World;

/// <summary>The end of the worlds of a server: what waits for a tick fails, and what builds in the background stops.</summary>
/// <param name="worlds">The worlds.</param>
/// <param name="onTick">The requests the directory answers on its own tick.</param>
internal sealed class WorldShutdown(IReadOnlyList<AuthoritativeWorld> worlds, WorldTickQueue onTick)
{
    /// <summary>Fails every request that no tick will answer now.</summary>
    public void FailPendingCommands()
    {
        onTick.FailAll(OpStatus.Conflict);
        for (int i = 0; i < worlds.Count; i++)
        {
            worlds[i].FailPendingCommands();
        }
    }

    /// <summary>Stops the background builds of every world.</summary>
    /// <returns>Whether all of them stopped in time.</returns>
    public bool StopBackgroundBuilds(TimeSpan timeout)
    {
        bool allStopped = true;
        for (int i = 0; i < worlds.Count; i++)
        {
            if (!worlds[i].StopBackgroundBuilds(timeout))
            {
                allStopped = false;
            }
        }

        return allStopped;
    }
}
