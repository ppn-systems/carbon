// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Time;

namespace Carbon.Application.World.Core.Time;

/// <summary>A world's time as its features count it: the current tick, and seconds in ticks and back.</summary>
internal sealed class WorldTicks(IWorldClock clock, ushort tickRate)
{
    /// <summary>Gets the current tick.</summary>
    public ulong Now => clock.CurrentTick;

    /// <summary>Gets the ticks per second.</summary>
    public ushort Rate => tickRate;

    /// <summary>Gets whether this tick starts a second: what is done once a second is done now.</summary>
    public bool IsWholeSecond => this.Now % tickRate == 0UL;

    /// <summary>Gets how many ticks a number of seconds is.</summary>
    public ulong Of(int seconds) => SimulationTicks.Whole((ulong)seconds, tickRate);

    /// <summary>Whether this tick starts another span of <paramref name="seconds"/>.</summary>
    public bool IsEvery(int seconds) => this.Now % this.Of(seconds) == 0UL;

    /// <summary>The whole seconds in <paramref name="ticks"/>.</summary>
    public int WholeSeconds(ulong ticks) => (int)(ticks / tickRate);

    /// <summary>The seconds in <paramref name="ticks"/>, rounded up.</summary>
    public ulong SecondsUp(ulong ticks) => (ticks + tickRate - 1UL) / tickRate;

    /// <summary>The seconds, rounded up, until <paramref name="deadlineTick"/>; 0 once it has passed.</summary>
    public ulong SecondsUntil(ulong deadlineTick) => this.SecondsUp(deadlineTick > this.Now ? deadlineTick - this.Now : 0UL);
}
