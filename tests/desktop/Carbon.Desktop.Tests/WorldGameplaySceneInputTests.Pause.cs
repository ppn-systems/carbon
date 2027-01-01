// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Lan;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>When the world scene pauses a local world, and when it lets it go on (ADR-199).</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Fact]
    public void Pause_TheMenuOfALocalWorld_PausesAndClosingItGoesOn()
    {
        this.PlayOwnWorld();

        this.Press(Key.Escape);
        this.Release();

        _localWorld.Received(1).TrySetPaused(true);
        _session.Received(1).HoldWorld(true);
        this.Hud.IsWorldHeld.Should().BeTrue();

        this.Press(Key.Escape);
        this.Release();

        _localWorld.Received(1).TrySetPaused(false);
        _session.Received(1).HoldWorld(false);
        this.Hud.IsWorldHeld.Should().BeFalse();
    }

    [Fact]
    public void Pause_AMenuThatAHiddenHudDoesNotShow_PausesNothing()
    {
        this.PlayOwnWorld();
        this.Hud.IsVisible = false;
        this.Hud.Windows.Open(_scene.HudRenderer!.SettingsWindow);

        this.Frame();

        _localWorld.DidNotReceive().TrySetPaused(true);
        this.Hud.IsWorldHeld.Should().BeFalse();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Pause_AWindowThatIsLeftOrMinimised_PausesAndComingBackGoesOn(bool focused, bool minimised)
    {
        this.PlayOwnWorld();

        _context.Window.IsFocused.Returns(focused);
        _context.Window.IsMinimized.Returns(minimised);
        this.Frame();

        this.Hud.IsWorldHeld.Should().BeTrue();

        _context.Window.IsFocused.Returns(true);
        _context.Window.IsMinimized.Returns(false);
        this.Frame();

        this.Hud.IsWorldHeld.Should().BeFalse();
        _localWorld.Received(1).TrySetPaused(false);
    }

    [Fact]
    public void Pause_WithTheSettingOff_ALeftWindowRunsOnAndTheMenuStillPauses()
    {
        this.PlayOwnWorld();
        _scene.Settings.General.PauseWhenAway = false;

        _context.Window.IsFocused.Returns(false);
        this.Frame();
        _localWorld.DidNotReceive().TrySetPaused(true);

        this.Press(Key.Escape);
        this.Release();

        _localWorld.Received(1).TrySetPaused(true);
    }

    [Fact]
    public void Pause_OnAServer_IsNeverAsked()
    {
        _context.Window.IsFocused.Returns(false);
        this.Press(Key.Escape);
        this.Release();

        _localWorld.DidNotReceive().TrySetPaused(Arg.Any<bool>());
        _session.DidNotReceive().HoldWorld(true);
        this.Hud.IsWorldHeld.Should().BeFalse();
    }

    [Fact]
    public void Pause_ASendThatFailed_IsTriedAgainAndOnlyThenHolds()
    {
        this.PlayOwnWorld();
        _localWorld.TrySetPaused(true).Returns(false, true);

        _context.Window.IsFocused.Returns(false);
        this.Frame();
        this.Hud.IsWorldHeld.Should().BeFalse("the world was not told");

        this.Frame();
        this.Frame();

        this.Hud.IsWorldHeld.Should().BeTrue();
        _localWorld.Received(2).TrySetPaused(true);
    }

    [Fact]
    public void Pause_LeavingThePausedWorld_LetsItGoAndTheNextOneStartsRunning()
    {
        this.PlayOwnWorld();
        this.Press(Key.Escape);
        this.Release();

        _scene.Leave(_context);

        _localWorld.Received(1).TrySetPaused(false);
        _session.Received(1).HoldWorld(false);
        _localWorld.ClearReceivedCalls();
        using WorldGameplayScene next = new(_flow);
        next.Load(_context);
        next.Update(_context, 1.0 / 60.0);
        next.HudState.IsWorldHeld.Should().BeFalse();
        _localWorld.DidNotReceive().TrySetPaused(Arg.Any<bool>());
    }

    [Fact]
    public void Pause_TheOptionsSwitch_TurnsTheSettingOffAndOn()
    {
        this.PlayOwnWorld();
        this.Press(Key.Escape);
        this.Release();
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720, isOwnWorld: true);
        this.Click(MouseButton.Left, SettingsModalLayout.GetMenuOptionsRect(ox, oy).Center);
        (ox, oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720, isOwnWorld: true);
        Vector2 toggle = SettingsModalLayout.GetDisplayOptionRect(ox, oy, (int)DisplayRow.PauseWhenAway).Center;

        this.Click(MouseButton.Left, toggle);
        _scene.Settings.General.PauseWhenAway.Should().BeFalse();

        this.Click(MouseButton.Left, toggle);
        _scene.Settings.General.PauseWhenAway.Should().BeTrue();
    }

    [Fact]
    public void Pause_AGameModeAskedOfAPausedWorld_IsShownAndTheNextPressAsksForTheOther()
    {
        this.PlayOwnWorld();
        this.Hud.LocalCheatsEnabled = true;
        _localWorld.TrySetGameMode(Arg.Any<GameMode>()).Returns(true);
        this.Press(Key.Escape);
        this.Release();
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720, isOwnWorld: true);
        this.Click(MouseButton.Left, SettingsModalLayout.GetMenuOptionsRect(ox, oy).Center);
        (ox, oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720, isOwnWorld: true);
        Vector2 mode = SettingsModalLayout.GetLocalGameModeButtonRect(ox, oy).Center;

        this.Click(MouseButton.Left, mode);
        this.Hud.AskedGameMode.Should().Be(GameMode.Creative);
        this.Click(MouseButton.Left, mode);

        _localWorld.Received(1).TrySetGameMode(GameMode.Creative);
        _localWorld.Received(1).TrySetGameMode(GameMode.Survival);
        this.Hud.AskedGameMode.Should().Be(GameMode.Survival);
    }

    // ADR-203 D8: an open world neither pauses nor holds the picture, for its owner alone in it too.
    [Theory]
    [InlineData(LanDoorState.Opening)]
    [InlineData(LanDoorState.Open)]
    [InlineData(LanDoorState.Closing)]
    public void Pause_AnOpenWorld_NeitherTheMenuKeyNorAShownMenuNorALeftWindowPauses(LanDoorState door)
    {
        this.PlayOwnWorld();
        _localWorld.Lan.Returns(LanStatus.Closed with { State = door });

        this.Press(Key.Escape);
        this.Release();
        _context.Window.IsFocused.Returns(false);
        this.Frame();
        _context.Window.IsMinimized.Returns(true);
        this.Frame();

        _localWorld.DidNotReceive().TrySetPaused(true);
        _session.DidNotReceive().HoldWorld(true);
        this.Hud.IsWorldHeld.Should().BeFalse();
        this.Hud.IsAlone.Should().BeFalse("parties and trade are there while others may come");

        // The door closes under the open menu: the world is the owner's alone again.
        _localWorld.Lan.Returns(LanStatus.Closed);
        this.Frame();

        _localWorld.Received(1).TrySetPaused(true);
        this.Hud.IsAlone.Should().BeTrue();
    }

    [Fact]
    public void Pause_APausedWorldThatOpens_GoesOn()
    {
        this.PlayOwnWorld();
        this.Press(Key.Escape);
        this.Release();
        this.Hud.IsWorldHeld.Should().BeTrue();

        _localWorld.Lan.Returns(LanStatus.Closed with { State = LanDoorState.Opening });
        this.Frame();

        _localWorld.Received(1).TrySetPaused(false);
        _session.Received(1).HoldWorld(false);
        this.Hud.IsWorldHeld.Should().BeFalse();
    }

    // The player's own world, in a window that has the focus, with a server that takes the pause.
    private void PlayOwnWorld()
    {
        _flow.Entrance.Target.PlayLocally(new LocalWorldEntry("w", "World", 1UL, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "w", "w"));
        _localWorld.TrySetPaused(Arg.Any<bool>()).Returns(true);
        _context.Window.IsFocused.Returns(true);
        this.Hud.IsOwnWorld = true;
    }
}
