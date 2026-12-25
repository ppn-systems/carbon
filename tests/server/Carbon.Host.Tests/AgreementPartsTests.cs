// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using static Carbon.Host.Tests.AgreementFixture;

namespace Carbon.Host.Tests;

/// <summary>What a trade and a duel share: the limit of requests, the block between two players and the line in chat.</summary>
public sealed class AgreementPartsTests
{
    private static readonly Guid s_asker = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid s_other = new("00000000-0000-0000-0000-000000000002");

    [Fact]
    public void RequestLimit_IsReached_AfterAsManyAsItAllows_UntilTheOldestLeftTheWindow()
    {
        RequestLimit limit = new(max: 2, windowTicks: 100);
        limit.Record(s_asker, 0);
        limit.IsReached(s_asker, 0).Should().BeFalse();
        limit.Record(s_asker, 10);

        limit.IsReached(s_asker, 99).Should().BeTrue();
        limit.IsReached(s_asker, 100).Should().BeFalse("the first left the window");
        limit.IsReached(s_other, 50).Should().BeFalse("it is counted by character");
        limit.Record(s_asker, 100);
        limit.IsReached(s_asker, 109).Should().BeTrue();
        limit.IsReached(s_asker, 110).Should().BeFalse();
    }

    [Fact]
    public void RequestLimit_Forget_DropsOnlyCharactersWhoseNewestRequestLeftTheWindow()
    {
        RequestLimit limit = new(max: 2, windowTicks: 100);
        limit.Record(s_asker, 0);
        limit.Record(s_asker, 60);
        limit.Record(s_other, 0);

        limit.Forget(100);
        limit.Count.Should().Be(1);
        limit.Forget(159);
        limit.Count.Should().Be(1);
        limit.Forget(160);
        limit.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(Alice, "Bob")]
    [InlineData(Bob, "Alice")]
    public void PlayerBlocks_IsBetween_WhenEitherBlocksTheOther(ulong blocker, string blocked)
    {
        AgreementFixture f = new();
        PlayerBlocks blocks = new(() => f.Blocks);
        blocks.IsBetween(f.Player(Alice), f.Player(Bob)).Should().BeFalse();

        _ = f.Blocks.Blocked.Add((blocker, blocked));

        blocks.IsBetween(f.Player(Alice), f.Player(Bob)).Should().BeTrue();
        new PlayerBlocks(() => null).IsBetween(f.Player(Alice), f.Player(Bob)).Should().BeFalse("a world without chat blocks no one");
    }

    [Fact]
    public void ChatInvitations_Send_OffersEachOnceWithItsOwnAnswer()
    {
        ChatInvitations invitations = new();
        PartyFixture.FakeNotices notices = new();
        List<(ulong Target, ulong Requester, bool Accept)> answers = [];
        invitations.Add(new ChatInvitation(1, 11, "Ann", SystemNoticeKind.TradeInvite, 20, (t, r, a) => answers.Add((t, r, a))));
        invitations.Add(new ChatInvitation(2, 22, "Ben", SystemNoticeKind.DuelInvite, 20, (t, r, a) => answers.Add((t, r, a))));

        invitations.Send(notices);
        invitations.Send(notices);
        notices.Answer(2, accept: false);
        notices.Answer(1, accept: true);

        notices.Lines.Should().HaveCount(2);
        notices.Lines[0].Kind.Should().Be(SystemNoticeKind.TradeInvite);
        notices.Lines[0].Args.Should().Equal(["Ann"]);
        notices.Lines[1].Connection.Should().Be(2UL);
        answers.Should().Equal((2UL, 22UL, false), (1UL, 11UL, true));
    }

    [Fact]
    public void TradeTick_WithATradeOpenARequestWaitingAndLimitsToForget_AllocatesNothing()
    {
        AgreementFixture f = new();
        PlayerTradeService trades = f.World.PlayerTrades;
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
        trades.RespondLocked(Bob, f.NetworkId(Alice), accept: true).Should().Be(PlayerTradeResult.None);
        trades.RequestLocked(Carol, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.Busy);
        f.World.PlayerTrades.SessionCount.Should().Be(1);

        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 200, _ => trades.TickLocked());

        window.Bytes.Should().Be(0, window.ToString());
        trades.SessionCount.Should().Be(1);
    }

    [Fact]
    public void ChatInvitations_Send_WithoutChat_DropsWhatWaits()
    {
        ChatInvitations invitations = new();
        invitations.Add(new ChatInvitation(1, 11, "Ann", SystemNoticeKind.TradeInvite, 20, (_, _, _) => { }));
        invitations.Send(null);
        PartyFixture.FakeNotices notices = new();

        invitations.Send(notices);

        notices.Offers.Should().Be(0);
    }
}
