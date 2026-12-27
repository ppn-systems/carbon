// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Abstractions.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Chat scrollback ring buffer and unread counts (ADR-058).</summary>
public sealed class ChatLogTests
{
    [Fact]
    public void Add_PastCapacity_DropsTheOldest_AndKeepsOrder()
    {
        ChatLog log = new(capacity: 3);
        for (int i = 0; i < 5; i++)
        {
            log.Add(new ChatLine { Channel = ChatChannel.World, Text = i.ToString(System.Globalization.CultureInfo.InvariantCulture) }, ChatTab.All);
        }

        log.Count.Should().Be(3);
        log.Version.Should().Be(5);
        new[] { log[0].Text, log[1].Text, log[2].Text }.Should().Equal("2", "3", "4");
    }

    [Fact]
    public void Add_CountsUnreadOnTheLinesTabs_ExceptTheOneOnScreen()
    {
        ChatLog log = new();

        log.Add(new ChatLine { Channel = ChatChannel.World }, ChatTab.All);
        log.Add(new ChatLine { Channel = ChatChannel.Whisper }, ChatTab.Whisper);
        log.Add(new ChatLine { Channel = ChatChannel.System }, ChatTab.All);

        log.Unread(ChatTab.World).Should().Be(1);
        log.Unread(ChatTab.Whisper).Should().Be(0, "the whisper arrived while the Whisper tab was on screen");
        log.Unread(ChatTab.System).Should().Be(1);
        log.Unread(ChatTab.All).Should().Be(0);
        log.MarkRead(ChatTab.World);
        log.Unread(ChatTab.World).Should().Be(0);
    }
}
