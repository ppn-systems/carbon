// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Generators;

/// <summary>
/// The day of the bounty boards (ADR-077 D4), one for server and client: the server's ticks alone. The worlds tick
/// together, and a world's clock offset (<c>/time</c>), which moves its sky, moves neither this day nor its hour.
/// </summary>
public static class BountyCalendar
{
    /// <summary>The boards' day at <paramref name="serverTick"/>.</summary>
    public static int Day(ulong serverTick, ushort tickRate) => WorldProgression.ComputeDayNumber(serverTick, 0L, tickRate);

    /// <summary>The hour of that day in <c>[0, 24)</c>.</summary>
    public static float Hour(ulong serverTick, ushort tickRate) => WorldProgression.ComputeTimeOfDayHours(serverTick, tickRate);
}
