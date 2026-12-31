// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The offers of the log and what closes them.</summary>
public sealed class ChatOffersTests
{
    [Fact]
    public void CloseAll_OfOneSender_LeavesTheOthersOpen()
    {
        ChatLog log = new();
        ChatOffers offers = new(log, new ManualClock());
        ChatLine ann = Arrive(log, offers, "Ann");
        ChatLine bo = Arrive(log, offers, "Bo");

        offers.CloseAll(SystemNoticeKind.DuelInvite, "Ann");

        ann.HasOpenOffer.Should().BeFalse();
        bo.HasOpenOffer.Should().BeTrue();
        offers.HasOpen.Should().BeTrue();
        offers.Revision.Should().Be(1);
    }

    private static ChatLine Arrive(ChatLog log, ChatOffers offers, string sender)
    {
        ChatLine line = new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.DuelInvite, Args = [sender], NoticeId = 1U };
        offers.Arrive(line);
        log.Add(line, ChatTab.All);
        return line;
    }
}
