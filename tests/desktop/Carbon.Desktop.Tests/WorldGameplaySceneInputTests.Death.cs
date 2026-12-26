// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Menu;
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
    // The confirm key waits for the window to stand; a click only for the window to show.
    [Theory]
    [InlineData(false, 0.7)]
    [InlineData(true, 1.0)]
    public void DeathScreen_TakesNoPressBeforeItsMoment(bool enter, double early)
    {
        _session.Death.View.Returns(new DeathView(DeathCause.Drowning, 0));
        Vector2 respawn = Centre(DeathWindowLayout.Respawn(1280, 720));

        this.Watch(early);
        this.Answer(enter, respawn);
        this.Watch(0.3);

        _session.Death.DidNotReceiveWithAnyArgs().TryRequestRespawn(default);

        this.Answer(enter, respawn);

        _session.Death.Received(1).TryRequestRespawn(RespawnMode.Sanctuary);
    }

    [Fact]
    public void DeathScreen_TakesAClickOnTheWindowFromItsFirstFrame()
    {
        _session.Death.View.Returns(new DeathView(DeathCause.Drowning, 0));
        Vector2 respawn = Centre(DeathWindowLayout.Respawn(1280, 720));

        this.Watch(DeathMotion.FallSeconds + 0.05);
        this.Answer(enter: false, respawn);

        _session.Death.Received(1).TryRequestRespawn(RespawnMode.Sanctuary);
    }

    [Fact]
    public void DeathScreen_ThePressHeldFromBeforeItWokeDoesNotCount()
    {
        _session.Death.View.Returns(new DeathView(DeathCause.Drowning, 0));
        Vector2 respawn = Centre(DeathWindowLayout.Respawn(1280, 720));

        this.Hold(respawn, wasDown: false);
        for (int frame = 0; frame < 60; frame++)
        {
            this.Hold(respawn);
            this.Draw();
        }

        _session.Death.DidNotReceiveWithAnyArgs().TryRequestRespawn(default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeathCry_IsHeardUnderTheDeathScreenAndThePauseMenu(bool underThePauseMenu)
    {
        using NamedAudio audio = NamedAudio.Create();
        using GameAudio output = audio.Audio;
        using MenuFlow flow = this.BuildFlow(output);
        _session.Progression.Returns(new SyncedProgressionConfig());
        using WorldGameplayScene scene = new(flow);
        scene.Load(_context);
        scene.Enter(_context);
        scene.Update(_context, 1.0 / 60.0);
        if (underThePauseMenu)
        {
            scene.HudRenderer!.OpenSettings();
            scene.Update(_context, 1.0 / 60.0);
        }

        _session.Death.View.Returns(new DeathView(DeathCause.Drowning, 0));
        scene.Update(_context, 1.0 / 60.0);

        audio.Count("player_death").Should().Be(1);
    }

    [Fact]
    public void PauseMenu_BringsAHiddenHudBack()
    {
        this.Press(Key.F1);

        this.Press(Key.Escape);

        _scene.HudRenderer!.SettingsWindow.IsOpen.Should().BeTrue();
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
        _session.IsReady.Returns(false);
        _scene.HudRenderer!.Stepper.Update(_session, 1280, 720, 1f / 60f);

        this.Hud.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void MapKey_WithShiftHeld_OpensTheMapAndKeepsTheMinimap()
    {
        _scene.Settings.Display.ShowMinimap = true;
        bool[] down = new bool[512];
        down[(int)Key.ShiftLeft] = true;
        down[(int)Key.M] = true;
        _keyboard = new KeyboardSnapshot(down, new bool[512]);

        this.Frame();

        _scene.HudRenderer!.WorldMapWindow.IsOpen.Should().BeTrue();
        _scene.Settings.Display.ShowMinimap.Should().BeTrue();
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

    // The death screen's clock, which runs with the HUD's frame: the headless scene never draws one.
    private void Draw() =>
        _scene.HudRenderer!.Elements.DeathScreen.Step(new HudStep(_session, 1f / 60f, 1280, BackgroundMouse: null, Feedback: null, AimedWorldPos: null));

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
