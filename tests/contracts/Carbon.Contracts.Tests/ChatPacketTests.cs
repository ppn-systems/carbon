// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Chat.C2S;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.C2S;
using Carbon.Contracts.Social.Notices.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of chat and system notices (ADR-058).</summary>
public sealed class ChatPacketTests
{
    [Fact]
    public void ChatSend_RoundTrip_KeepsChannelTargetAndVietnameseText()
    {
        using ChatSend send = new() { Channel = ChatChannel.Whisper, TargetName = "Bob", Text = "Xin chào, bạn khỏe không? 😀" };
        using ChatSend copy = ChatSend.Deserialize(send.Serialize());

        Assert.Equal(ChatChannel.Whisper, copy.Channel);
        Assert.Equal("Bob", copy.TargetName);
        Assert.Equal("Xin chào, bạn khỏe không? 😀", copy.Text);
    }

    [Fact]
    public void ChatBlockAndNoticeAnswer_RoundTrip_KeepEveryField()
    {
        using ChatBlockRequest block = new() { TargetName = "Ann", Block = true };
        using ChatBlockRequest blockCopy = ChatBlockRequest.Deserialize(block.Serialize());
        Assert.Equal("Ann", blockCopy.TargetName);
        Assert.True(blockCopy.Block);

        using SystemNoticeAnswer answer = new() { NoticeId = 4_000_000_001U, Accept = true };
        using SystemNoticeAnswer answerCopy = SystemNoticeAnswer.Deserialize(answer.Serialize());
        Assert.Equal(4_000_000_001U, answerCopy.NoticeId);
        Assert.True(answerCopy.Accept);
    }

    [Fact]
    public void ChatMessage_RoundTrip_KeepsEveryField()
    {
        using ChatMessage message = new()
        {
            Channel = ChatChannel.Nearby,
            SenderId = 9_000_000_123UL,
            SenderName = "Ann",
            Text = new string('x', ChatLimits.MaxTextLength),
            ServerTick = 123_456UL,
            IsOutgoing = true,
        };
        using ChatMessage copy = ChatMessage.Deserialize(message.Serialize());

        Assert.Equal(ChatChannel.Nearby, copy.Channel);
        Assert.Equal(9_000_000_123UL, copy.SenderId);
        Assert.Equal("Ann", copy.SenderName);
        Assert.Equal(ChatLimits.MaxTextLength, copy.Text.Length);
        Assert.Equal(123_456UL, copy.ServerTick);
        Assert.True(copy.IsOutgoing);
    }

    [Fact]
    public void SystemNotice_RoundTrip_KeepsKindArgsAndOfferId()
    {
        using SystemNotice notice = new() { Kind = SystemNoticeKind.GuildInvite, Args = ["Ann", "Đêm Trắng"], NoticeId = 7U, ServerTick = 99UL };
        using SystemNotice copy = SystemNotice.Deserialize(notice.Serialize());

        Assert.Equal(SystemNoticeKind.GuildInvite, copy.Kind);
        Assert.Equal(["Ann", "Đêm Trắng"], copy.Args);
        Assert.Equal(7U, copy.NoticeId);
        Assert.Equal(99UL, copy.ServerTick);
    }

    [Fact]
    public void ChatSettings_RoundTrip_KeepsTheWorldFee()
    {
        using ChatSettings settings = new() { WorldFeeDiamonds = 3 };
        using ChatSettings copy = ChatSettings.Deserialize(settings.Serialize());

        Assert.Equal((ushort)3, copy.WorldFeeDiamonds);
    }

    [Fact]
    public void WireProtocol_Version_IsAtLeastOne() => Assert.True(WireProtocol.Version >= 1); // ADR-073: v1 baseline
}
