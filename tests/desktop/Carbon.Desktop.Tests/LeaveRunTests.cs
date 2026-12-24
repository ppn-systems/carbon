// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Hud.Settings;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Leaving a tower or rift run asks once, on the run's button and in the Esc menu.</summary>
public sealed class LeaveRunTests
{
    [Fact]
    public void Press_AsksOnce_ThenConfirms()
    {
        LeaveConfirm confirm = new();

        confirm.Press(10.0).Should().BeFalse();
        confirm.Press(10.1).Should().BeFalse("a double click is one press");
        confirm.IsAsking(11.0).Should().BeTrue();

        confirm.Press(11.0).Should().BeTrue();
        confirm.IsAsking(11.1).Should().BeFalse();
    }

    [Fact]
    public void Press_AfterTheQuestionExpired_AsksAgain()
    {
        LeaveConfirm confirm = new();
        confirm.Press(10.0).Should().BeFalse();

        confirm.Press(10.0 + LeaveConfirm.MaxSeconds + 1).Should().BeFalse();
    }

    [Fact]
    public void GameMenu_InARun_OffersLeaving()
    {
        double now = 10.0;
        SettingsModalWidget menu = new() { CanLeaveRun = true, Clock = () => now };
        Vector2 leave = LeaveButtonCentre();

        menu.HandleClick(leave, new UiSettings(), 1280, 720).Should().Be(SettingsModalAction.None);
        now = 11.0;

        menu.HandleClick(leave, new UiSettings(), 1280, 720).Should().Be(SettingsModalAction.LeaveRun);
    }

    [Fact]
    public void GameMenu_OutsideARun_KeepsModsInThatPlace()
    {
        SettingsModalWidget menu = new();

        menu.HandleClick(LeaveButtonCentre(), new UiSettings(), 1280, 720);

        menu.CurrentPage.Should().Be(SettingsPage.Mods);
    }

    private static Vector2 LeaveButtonCentre()
    {
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720);
        RectangleF rect = SettingsModalLayout.GetMenuLeaveRunRect(ox, oy);
        return new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
    }
}
