// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Tests.Fakes;

namespace Carbon.Desktop.Tests;

/// <summary>The menu backdrop moves only while a menu scene drives it.</summary>
public sealed class MenuBackdropTests
{
    [Fact]
    public void MenuSceneLeave_PausesTheSharedBackdropAndEnterResumesIt()
    {
        IInputState input = Substitute.For<IInputState>();
        input.Keyboard.Returns(new KeyboardSnapshot(new bool[512], new bool[512]));
        input.Mouse.Returns(new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]));
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(input);
        using ISceneDirector scenes = Substitute.For<ISceneDirector>();
        SceneContext context = new(window, new Camera2D(1280f, 720f), scenes);
        using MenuFlow flow = new MenuFlowBuilder
        {
            Session = QuietWorld.For<IWorldSession>(),
            Options = new DesktopOptions(),
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
        }.Build();
        using ServerJoinScene scene = new(flow);

        scene.Enter(context);
        flow.Backdrop.Races!.Races.Should().NotBeEmpty("the hero wears the saved look before any server sent its races");
        scene.Update(context, 0.5f);
        float running = flow.Backdrop.Clock.Time;
        running.Should().BeGreaterThan(0f, "the active menu scene drives the backdrop");

        scene.Leave(context);
        flow.Backdrop.Clock.IsPaused.Should().BeTrue();
        flow.Backdrop.Advance(1f);
        flow.Backdrop.Clock.Time.Should().Be(running, "nothing moves while no menu scene is active");

        scene.Enter(context);
        flow.Backdrop.Clock.IsPaused.Should().BeFalse();
    }
}
