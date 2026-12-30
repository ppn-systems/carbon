// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Chat.Messages;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A player reading older lines keeps their place while new ones arrive, also once the log is full.</summary>
public sealed class ChatScrollTests
{
    [Fact]
    public void FullLog_ANewLine_LeavesTheReadersRowsWhereTheyAre()
    {
        ChatPanelState state = new();
        ChatLogPainter painter = new(state);
        for (int i = 0; i < ChatLog.DefaultCapacity; i++)
        {
            state.Add(Line($"line {i}"));
        }

        painter.EnsureRows(Measure, 1000f);
        state.View.Scroll(3);
        state.Add(Line("newest"));

        painter.EnsureRows(Measure, 1000f);

        state.View.ScrollRows.Should().Be(4);
    }

    private static ChatLine Line(string text) => new() { Channel = ChatChannel.World, SenderName = "Ann", Text = text };

    private static float Measure(ReadOnlySpan<char> text) => text.Length * 7f;
}
