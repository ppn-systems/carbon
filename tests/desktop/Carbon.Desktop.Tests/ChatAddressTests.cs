// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat.Messages;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where a typed line goes.</summary>
public sealed class ChatAddressTests
{
    [Theory]
    [InlineData(ChatTab.World, ChatChannel.World)]
    [InlineData(ChatTab.Guild, ChatChannel.Guild)]
    [InlineData(ChatTab.All, ChatChannel.Nearby)]
    [InlineData(ChatTab.System, ChatChannel.Nearby)]
    public void Follow_ATab_TakesItsChannelWhenItHasOne(ChatTab tab, ChatChannel channel)
    {
        ChatAddress address = new();

        address.Follow(tab, typing: false, holdsPrivateDraft: false);

        address.Channel.Should().Be(channel);
    }

    [Fact]
    public void Follow_WithAWhisperTyped_ChangesNothing()
    {
        ChatAddress address = new();
        address.WhisperTo("Ann");

        address.Follow(ChatTab.World, typing: true, holdsPrivateDraft: true);

        address.Channel.Should().Be(ChatChannel.Whisper);
    }

    [Fact]
    public void AimAtWhisper_DoesNotMoveATargetBeingTypedTo()
    {
        ChatAddress address = new();
        address.WhisperTo("Ann");
        address.NoteWhisper("Cid");

        address.AimAtWhisper(typing: true);
        address.WhisperTarget.Should().Be("Ann");
        address.AimAtWhisper(typing: false);

        address.WhisperTarget.Should().Be("Cid");
    }

    [Fact]
    public void HoldReplyTarget_KeepsWhoHadWrittenThen()
    {
        ChatAddress address = new();
        address.NoteWhisper("Ann");
        address.HoldReplyTarget();

        address.NoteWhisper("Cid");
        address.NoteWhisper(string.Empty);

        address.TypingReplyTarget.Should().Be("Ann");
        address.ReplyTarget.Should().Be("Cid");
    }
}
