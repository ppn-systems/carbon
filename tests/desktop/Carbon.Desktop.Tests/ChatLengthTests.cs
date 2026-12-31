// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Desktop.Networking.Social;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A chat line is never cut behind the player's back: the input stops where the server would, and says so.</summary>
public sealed class ChatLengthTests
{
    [Theory]
    [InlineData("", ChatLimits.MaxTextLength)]
    [InlineData("/w Bob ", 7 + ChatLimits.MaxTextLength)]
    [InlineData("/world ", 7 + ChatLimits.MaxTextLength)]
    [InlineData("/home ", ChatLimits.MaxCommandLength)]
    public void Typing_StopsAtTheMessagesLimit_NotCountingWhoItIsFor(string start, int expected)
    {
        ChatPanelState state = new();
        state.BeginTyping();

        Type(state, start + new string('x', ChatLimits.MaxCommandLength + 10));

        state.Draft.Text.Should().HaveLength(expected);
    }

    [Fact]
    public void Typing_NearTheLimit_ShowsHowManyLettersAreLeft()
    {
        ChatPanelState state = new();
        state.BeginTyping();
        Type(state, new string('x', ChatLimits.MaxTextLength - ChatInputLimit.WarnWithin - 1));
        state.Draft.LettersLeft.Should().BeNull();

        Type(state, "x");

        state.Draft.LettersLeft.Should().Be(ChatInputLimit.WarnWithin);
    }

    [Fact]
    public void Submit_AMessageTooLong_IsNotSent_AndStaysInTheInput()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        IChatSession session = Substitute.For<IChatSession>();
        string long161 = new('x', ChatLimits.MaxTextLength + 1);
        state.BeginTyping();
        state.RestoreInput(long161);

        widget.Submit(session, diamonds: 100);

        session.DidNotReceiveWithAnyArgs().TrySend(default, default!, default!);
        state.Draft.Text.Should().Be(long161);
        state.InputLine.IsTyping.Should().BeTrue();
        state.InputLine.TooLongRefusals.Should().Be(1);
    }

    [Fact]
    public void TrySend_OneLetterTooMany_IsRefusedBeforeTheConnectionIsAsked()
    {
        int asked = 0;
        ChatSession session = new(new PacketOutbox(
            () =>
            {
                asked++;
                return null;
            },
            static () => true));

        bool sent = session.TrySend(ChatChannel.World, string.Empty, new string('x', ChatLimits.MaxTextLength + 1));

        sent.Should().BeFalse();
        asked.Should().Be(0);
        _ = session.TrySend(ChatChannel.World, string.Empty, new string('x', ChatLimits.MaxTextLength));
        asked.Should().Be(1);
    }

    private static void Type(ChatPanelState state, string text)
    {
        foreach (char c in text)
        {
            _ = state.InputLine.Insert(c);
        }
    }
}
