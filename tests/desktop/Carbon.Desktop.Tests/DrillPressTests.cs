// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Crafting.Drilling;
using Carbon.Contracts.Items.Forge;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>How a press of the drill ends in the window (ADR-197 D9).</summary>
public sealed class DrillPressTests
{
    [Fact]
    public void ARefusedPress_StopsBoringAtOnce()
    {
        DrillPress press = new();
        press.Begin(0, default, 100, serial: 4);

        press.Step(0.01f, serial: 5, DrillSeriesView.None);

        press.IsActive.Should().BeFalse("the button is free again");
        press.Told.Should().BeNull();
    }

    [Fact]
    public void AnAnsweredPress_StrikesOnlyAfterTheBitHasBored()
    {
        DrillPress press = new();
        press.Begin(0, default, 1, serial: 4);
        DrillSeriesView answer = new(1, 0, 1, SeriesStop.Reached, 250);

        press.Step(0.01f, serial: 5, answer);
        press.IsBoring.Should().BeTrue();
        press.Step(1f, serial: 5, answer);

        press.IsStriking.Should().BeTrue();
        press.Opened.Should().BeTrue();
    }
}
