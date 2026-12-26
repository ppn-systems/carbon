// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;

namespace Carbon.Application.World.Tower;

/// <summary>The tower world's time: its tick, and the seconds of the tower table in ticks.</summary>
internal sealed class TowerTicks(IWorldClock clock, ushort tickRate)
{
    public ulong Now => clock.CurrentTick;

    public ulong In(int seconds) => (ulong)seconds * tickRate;

    /// <summary>The whole seconds, rounded up, until <paramref name="deadlineTick"/>.</summary>
    public int SecondsUntil(ulong deadlineTick)
    {
        ulong left = deadlineTick > this.Now ? deadlineTick - this.Now : 0UL;
        return (int)((left + tickRate - 1UL) / tickRate);
    }
}
