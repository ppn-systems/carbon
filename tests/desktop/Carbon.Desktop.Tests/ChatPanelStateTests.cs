// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What concerns several parts of the chat: the open line, the box and the tabs (ADR-058).</summary>
public sealed class ChatPanelStateTests
{
    [Fact]
    public void Typing_EditsTheLineOnlyWhileItIsOpen()
    {
        ChatPanelState state = new();
        state.InputLine.Insert('a').Should().BeFalse("nothing is typed until the input line is open");
        state.InputLine.Press(new EditingKeyPress(EditingKey.Backspace)).Should().BeFalse();
        state.InputLine.Replace("a");
        state.Draft.Text.Should().BeEmpty();

        state.BeginTyping();

        state.InputLine.Insert('a').Should().BeTrue();
        state.Draft.Text.Should().Be("a");
    }

    [Fact]
    public void Add_StartsTheTimeTheLineStandsOverTheWorld()
    {
        ChatPanelState state = new();
        ChatLine line = new() { Channel = ChatChannel.World, SenderName = "Ann", Text = "hi" };

        state.Add(line);

        state.Box.LineAlpha(line).Should().Be(1f);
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

        state.InputLine.Cancel();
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

        state.InputLine.Cancel();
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
