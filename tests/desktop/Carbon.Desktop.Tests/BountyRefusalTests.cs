// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Activities.Bounties.Rendering;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Networking.Activities;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The bounty board says why the server refused (ADR-077, ADR-120).</summary>
public sealed class BountyRefusalTests
{
    [Theory]
    [InlineData(OpStatus.OutOfRange, BountyRefusal.TooFar)]
    [InlineData(OpStatus.Conflict, BountyRefusal.NotPossible)]
    [InlineData(OpStatus.Forbidden, BountyRefusal.NotPossible)]
    public void OnStatus_ARefusalWithContracts_ShowsItUntilTheNextGoodAnswer(OpStatus status, BountyRefusal shown)
    {
        BountySession session = new(Outbox.Offline, new BountyClock(new ServerClock(), static () => false));

        Apply(session, status, 1);

        session.Board.Refusal.Should().Be(shown);
        session.Board.Contracts.Should().ContainSingle();

        Apply(session, OpStatus.Ok, slots: 1);

        session.Board.Refusal.Should().Be(BountyRefusal.None);
    }

    [Fact]
    public void OnStatus_ARefusalWithoutContracts_KeepsTheBoardAndSaysWhy()
    {
        BountySession session = new(Outbox.Offline, new BountyClock(new ServerClock(), static () => false));
        Apply(session, OpStatus.Ok, slots: 1);

        Apply(session, OpStatus.NotFound, slots: 0);

        session.Board.Refusal.Should().Be(BountyRefusal.NotPossible);
        session.Board.Contracts.Should().ContainSingle();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WalletFull_BeforeOrAfterTheAnswer_SaysThereIsNoRoom(bool noticeFirst)
    {
        BountySession session = new(Outbox.Offline, new BountyClock(new ServerClock(), static () => false));
        using SystemNoticeEvent notice = new() { Kind = SystemNoticeKind.WalletFull, Args = ["gold", "20"] };

        if (noticeFirst)
        {
            session.OnNotice(notice);
        }

        Apply(session, OpStatus.Conflict, slots: 1);
        if (!noticeFirst)
        {
            session.OnNotice(notice);
        }

        session.Board.Refusal.Should().Be(BountyRefusal.NoRoom);
    }

    [Theory]
    [InlineData(BountyRefusal.TooFar, "bounty.error.too_far")]
    [InlineData(BountyRefusal.NotPossible, "bounty.error.not_possible")]
    [InlineData(BountyRefusal.NoRoom, "bounty.error.no_room")]
    public void RefusalText_IsInTheLocale(BountyRefusal refusal, string key) =>
        BountyTextFormatter.RefusalText(refusal).Should().NotBeNullOrWhiteSpace().And.NotBe(key);

    [Theory]
    [InlineData("gold")]
    [InlineData("diamond")]
    public void WalletFullLine_NamesTheAmount(string currency)
    {
        ChatLine line = new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.WalletFull, Args = [currency, "12345"] };

        ChatLineFormatter.FormatNotice(line).Should().Contain("12,345").And.NotContain("chat.notice");
    }

    private static void Apply(BountySession session, OpStatus status, int slots)
    {
        using BountyBoardReply packet = new() { Status = status, DayNumber = 1, Contracts = new BountyContractWire[slots] };
        session.OnStatus(packet);
    }
}
