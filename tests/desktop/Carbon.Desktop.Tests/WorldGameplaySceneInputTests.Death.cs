// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The death screen and what must be seen and heard around it.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeathScreen_TakesOnlyAPressThatBeginsHalfASecondAfterItCame(bool enter)
    {
        _session.LocalDeath.Returns(new DeathView(DeathCause.Drowning, 0));
        Vector2 respawn = Centre(DeathScreenWidget.GetRespawnButtonRect(1280, 720));

        this.Watch(0.4);
        this.Answer(enter, respawn);
        this.Watch(0.2);

        _session.DidNotReceiveWithAnyArgs().TryRequestRespawn(default);

        this.Answer(enter, respawn);

        _session.Received(1).TryRequestRespawn(RespawnMode.Sanctuary);
    }

    [Fact]
    public void DeathScreen_ThePressHeldFromBeforeItWokeDoesNotCount()
    {
        _session.LocalDeath.Returns(new DeathView(DeathCause.Drowning, 0));
        Vector2 respawn = Centre(DeathScreenWidget.GetRespawnButtonRect(1280, 720));

        this.Hold(respawn, wasDown: false);
        for (int frame = 0; frame < 60; frame++)
        {
            this.Hold(respawn);
            this.Draw();
        }

        _session.DidNotReceiveWithAnyArgs().TryRequestRespawn(default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeathCry_IsHeardUnderTheDeathScreenAndThePauseMenu(bool underThePauseMenu)
    {
        using NamedAudio audio = NamedAudio.Create();
        using GameAudio output = audio.Audio;
        _flow.Audio = output;
        using WorldGameplayScene scene = new(_flow);
        scene.Load(_context);
        scene.Enter(_context);
        scene.Update(_context, 1.0 / 60.0);
        if (underThePauseMenu)
        {
            scene.HudState.OpenSettings();
            scene.Update(_context, 1.0 / 60.0);
        }

        _session.LocalDeath.Returns(new DeathView(DeathCause.Drowning, 0));
        scene.Update(_context, 1.0 / 60.0);

        audio.Count("player_death").Should().Be(1);
    }

    [Fact]
    public void PauseMenu_BringsAHiddenHudBack()
    {
        this.Press(Key.F1);

        this.Press(Key.Escape);

        this.Hud.ShowSettingsModal.Should().BeTrue();
        this.Hud.IsVisible.Should().BeTrue();
    }

    [Theory]
    [InlineData(SessionLinkState.Reconnecting)]
    [InlineData(SessionLinkState.Offline)]
    [InlineData(SessionLinkState.SignedOut)]
    public void LostLink_BringsAHiddenHudBack(SessionLinkState state)
    {
        this.Press(Key.F1);

        _session.LinkState.Returns(state);
        this.Draw();

        this.Hud.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void MapKey_WithShiftHeld_OpensTheMapAndKeepsTheMinimap()
    {
        _scene.Settings.ShowMinimap = true;
        bool[] down = new bool[512];
        down[(int)Key.ShiftLeft] = true;
        down[(int)Key.M] = true;
        _keyboard = new KeyboardSnapshot(down, new bool[512]);

        this.Frame();

        this.Hud.ShowWorldMapModal.Should().BeTrue();
        _scene.Settings.ShowMinimap.Should().BeTrue();
    }

    private void Answer(bool enter, Vector2 button)
    {
        if (enter)
        {
            this.Press(Key.Enter);
        }
        else
        {
            this.Click(MouseButton.Left, button);
        }
    }

    // The HUD's frame, which the headless scene does not run: it never draws.
    private void Draw() => _scene.HudRenderer!.Update(_session, 1280, 720, 1f / 60f);

    // Frames with nothing pressed for this long, each drawn.
    private void Watch(double seconds)
    {
        for (double watched = 0.0; watched < seconds; watched += 1.0 / 60.0)
        {
            this.Frame();
            this.Draw();
        }
    }
}
