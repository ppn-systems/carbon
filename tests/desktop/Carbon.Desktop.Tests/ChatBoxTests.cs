// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The box of the chat over time.</summary>
public sealed class ChatBoxTests
{
    [Fact]
    public void LineAlpha_ALine_StandsForEightSecondsAfterItArrivesThenFades()
    {
        ChatBox box = new();
        box.Age(100f);
        ChatLine line = new() { Channel = ChatChannel.World, SenderName = "Ann", Text = "hi" };
        box.Arrive(line);

        box.Age(ChatBox.IdleFadeSeconds - 0.1f);
        box.LineAlpha(line).Should().Be(1f);
        box.Age(0.1f + (ChatBox.FadeSeconds / 2f));
        box.LineAlpha(line).Should().BeApproximately(0.5f, 0.01f);
        box.Age(ChatBox.FadeSeconds);
        box.LineAlpha(line).Should().Be(0f);
    }

    [Fact]
    public void LineAlpha_AnOfferStillOpen_DoesNotFade()
    {
        ChatBox box = new();
        ChatLine offer = new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.TradeInvite, NoticeId = 1U };
        box.Arrive(offer);

        box.Age(ChatBox.IdleFadeSeconds + ChatBox.FadeSeconds + 1f);

        box.LineAlpha(offer).Should().Be(1f);
        offer.IsClosed = true;
        box.LineAlpha(offer).Should().Be(0f);
    }

    [Fact]
    public void Move_ComesInAndLeavesInItsOwnTime()
    {
        ChatBox box = new();

        box.Move(ChatBox.EnterSeconds / 2f, wanted: true);
        box.Open.Should().BeApproximately(0.5f, 0.001f);
        box.Move(ChatBox.EnterSeconds, wanted: true);
        box.Open.Should().Be(1f);
        box.Move(ChatBox.LeaveSeconds, wanted: false);

        box.Open.Should().Be(0f);
    }
}
