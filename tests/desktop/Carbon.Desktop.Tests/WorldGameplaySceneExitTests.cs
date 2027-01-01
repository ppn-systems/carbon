// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Menu;
using Carbon.App.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>How the world is left, and where the camera stands when it is entered.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Leaving_TheSavingNoticeShowsAfterASecondInSingleplayerOnly_ThenTheTitle(bool singleplayer)
    {
        if (singleplayer)
        {
            _flow.Entrance.Target.PlayLocally(new LocalWorldEntry("w", "World", 1UL, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "w", "w"));
        }

        TaskCompletionSource saved = new();
        _session.LogoutAsync(Arg.Any<CancellationToken>()).Returns(saved.Task);
        this.Press(Key.Escape);
        this.Click(MouseButton.Left, SettingsRects.MenuReturnToTitle(1280, 720).Center);

        _scene.Update(_context, 0.5);
        _scene.IsShowingSavingNotice.Should().BeFalse("half a second is too short to say anything");
        _scene.Update(_context, 0.75);
        _scene.IsShowingSavingNotice.Should().Be(singleplayer);

        saved.SetResult();
        await Eventually.UntilAsync(
            () => _scenes.ReceivedCalls().Any(),
            "the logout ended, so the title screen follows",
            () => _scene.Update(_context, 1.0 / 60.0));

        _scenes.Received(1).ChangeScene(Arg.Any<StartScene>(), null, 0.16f);
    }

    [Theory]
    [InlineData(0, 1.55f)]
    [InlineData(1, 1.95f)]
    [InlineData(2, 2.40f)]
    public void Entering_TakesTheZoomOfTheChosenPreset(int preset, float zoom)
    {
        PlayerFiles files = PlayerFiles.InMemory();
        files.Settings.Settings.Display.CameraZoomPreset = preset;

        this.Entered(new DesktopOptions(TestMachine.Paths(), TestMachine.Resources) { Paths = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { MapsDirectory = string.Empty } }, files).Zoom.Should().Be(zoom);
    }

    [Fact]
    public void Entering_InMacroView_KeepsTheWideViewWhateverThePreset() =>
        this.Entered(new DesktopOptions(TestMachine.Paths(), TestMachine.Resources) { Paths = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { MapsDirectory = string.Empty }, View = new() { MacroView = true } }, PlayerFiles.InMemory()).Zoom.Should().Be(0.35f);

    [Fact]
    public void Entering_WithAFocusTile_StartsTheCameraOnIt()
    {
        Camera2D camera = this.Entered(new DesktopOptions(TestMachine.Paths(), TestMachine.Resources) { Paths = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { MapsDirectory = string.Empty }, View = new() { FocusTile = (40, -12) } }, PlayerFiles.InMemory());

        float tile = new DesktopOptions(TestMachine.Paths(), TestMachine.Resources).View.TileSize;
        camera.Position.Should().Be(new System.Numerics.Vector2(40.5f * tile, -11.5f * tile));
    }

    // The camera after a scene of these options was loaded.
    private Camera2D Entered(DesktopOptions options, PlayerFiles files)
    {
        Camera2D camera = new(1280f, 720f);
        using MenuFlow flow = new MenuFlowBuilder
        {
            Session = _fake,
            Options = options,
            Camera = camera,
            Files = files,
            CompileArt = static _ => s_art.Value,
        }.Build();
        using WorldGameplayScene scene = new(flow);
        scene.Load(_context);
        return camera;
    }
}
