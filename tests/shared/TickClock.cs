// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Testing;

/// <summary>
/// A wall clock that moves only with a world's ticks: it reads <paramref name="start"/> plus one tick length for every
/// tick run, however late in the real day the test runs and however the ticks are driven. Reading it past
/// <paramref name="lastTick"/> throws, so a test that reaches a scheduled event fails with its reason.
/// </summary>
/// <param name="start">What the clock reads at tick 0.</param>
/// <param name="tickRate">Ticks in a second.</param>
/// <param name="currentTick">The ticks run so far.</param>
/// <param name="lastTick">The last tick the clock may be read at.</param>
internal sealed class TickClock(DateTimeOffset start, int tickRate, Func<ulong> currentTick, ulong lastTick) : TimeProvider
{
    private readonly long _ticksPerStep = TimeSpan.TicksPerSecond / tickRate;

    public override DateTimeOffset GetUtcNow()
    {
        ulong tick = currentTick();
        return tick > lastTick
            ? throw new InvalidOperationException($"the test ran past tick {lastTick}, where its clock reaches a scheduled event; give it its own clock")
            : start.AddTicks((long)tick * _ticksPerStep);
    }
}
