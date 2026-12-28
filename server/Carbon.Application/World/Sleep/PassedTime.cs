// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Sleep;

/// <summary>A stretch of world time that was slept and not ticked (ADR-200 D10).</summary>
/// <param name="Seconds">How long, in whole real seconds of the world.</param>
/// <param name="TickRate">World ticks per second.</param>
internal readonly record struct PassedTime(long Seconds, ushort TickRate)
{
    /// <summary>Gets the same stretch in ticks.</summary>
    public long Ticks => this.Seconds * this.TickRate;
}
