// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Rendering.Hud.Chat;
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
    public void Step_FadesAfterIdle_AndWakesOnANewLineHoverOrTyping()
    {
        ChatPanelState state = new();

        state.Step(ChatPanelState.IdleFadeSeconds - 0.1f, hovered: false);
        state.Activity.Should().Be(1f);
        state.Step(ChatPanelState.FadeSeconds + 0.2f, hovered: false);
        state.Activity.Should().Be(0f);

        state.Add(new ChatLine { Channel = ChatChannel.World, SenderName = "Ann", Text = "hi" });
        state.Activity.Should().Be(1f);

        state.Step(60f, hovered: false);
        state.Step(0.016f, hovered: true);
        state.Activity.Should().Be(1f);

        state.Step(60f, hovered: false);
        state.BeginTyping();
        state.Step(60f, hovered: false);
        state.Activity.Should().Be(1f, "the panel stays up while typing");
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

    [Fact]
    public void IsCollapsed_EmptyLog_CollapsesUntilHoverOrTyping()
    {
        ChatPanelState state = new();
        state.Step(0.016f, hovered: false);
        state.IsCollapsed.Should().BeTrue("an empty chat shows only its tabs and the input hint");

        state.Step(0.016f, hovered: true);
        state.IsCollapsed.Should().BeFalse("hovering expands the panel");

        state.Step(0.016f, hovered: false);
        state.BeginTyping();
        state.IsCollapsed.Should().BeFalse("Enter opens the full panel");
    }

    [Fact]
    public void IsCollapsed_NewLineThenIdle_ExpandsThenCollapsesWhenFaded()
    {
        ChatPanelState state = new();
        state.Add(new ChatLine { Channel = ChatChannel.Nearby, SenderName = "Aria", Text = "hi" });
        state.Step(0.016f, hovered: false);
        state.IsCollapsed.Should().BeFalse("a new line expands the panel");

        state.Step(ChatPanelState.IdleFadeSeconds + ChatPanelState.FadeSeconds + 0.1f, hovered: false);
        state.IsCollapsed.Should().BeTrue("the panel collapses once it has faded idle");
    }
}
