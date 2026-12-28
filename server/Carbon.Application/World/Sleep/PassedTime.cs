// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Sleep;

/// <summary>A stretch of world time that was slept and not ticked (ADR-200 D10).</summary>
/// <param name="Seconds">How long, in real seconds of the world.</param>
/// <param name="TickRate">World ticks per second.</param>
internal readonly record struct PassedTime(float Seconds, ushort TickRate)
{
    /// <summary>Gets the same stretch in ticks.</summary>
    public long Ticks => (long)System.Math.Ceiling(this.Seconds * (double)this.TickRate);
}
