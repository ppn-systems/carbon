// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Menu;
using Carbon.App.Scenes;
using Carbon.App.Ui.Menu;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-221 D4: on a machine without a local world the app offers none.</summary>
public sealed class NoLocalWorldTests : IDisposable
{
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly ILocalWorldStore _store = Substitute.For<ILocalWorldStore>();
    private readonly List<IScene> _changes = [];
    private readonly SceneContext _context;
    private readonly MenuFlow _flow;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);

    public NoLocalWorldTests()
    {
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]));
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(_input);
        _scenes.When(m => m.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
            .Do(call => _changes.Add(call.Arg<IScene>()));
        _context = new SceneContext(window, new Camera2D(1280f, 720f), _scenes);
        _flow = new MenuFlowBuilder { Worlds = _store, OffersNoLocalWorld = true }.Build();
    }

    public void Dispose()
    {
        foreach (IScene scene in _changes)
        {
            scene.Dispose();
        }

        _flow.Dispose();
        _scenes.Dispose();
    }

    [Fact]
    public void Title_Keys_NeverReachSingleplayer()
    {
        using StartScene title = new(_flow);
        title.Enter(_context);
        List<StartMenuAction> seen = [title.Focus];

        for (int i = 0; i < 5; i++)
        {
            this.Press(Key.Down);
            title.Update(_context, 0.016);
            seen.Add(title.Focus);
        }

        seen.Should().Equal(
            StartMenuAction.Multiplayer,
            StartMenuAction.Language,
            StartMenuAction.Options,
            StartMenuAction.Quit,
            StartMenuAction.Profile,
            StartMenuAction.Multiplayer);
    }

    [Fact]
    public void Title_PointerOnMultiplayer_OpensTheServerList()
    {
        using StartScene title = new(_flow);
        title.Enter(_context);
        title.Update(_context, 0.016);
        RectangleF multiplayer = title.ButtonBounds(StartMenuAction.Multiplayer);
        bool[] down = new bool[8];
        down[(int)MouseButton.Left] = true;
        _input.Mouse.Returns(new MouseSnapshot(
            new Vector2(multiplayer.X + (multiplayer.Width * 0.5f), multiplayer.Y + (multiplayer.Height * 0.5f)),
            Vector2.Zero, Vector2.Zero, down, new bool[8]));

        title.Update(_context, 0.016);

        _changes.Should().ContainSingle().Which.Should().BeOfType<ServerSelectScene>();
    }

    [Fact]
    public void SingleplayerScreen_Entered_GoesBackToTheTitleAndReadsNoWorld()
    {
        using SingleplayerWorldScene singleplayer = new(_flow);

        singleplayer.Enter(_context);

        _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();
        _store.DidNotReceive().List();
    }

    [Fact]
    public async Task ReturnToTitle_WithNoLocalWorld_LeavesNothingUnsaved()
    {
        await _flow.Entrance.ReturnToTitleAsync();
        await _flow.Worlds.StopAsync();

        _flow.Worlds.TakeUnsavedWorld().Should().BeNull();
    }

    private void Press(Key key)
    {
        bool[] down = new bool[512];
        down[(int)key] = true;
        _keyboard = new KeyboardSnapshot(down, new bool[512]);
    }
}
