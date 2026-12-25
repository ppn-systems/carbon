// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Chat input line, idle fade and tabs (ADR-058).</summary>
public sealed class ChatPanelStateTests
{
    [Fact]
    public void AppendChar_VietnameseCombiningMarks_ComposeIntoPrecomposedLetters()
    {
        ChatPanelState state = new();
        state.BeginTyping();

        foreach (char c in "Việt")
        {
            _ = state.AppendChar(c);
        }

        state.Draft.Text.Should().Be("Việt");
    }

    [Fact]
    public void AppendChar_IgnoresControlCharacters_AndStopsAtTheLimit_AndNeedsTyping()
    {
        ChatPanelState state = new();
        state.AppendChar('a').Should().BeFalse("nothing is typed until the input line is open");
        state.BeginTyping();

        state.AppendChar('\r').Should().BeFalse();
        state.AppendChar('\u0008').Should().BeFalse();
        for (int i = 0; i < ChatLimits.MaxTextLength + 10; i++)
        {
            _ = state.AppendChar('x');
        }

        state.Draft.Text.Should().HaveLength(ChatLimits.MaxTextLength);
    }

    [Fact]
    public void Backspace_RemovesAWholeLetterWithItsMarks_OrASurrogatePair()
    {
        ChatPanelState state = new();
        state.BeginTyping();
        foreach (char c in "ab😀")
        {
            _ = state.AppendChar(c);
        }

        state.Backspace().Should().BeTrue();
        state.Draft.Text.Should().Be("ab");
        state.Backspace().Should().BeTrue();
        state.Draft.Text.Should().Be("a");
    }

    [Fact]
    public void LineAlpha_ALine_StandsForEightSecondsAfterItArrivesThenFades()
    {
        ChatPanelState state = new();
        state.Step(100f, hovered: false);
        ChatLine line = new() { Channel = ChatChannel.World, SenderName = "Ann", Text = "hi" };
        state.Add(line);

        state.Step(ChatBox.IdleFadeSeconds - 0.1f, hovered: false);
        state.Box.LineAlpha(line).Should().Be(1f);
        state.Step(0.1f + (ChatBox.FadeSeconds / 2f), hovered: false);
        state.Box.LineAlpha(line).Should().BeApproximately(0.5f, 0.01f);
        state.Step(ChatBox.FadeSeconds, hovered: false);
        state.Box.LineAlpha(line).Should().Be(0f);
    }

    [Fact]
    public void LineAlpha_AnOfferStillOpen_DoesNotFade()
    {
        ChatPanelState state = new();
        ChatLine offer = new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.TradeInvite, Args = ["Ann"], NoticeId = 1U };
        state.Add(offer);

        state.Step(ChatBox.IdleFadeSeconds + ChatBox.FadeSeconds + 1f, hovered: false);

        offer.HasOpenOffer.Should().BeTrue();
        state.Box.LineAlpha(offer).Should().Be(1f);
        state.Offers.Close(offer);
        state.Box.LineAlpha(offer).Should().Be(0f);
    }

    [Fact]
    public void HasBox_OnlyWhileHoveredTypingOrInTheMenu()
    {
        ChatPanelState state = new();
        state.Add(new ChatLine { Channel = ChatChannel.Nearby, SenderName = "Aria", Text = "hi" });
        state.Step(0.016f, hovered: false);
        state.HasBox.Should().BeFalse("a new line stands over the world without a box");

        state.Step(0.016f, hovered: true);
        state.HasBox.Should().BeTrue("hovering opens it");

        state.Step(0.016f, hovered: false);
        state.BeginTyping();
        state.HasBox.Should().BeTrue("Enter opens it");

        state.CancelTyping();
        state.Menu.Open("Aria", default, 1UL);
        state.HasBox.Should().BeTrue("the name menu keeps it");
        state.Menu.Close();
        state.HasBox.Should().BeFalse();
    }

    [Fact]
    public void Step_TheBox_ComesInAndLeavesInItsOwnTime()
    {
        ChatPanelState state = new();
        state.BeginTyping();
        state.Step(ChatBox.EnterSeconds / 2f, hovered: false);
        state.Box.Open.Should().BeApproximately(0.5f, 0.001f);
        state.Step(ChatBox.EnterSeconds, hovered: false);
        state.Box.Open.Should().Be(1f);

        state.CancelTyping();
        state.ShowsBox.Should().BeTrue("it is still leaving");
        state.Step(ChatBox.LeaveSeconds, hovered: false);
        state.ShowsBox.Should().BeFalse();
    }

    [Fact]
    public void SelectTab_ClearsUnread_AndPicksTheTabsChannel()
    {
        ChatPanelState state = new();
        state.Add(new ChatLine { Channel = ChatChannel.World, SenderName = "Ann", Text = "hi" });
        state.Log.Unread(ChatTab.World).Should().Be(1);

        state.SelectTab(ChatTab.World);

        state.Log.Unread(ChatTab.World).Should().Be(0);
        state.Address.Channel.Should().Be(ChatChannel.World);
    }
}
