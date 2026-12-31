// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Time;

namespace Carbon.Host.Tests;

/// <summary>The clock of a service a test builds by itself.</summary>
internal static class TestClock
{
    public static WorldTickClock At(ulong tick)
    {
        WorldTickClock clock = new();
        clock.WindTo(tick);
        return clock;
    }
}
