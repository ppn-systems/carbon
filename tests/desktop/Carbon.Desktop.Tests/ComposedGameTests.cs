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
using Carbon.App.Ui.Menu;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.App.Abstractions.Discovery;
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
        RunDiagnostics diagnostics = RunDiagnostics.None();
        IAudioBackend audio = Substitute.For<IAudioBackend>();
        using ComposedGame game = this.Game(diagnostics, audio);

        game.Load(Window(device), Substitute.For<ILocalWorld>(), Path.Combine(_folder, "audio"), Path.Combine(_folder, "mods"), static _ => true);
        game.Update(0.016);
        game.Render(0.016);

        game.CurrentScene.Should().BeOfType<StartScene>();
        diagnostics.HasDrawn.Should().BeTrue();
        device.DrawCallCount.Should().BePositive("the title is drawn with the handed window's device");

        SpriteBatch sprites = game.Sprites!;
        KnownServers servers = game.Flow!.Servers;
        servers.Nearby!.Dispose();
        ILanWorldWatch nearby = Substitute.For<ILanWorldWatch>();
        servers.Nearby = nearby;
        audio.DidNotReceive().Dispose();

        game.Dispose();

        game.CurrentScene.Should().BeNull();
        nearby.Received(1).Dispose();
        audio.Received(1).Dispose();
        Action draw = () => sprites.Begin();
        draw.Should().Throw<ObjectDisposedException>("the sprite batch is released with the game");
    }

    [Fact]
    public void Load_WithoutALocalWorld_DrawsATitleThatOffersNoSingleplayer()
    {
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        RunDiagnostics diagnostics = RunDiagnostics.None();
        using ComposedGame game = this.Game(diagnostics, Substitute.For<IAudioBackend>());

        game.Load(Window(device), localWorld: null, Path.Combine(_folder, "audio"), Path.Combine(_folder, "mods"), static _ => true);
        game.Update(0.016);
        game.Render(0.016);

        StartScene title = game.CurrentScene.Should().BeOfType<StartScene>().Subject;
        diagnostics.HasDrawn.Should().BeTrue();
        title.Focus.Should().Be(StartMenuAction.Multiplayer);
        title.ButtonBounds(StartMenuAction.Singleplayer).Should().Be(default(RectangleF));
    }

    private static IGameWindow Window(GraphicsDevice device)
    {
        IInputState input = Substitute.For<IInputState>();
        input.Keyboard.Returns(new KeyboardSnapshot(new bool[512], new bool[512]));
        input.Mouse.Returns(new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]));
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(input);
        window.Device.Returns(device);
        return window;
    }

    private ComposedGame Game(RunDiagnostics diagnostics, IAudioBackend audio)
    {
        DesktopOptions options = new(TestMachine.Paths(), TestMachine.Resources)
        {
            Paths = new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder)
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
        return new ComposedGame(
            options, ModAssetRoots.Empty, PlayerFiles.InMemory(), static () => QuietWorld.For<IWorldSession>(), diagnostics, new TitleAtOnce())
        {
            AudioOutput = _ => audio,
        };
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
