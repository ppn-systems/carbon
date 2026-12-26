// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;

namespace Carbon.Application.World.Arenas;

/// <summary>An arena world's time: its tick, and the seconds of its table in ticks.</summary>
internal sealed class ArenaTicks(IWorldClock clock, ushort tickRate)
{
    public ulong Now => clock.CurrentTick;

    public ulong In(int seconds) => (ulong)seconds * tickRate;

    /// <summary>Whether this tick starts another span of <paramref name="seconds"/>.</summary>
    public bool IsEvery(int seconds) => this.Now % this.In(seconds) == 0UL;

    /// <summary>The whole seconds in <paramref name="ticks"/>.</summary>
    public int WholeSeconds(ulong ticks) => (int)(ticks / tickRate);

    /// <summary>The seconds in <paramref name="ticks"/>, rounded up.</summary>
    public ulong SecondsUp(ulong ticks) => (ticks + tickRate - 1UL) / tickRate;

    /// <summary>The seconds, rounded up, until <paramref name="deadlineTick"/>; 0 once it has passed.</summary>
    public ulong SecondsUntil(ulong deadlineTick) => this.SecondsUp(deadlineTick > this.Now ? deadlineTick - this.Now : 0UL);
}
