// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Abstractions.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Chat input commands (ADR-058).</summary>
public sealed class ChatCommandTests
{
    [Theory]
    [InlineData("/w Bob hello there", ChatCommandKind.Send, ChatChannel.Whisper, "Bob", "hello there")]
    [InlineData("/W Bob", ChatCommandKind.SwitchChannel, ChatChannel.Whisper, "Bob", "")]
    [InlineData("/n hi", ChatCommandKind.Send, ChatChannel.Nearby, "", "hi")]
    [InlineData("/world", ChatCommandKind.SwitchChannel, ChatChannel.World, "", "")]
    [InlineData("/world gg all", ChatCommandKind.Send, ChatChannel.World, "", "gg all")]
    [InlineData("/g lfg", ChatCommandKind.Send, ChatChannel.Guild, "", "lfg")]
    [InlineData("/block Spammer", ChatCommandKind.Block, ChatChannel.Nearby, "Spammer", "")]
    [InlineData("/unblock Spammer", ChatCommandKind.Unblock, ChatChannel.Nearby, "Spammer", "")]
    [InlineData("/w", ChatCommandKind.Invalid, ChatChannel.Whisper, "", "")]
    [InlineData("/dance", ChatCommandKind.ServerCommand, ChatChannel.Nearby, "", "/dance")]
    [InlineData("/tp 10 20", ChatCommandKind.ServerCommand, ChatChannel.Nearby, "", "/tp 10 20")]
    [InlineData("/zone sanctuary", ChatCommandKind.ServerCommand, ChatChannel.Nearby, "", "/zone sanctuary")]
    [InlineData("  xin chào  ", ChatCommandKind.Send, ChatChannel.Nearby, "", "xin chào")]
    [InlineData("   ", ChatCommandKind.None, ChatChannel.None, "", "")]
    [InlineData("/friend Bob", ChatCommandKind.Friend, ChatChannel.Nearby, "Bob", "")]
    [InlineData("/unfriend Bob", ChatCommandKind.Unfriend, ChatChannel.Nearby, "Bob", "")]
    [InlineData("/ginvite Cid", ChatCommandKind.GuildInvite, ChatChannel.Nearby, "Cid", "")]
    [InlineData("/gcreate Rồng Lửa RL", ChatCommandKind.GuildCreate, ChatChannel.Nearby, "Rồng Lửa", "RL")]
    [InlineData("/gcreate Knights", ChatCommandKind.Invalid, ChatChannel.Nearby, "", "")]
    [InlineData("/gleave", ChatCommandKind.GuildLeave, ChatChannel.Nearby, "", "")]
    [InlineData("/friend", ChatCommandKind.Invalid, ChatChannel.Nearby, "", "")]
    public void Parse_TypedLine_GivesTheCommand(string input, ChatCommandKind kind, ChatChannel channel, string target, string text)
    {
        ChatCommand command = ChatCommand.Parse(input, ChatChannel.Nearby, whisperTarget: null);

        command.Kind.Should().Be(kind);
        command.Channel.Should().Be(channel);
        (command.TargetName ?? string.Empty).Should().Be(target);
        (command.Text ?? string.Empty).Should().Be(text);
    }

    [Fact]
    public void Parse_PlainTextOnTheWhisperChannel_GoesToTheStickyTarget()
    {
        ChatCommand command = ChatCommand.Parse("still there?", ChatChannel.Whisper, "Bob");

        command.Should().Be(new ChatCommand(ChatCommandKind.Send, ChatChannel.Whisper, "Bob", "still there?"));
        ChatCommand.Parse("anyone?", ChatChannel.Whisper, string.Empty).Kind.Should().Be(ChatCommandKind.Invalid);
    }
}
