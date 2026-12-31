// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Carbon.Contracts.Common.Discovery;
using Carbon.Desktop.Abstractions.Discovery;
using Carbon.Desktop.Networking.Singleplayer.Discovery;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client keeps of the calls it hears (ADR-203 D11, D12): bounded, from near senders, and gone with the calls.</summary>
public sealed class LanWorldListTests
{
    private readonly ManualClock _clock = new();

    private static LanCall Call(ushort port = 57210, byte players = 1, string name = "Valley") => new(1, name, port, players, 8);

    private static IPAddress Home(int last) => new([192, 168, 1, (byte)last]);

    [Fact]
    public void Hear_ACall_ListsTheSendersAddressAndTheCallsPort()
    {
        LanWorldList list = new(_clock);

        list.Hear(Home(20).MapToIPv6(), Call(port: 40000, players: 3));

        list.Collect().Should().Equal(new LanWorld("Valley", "192.168.1.20", 40000, 3, 8, 1));
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("203.0.113.5")]
    [InlineData("2001:db8::1")]
    public void Hear_AnAddressTheDoorWouldRefuse_IsIgnored(string sender)
    {
        LanWorldList list = new(_clock);

        list.Hear(IPAddress.Parse(sender), Call());

        list.Collect().Should().BeEmpty();
    }

    [Fact]
    public void Hear_AFloodFromOneSender_HoldsAFewOfItAndLeavesRoomForOthers()
    {
        LanWorldList list = new(_clock);

        for (ushort port = 1; port <= 500; port++)
        {
            list.Hear(Home(1), Call(port));
        }

        list.Hear(Home(2), Call());

        list.Collect().Select(w => w.Host).Should().Equal(
            Enumerable.Repeat("192.168.1.1", LanWorldList.MaxPerSender).Append("192.168.1.2"));
    }

    [Fact]
    public void Hear_MoreWorldsThanTheListHolds_KeepsTheFirst()
    {
        LanWorldList list = new(_clock);

        for (int sender = 1; sender <= 40; sender++)
        {
            list.Hear(Home(sender), Call());
        }

        list.Collect().Should().HaveCount(LanWorldList.MaxWorlds);
        list.Collect()[^1].Host.Should().Be($"192.168.1.{LanWorldList.MaxWorlds}");
    }

    [Fact]
    public void Collect_TheSameCallAgain_ReturnsTheSameListAndAChangeAnother()
    {
        LanWorldList list = new(_clock);
        list.Hear(Home(1), Call());
        IReadOnlyList<LanWorld> first = list.Collect();

        list.Hear(Home(1), Call());
        list.Collect().Should().BeSameAs(first);

        list.Hear(Home(1), Call(players: 2));
        list.Collect().Should().NotBeSameAs(first).And.ContainSingle().Which.Players.Should().Be(2);
    }

    [Fact]
    public void Collect_AfterTheCallsStop_ForgetsTheWorld()
    {
        LanWorldList list = new(_clock);
        list.Hear(Home(1), Call());
        list.Hear(Home(2), Call());

        _clock.Advance(LanWorldList.Silence - TimeSpan.FromSeconds(1));
        list.Hear(Home(2), Call());
        list.Collect().Should().HaveCount(2);
        _clock.Advance(TimeSpan.FromSeconds(1));

        list.Collect().Should().ContainSingle().Which.Host.Should().Be("192.168.1.2");
    }

    [Fact]
    public void Budget_MoreThanItsShareInASecond_IsRefusedUntilTheNext()
    {
        CallBudget budget = new(_clock);

        int taken = Enumerable.Range(0, 1000).Count(_ => budget.TryTake());
        _clock.Advance(TimeSpan.FromSeconds(1));

        taken.Should().Be(CallBudget.PerSecond);
        budget.TryTake().Should().BeTrue();
    }
}
