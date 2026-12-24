// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Host.Tests;

/// <summary>A clock whose timestamps (a tick is 100 ns) and UTC time move only when a test moves them.</summary>
internal sealed class ManualClock : TimeProvider
{
    private long _ticks = 1;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _ticks;

    public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero).AddTicks(_ticks);

    public void Advance(TimeSpan by) => _ticks += by.Ticks;
}
