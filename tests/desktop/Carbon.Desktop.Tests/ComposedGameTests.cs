// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.App;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.CaptureHooks;
using Carbon.App.Diagnostics;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Settings.Diagnostics;
using Carbon.App.Menu;
using Carbon.App.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-221 D4: the composed game runs on a window it is handed, which need not be the PC's.</summary>
public sealed class ComposedGameTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("carbon-composed-game-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Load_OnAHandedWindow_DrawsTheTitleAndCloses()
    {
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        IInputState input = Substitute.For<IInputState>();
        input.Keyboard.Returns(new KeyboardSnapshot(new bool[512], new bool[512]));
        input.Mouse.Returns(new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]));
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(input);
        window.Device.Returns(device);
        DesktopOptions options = new()
        {
            Paths = new PathOptions
            {
                AccountFile = Path.Combine(_folder, "account.ini"),
                UserServersFile = Path.Combine(_folder, "user_servers.ini"),
                WorldsDirectory = Path.Combine(_folder, "worlds"),
                ConfigCacheDirectory = Path.Combine(_folder, "config-cache"),
                ServerAssetCacheDirectory = Path.Combine(_folder, "server-packs"),
                MapsDirectory = string.Empty,
                PicturesFolder = Path.Combine(_folder, "screenshots"),
            },
        };
        RunDiagnostics diagnostics = RunDiagnostics.None();
        using ComposedGame game = new(
            options, ModAssetRoots.Empty, PlayerFiles.InMemory(), static () => QuietWorld.For<IWorldSession>(), diagnostics, new TitleAtOnce());

        game.Load(window, Substitute.For<ILocalWorld>(), Path.Combine(_folder, "audio"), Path.Combine(_folder, "mods"), static _ => true);
        game.Update(0.016);
        game.Render(0.016);

        game.CurrentScene.Should().BeOfType<StartScene>();
        diagnostics.HasDrawn.Should().BeTrue();
        device.DrawCallCount.Should().BePositive("the title is drawn with the handed window's device");

        game.Dispose();

        game.CurrentScene.Should().BeNull();
    }

    // A capture that takes no picture: it only leaves out the splash before the title.
    private sealed class TitleAtOnce : ICaptureSession
    {
        public bool SkipSplash => true;

        public DebugFacts? PinnedDebugFacts => null;

        public bool TryStartCaptureScene(MenuFlow flow, out Func<GameScene>? nextSceneFactory)
        {
            nextSceneFactory = null;
            return false;
        }

        public IMenuSceneCapture? CreateMenuCapture(string sceneName) => null;

        public IWorldSceneCapture? CreateWorldCapture(HudOverlayRenderer hud) => null;
    }
}
