// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Singleplayer.Lan;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Settings.Pages;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Graphics.Windowing.Input;
using Carbon.Primitives.Net;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The menu of a local world opening its door, and the page of the open door (ADR-203 D1, D6, D7).</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Fact]
    public void Lan_OpeningAsksFirst_AndOnlyTheYesOpensTheDoor()
    {
        this.PlayOwnWorld();
        _localWorld.TrySetLanOpen(true).Returns(true);
        this.Press(Key.Escape);
        this.Release();
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720, isOwnWorld: true);
        Vector2 open = SettingsModalLayout.GetMenuLanRect(ox, oy).Center;
        UiDialogLayout question = UiDialogLayout.For(1280, 720, hasCell: false, hasStepper: false);

        this.Click(MouseButton.Left, open);
        _localWorld.DidNotReceive().TrySetLanOpen(Arg.Any<bool>());
        this.Click(MouseButton.Left, question.Cancel.Center);
        _localWorld.DidNotReceive().TrySetLanOpen(Arg.Any<bool>());

        this.Click(MouseButton.Left, open);
        this.Click(MouseButton.Left, question.Confirm.Center);

        _localWorld.Received(1).TrySetLanOpen(true);
        _scene.HudRenderer!.SettingsWindow.Widget.CurrentPage.Should().Be(SettingsPage.Lan);
    }

    [Fact]
    public void Lan_ThePageOfAnOpenDoor_CopiesAnAddressSendsAGuestOutOnTheSecondPressAndCloses()
    {
        this.PlayOwnWorld();
        _localWorld.Lan.Returns(new LanStatus(
            LanDoorState.Open, ["binh"], [new LanAddress(AddressOrigin.LocalNetwork, "192.168.1.20")], 57210));
        _context.Window.TrySetClipboard(Arg.Any<string>()).Returns(true);
        double now = 100.0;
        _scene.HudRenderer!.SettingsWindow.Widget.Clock = () => now;
        this.Press(Key.Escape);
        this.Release();
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720, isOwnWorld: true);
        this.Click(MouseButton.Left, SettingsModalLayout.GetMenuLanRect(ox, oy).Center);
        (ox, oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Lan, 1280, 720, isOwnWorld: true);

        this.Click(MouseButton.Left, SettingsLanLayout.Copy(ox, oy, 0).Center);
        _context.Window.Received(1).TrySetClipboard("192.168.1.20:57210");

        this.Click(MouseButton.Left, SettingsLanLayout.SendOut(ox, oy, 1, 0).Center);
        _localWorld.DidNotReceive().TrySendOut(Arg.Any<string>());
        now += 1.0;
        this.Click(MouseButton.Left, SettingsLanLayout.SendOut(ox, oy, 1, 0).Center);
        _localWorld.Received(1).TrySendOut("binh");

        this.Click(MouseButton.Left, SettingsLanLayout.Close(ox, oy).Center);
        _localWorld.Received(1).TrySetLanOpen(false);
    }
}
