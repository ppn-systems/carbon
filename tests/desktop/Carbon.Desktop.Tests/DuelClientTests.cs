// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Duels.S2C;
using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Status;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client's side of duels (ADR-084): <c>/duel</c>, what a pushed state does to the screen and the clock text.</summary>
public sealed class DuelClientTests
{
    [Fact]
    public void SlashDuel_NamesThePlayerToChallenge()
    {
        ChatCommand command = ChatCommand.Parse("/duel Bob", ChatChannel.Nearby, null);

        command.Kind.Should().Be(ChatCommandKind.Duel);
        command.TargetName.Should().Be("Bob");
        ChatCommand.Parse("/duel", ChatChannel.Nearby, null).Kind.Should().Be(ChatCommandKind.Invalid);
    }

    [Fact]
    public void ARefusal_LeavesTheDuelOnScreen_AndItsEndTakesItAway()
    {
        DuelSession session = new(Outbox.Offline);
        using DuelChangedEvent fighting = new() { Phase = DuelPhase.Fighting, OpponentNetworkId = 7UL, Radius = 384f, TimeLeftMs = 1_000U };
        using DuelChangedEvent refused = new() { Phase = DuelPhase.Ended, Result = DuelResult.Busy, OpponentNetworkId = 9UL };
        using DuelChangedEvent won = new() { Phase = DuelPhase.Ended, Result = DuelResult.Victory, OpponentNetworkId = 7UL, Radius = 384f };

        session.OnStatus(fighting);
        session.OnStatus(refused);
        session.Current.Should().NotBeNull();
        session.LastEnd.Result.Should().Be(DuelResult.Busy);

        session.OnStatus(won);
        session.Current.Should().BeNull();
        session.LastEnd.Result.Should().Be(DuelResult.Victory);
    }

    [Theory]
    [InlineData(180d, "3:00")]
    [InlineData(2.1d, "0:03")]
    [InlineData(-1d, "0:00")]
    public void Clock_RoundsUp(double seconds, string shown) => MatchClock.Format(TimeSpan.FromSeconds(seconds)).Should().Be(shown);
}
