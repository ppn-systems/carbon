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

        state.Input.Should().Be("Việt");
    }

    [Fact]
    public void AppendChar_IgnoresControlCharacters_AndStopsAtTheLimit_AndNeedsTyping()
    {
        ChatPanelState state = new();
        state.AppendChar('a').Should().BeFalse("nothing is typed until the input line is open");
        state.BeginTyping();

        state.AppendChar('\r').Should().BeFalse();
        state.AppendChar('\u0008').Should().BeFalse();
        for (int i = 0; i < ChatPanelState.MaxInputLength + 10; i++)
        {
            _ = state.AppendChar('x');
        }

        state.Input.Should().HaveLength(ChatPanelState.MaxInputLength);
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
        state.Input.Should().Be("ab");
        state.Backspace().Should().BeTrue();
        state.Input.Should().Be("a");
    }

    [Fact]
    public void LineAlpha_ALine_StandsForEightSecondsAfterItArrivesThenFades()
    {
        ChatPanelState state = new();
        state.Step(100f, hovered: false);
        ChatLine line = new() { Channel = ChatChannel.World, SenderName = "Ann", Text = "hi" };
        state.Add(line);

        state.Step(ChatPanelState.IdleFadeSeconds - 0.1f, hovered: false);
        state.LineAlpha(line).Should().Be(1f);
        state.Step(0.1f + (ChatPanelState.FadeSeconds / 2f), hovered: false);
        state.LineAlpha(line).Should().BeApproximately(0.5f, 0.01f);
        state.Step(ChatPanelState.FadeSeconds, hovered: false);
        state.LineAlpha(line).Should().Be(0f);
    }

    [Fact]
    public void LineAlpha_AnOfferStillOpen_DoesNotFade()
    {
        ChatPanelState state = new();
        ChatLine offer = new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.TradeInvite, Args = ["Ann"], NoticeId = 1U };
        state.Add(offer);

        state.Step(ChatPanelState.IdleFadeSeconds + ChatPanelState.FadeSeconds + 1f, hovered: false);

        offer.HasOpenOffer.Should().BeTrue();
        state.LineAlpha(offer).Should().Be(1f);
        state.CloseOffer(offer);
        state.LineAlpha(offer).Should().Be(0f);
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
        state.OpenMenu("Aria", default, 1UL);
        state.HasBox.Should().BeTrue("the name menu keeps it");
        state.CloseMenu();
        state.HasBox.Should().BeFalse();
    }

    [Fact]
    public void Step_TheBox_ComesInAndLeavesInItsOwnTime()
    {
        ChatPanelState state = new();
        state.BeginTyping();
        state.Step(ChatPanelState.BoxEnterSeconds / 2f, hovered: false);
        state.BoxOpen.Should().BeApproximately(0.5f, 0.001f);
        state.Step(ChatPanelState.BoxEnterSeconds, hovered: false);
        state.BoxOpen.Should().Be(1f);

        state.CancelTyping();
        state.ShowsBox.Should().BeTrue("it is still leaving");
        state.Step(ChatPanelState.BoxLeaveSeconds, hovered: false);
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
        state.InputChannel.Should().Be(ChatChannel.World);
    }
}
