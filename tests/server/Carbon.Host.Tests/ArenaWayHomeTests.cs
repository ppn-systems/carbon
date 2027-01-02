// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Application.World.Arenas;
using Carbon.Contracts.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The moves home a tick of an arena queues (ADR-095, ADR-106): started after it, and once for each arrival.</summary>
public sealed class ArenaWayHomeTests
{
    [Fact]
    public void SendOut_TwiceBeforeArriving_MovesOnce_AndAgainAfterArriving()
    {
        List<ulong> moved = [];
        ArenaWayHome home = new();
        home.SetReturnCallback(
            connection =>
            {
                moved.Add(connection);
                return Task.FromResult(OpStatus.Ok);
            },
            retryTicks: 30UL,
            logger: null);

        home.SendOut(7UL).Should().BeTrue();
        home.SendOut(7UL).Should().BeFalse("the move is already queued");
        home.SwapLocked();
        moved.Should().BeEmpty("nobody is moved under the world lock");
        _ = home.Dispatch();
        home.SendOut(7UL).Should().BeFalse("the move has started and the player has not arrived");
        home.SwapLocked();
        _ = home.Dispatch();
        moved.Should().Equal(7UL);

        home.Forget(7UL);
        home.SendOut(7UL).Should().BeTrue();
        home.SwapLocked();
        _ = home.Dispatch();
        moved.Should().Equal(7UL, 7UL);
    }

    [Fact]
    public void RequestProgressSave_IsHandedOverOnce_ByTheDispatchAfterTheSwap()
    {
        ArenaWayHome home = new();

        home.RequestProgressSave();
        home.Dispatch().Should().BeFalse("the tick has not handed it over yet");
        home.SwapLocked();
        home.Dispatch().Should().BeTrue();
        home.Dispatch().Should().BeFalse();
    }
}
