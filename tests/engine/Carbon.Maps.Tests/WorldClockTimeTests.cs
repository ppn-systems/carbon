// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Days;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class WorldClockTimeTests
{
    [Theory]
    [InlineData(0UL, 0L, (ushort)30)]
    [InlineData(1234567UL, 890L, (ushort)30)]
    [InlineData(10UL, -3000L, (ushort)20)]
    [InlineData(1UL, 0L, (ushort)60)]
    public void OffsetTicks_OfKeptTime_GivesTheSameClockOnAnyTick(ulong tick, long offset, ushort tickRate)
    {
        long kept = WorldClockTime.Milliseconds(tick, offset, tickRate);

        long restored = WorldClockTime.OffsetTicks(kept, 7UL, tickRate);

        (7L + restored).Should().Be((long)tick + offset);
    }

    [Fact]
    public void Milliseconds_DoNotDependOnTheTickRate()
    {
        WorldClockTime.Milliseconds(600UL, 0L, 30).Should().Be(20_000L);
        WorldClockTime.OffsetTicks(20_000L, 0UL, 20).Should().Be(400L);
    }
}
