// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;

namespace Carbon.Application.World.War;

/// <summary>The clock of the war world, in ticks. Phases and respawns are counted in these.</summary>
/// <param name="Clock">Reads the current tick.</param>
/// <param name="Rate">Ticks per second.</param>
internal readonly record struct WarTicks(IWorldClock Clock, ushort Rate)
{
    /// <summary>Gets the current tick.</summary>
    public ulong Now => this.Clock.CurrentTick;

    /// <summary>Gets whether this tick starts a second: what is done once a second is done now.</summary>
    public bool IsWholeSecond => this.Now % this.Rate == 0UL;

    /// <summary>Gets how many ticks a number of seconds is.</summary>
    public ulong Of(int seconds) => (ulong)seconds * this.Rate;
}
