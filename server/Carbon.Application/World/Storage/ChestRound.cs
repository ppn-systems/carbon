// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Storage;

/// <summary>What the tick does for chests: it sweeps those that are gone, then pushes the totals that are due.</summary>
internal sealed class ChestRound(ChestSpill spill, StorageWatchers watchers)
{
    /// <summary>Ticks between sweeps that spill the contents of demolished chests onto the ground.</summary>
    public const int SweepIntervalTicks = 30;

    private readonly ChestSpill _spill = spill ?? throw new ArgumentNullException(nameof(spill));
    private readonly StorageWatchers _watchers = watchers ?? throw new ArgumentNullException(nameof(watchers));

    /// <summary>Runs one tick. Call under the world lock.</summary>
    public void TickLocked(ulong tick)
    {
        if (tick % SweepIntervalTicks == 0)
        {
            _spill.SweepLocked();
        }

        _watchers.TickLocked();
    }
}
