// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Days;

/// <summary>
/// Turns a clock of ticks and an offset into the time that is kept and back. The kept time does not depend on the tick rate,
/// and coming back moves the offset, never the tick, which deadlines and secret rolls count.
/// </summary>
public static class WorldClockTime
{
    /// <summary>Gets the time a world's clock has run at <paramref name="tick"/>.</summary>
    public static long Milliseconds(ulong tick, long offsetTicks, ushort tickRate)
    {
        ArgumentOutOfRangeException.ThrowIfZero(tickRate);
        long ticks = unchecked((long)tick + offsetTicks);
        return (long)Math.Round(ticks * 1000.0 / tickRate);
    }

    /// <summary>Gets the offset that makes a world at <paramref name="tick"/> show <paramref name="milliseconds"/>.</summary>
    public static long OffsetTicks(long milliseconds, ulong tick, ushort tickRate)
    {
        ArgumentOutOfRangeException.ThrowIfZero(tickRate);
        long ticks = (long)Math.Round(milliseconds * (double)tickRate / 1000.0);
        return unchecked(ticks - (long)tick);
    }
}
