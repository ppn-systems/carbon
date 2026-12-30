// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Chat.Messages;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The shown tab with its scrolling, and the World fee.</summary>
public sealed class ChatTabViewAndFeeTests
{
    [Fact]
    public void Show_GoesToTheNewestLine_AndScrollStaysInsideItsLimits()
    {
        ChatTabView view = new();
        view.Scroll(5);
        view.Scroll(-9);
        view.ScrollRows.Should().Be(0);
        view.Scroll(5);
        view.Limit(3);
        view.ScrollRows.Should().Be(3);

        view.Show(ChatTab.World);

        view.Tab.Should().Be(ChatTab.World);
        view.ScrollRows.Should().Be(0);
    }

    [Theory]
    [InlineData(0, 0L, false)]
    [InlineData(5, 4L, true)]
    [InlineData(5, 5L, false)]
    public void IsBeyond_ComparesTheBalanceWithTheFee(int fee, long balance, bool beyond)
    {
        ChatWorldFee world = new() { Diamonds = fee };

        world.IsBeyond(balance).Should().Be(beyond);
    }

    [Fact]
    public void Flash_RunsOut()
    {
        ChatWorldFee world = new();
        world.Flash();
        world.RefusalSeconds.Should().Be(ChatWorldFee.FlashSeconds);

        world.Step(ChatWorldFee.FlashSeconds + 1f);

        world.RefusalSeconds.Should().Be(0f);
    }
}
