// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Desktop.Networking.Bounties;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A world's clock offset (<c>/time</c>) moves its sky, not the bounty boards (ADR-077 D4).</summary>
public sealed class BountyClockTests
{
    [Fact]
    public void ClockOffset_MovesTheWorldsDay_NotTheBoardsDayOrHour()
    {
        ServerClock clock = new() { Time = 900.0 };
        EnvironmentSession sky = new(clock, new Lock(), new FarmingSession(Outbox.Offline, new SessionFeedback(new Lock()), static (_, _, _) => { }), () => true);
        BountyClock boards = new(clock, () => true);
        int? day = boards.Day;
        float? hour = boards.Hour;
        int? sunrise = sky.DayNumber;
        using WorldEnvironmentChangedEvent packet = new() { ServerTick = 27_000, TimeOffsetTicks = 90_000 };

        sky.OnWorldEnvironmentChangedEvent(packet);

        sky.DayNumber.Should().BeGreaterThan(sunrise!.Value);
        boards.Day.Should().Be(day).And.Be(2);
        boards.Hour.Should().Be(hour);
    }
}
