// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Ini;
using Carbon.Contracts.Common.Wire;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Discovery;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing.Servers;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The group of the worlds heard nearby on the server screen (ADR-203 D11).</summary>
[Collection("GameText")]
public sealed class ServerSelectNearbyTests : IDisposable
{
    private static readonly LanWorld s_valley = new("Valley", "192.168.1.20", 40000, 2, 8, WireProtocol.Version);
    private static readonly LanWorld s_old = new("Harbour", "192.168.1.30", 40000, 1, 8, WireProtocol.Version + 1);

    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly IServerProbe _probe = Substitute.For<IServerProbe>();
    private readonly FakeLanWorldWatch _watch = new();
    private readonly List<IScene> _changes = [];
    private readonly SceneContext _context;
    private readonly MenuFlow _flow;
    private readonly ServerSelectScene _scene;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);

    public ServerSelectNearbyTests()
    {
        _ = GameText.Initialize("en");
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]));
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(_input);
        _scenes.When(m => m.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
            .Do(call => _changes.Add(call.Arg<IScene>()));
        _context = new SceneContext(window, new Camera2D(1280f, 720f), _scenes);
        _probe.ProbeAsync(Arg.Any<GameServer>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<TimeSpan?>(null));

        IniDocument shipped = IniDocument.Parse("[server.home]\nname = Home Realm\nhost = 127.0.0.1\nport = 57207\n");
        _flow = new MenuFlowBuilder
        {
            Servers = ServerDirectory.FromIni(shipped, "127.0.0.1", 57207, userServers: null),
            Probe = _probe,
            Camera = new Camera2D(1280f, 720f),
        }.Build();
        _flow.Nearby = _watch;
        _scene = new ServerSelectScene(_flow);
        _scene.Enter(_context);
        this.Step();
    }

    private IReadOnlyList<ServerRow> Rows => _scene.Browser.Rows.All;

    public void Dispose()
    {
        foreach (IScene scene in _changes)
        {
            scene.Dispose();
        }

        _scene.Dispose();
        _flow.Dispose();
        _watch.Dispose();
        _scenes.Dispose();
    }

    [Fact]
    public void TheScreen_ListensWhileItShows_AndNoLonger()
    {
        _watch.IsListening.Should().BeTrue();

        _scene.Leave(_context);

        _watch.IsListening.Should().BeFalse();
    }

    [Fact]
    public void TheGroup_HoldsALineWhenNothingIsHeard_AndTheWorldsOtherwise()
    {
        this.Rows.Select(r => r.Kind).Should().Equal(ServerRowKind.Server, ServerRowKind.NearbyHeading, ServerRowKind.NearbyNone);

        this.Hear(s_valley, s_old);
        this.Rows.Select(r => r.Kind).Should().Equal(
            ServerRowKind.Server, ServerRowKind.NearbyHeading, ServerRowKind.NearbyWorld, ServerRowKind.NearbyWorld);
        this.Rows[2].Server!.Should().BeEquivalentTo(new { Name = "Valley", Host = "192.168.1.20", Port = (ushort)40000 });

        this.Hear();
        this.Rows.Should().HaveCount(3);
    }

    [Fact]
    public void AWorldWithoutAName_IsShownAsUnnamed()
    {
        this.Hear(s_valley with { Name = string.Empty });

        this.Rows[2].Server!.Name.Should().Be(GameText.Get("multiplayer.lan_unnamed")).And.NotContain(".");
    }

    [Fact]
    public void Down_StepsOverTheHeading_AndEnterJoinsTheWorldAtItsSendersAddress()
    {
        this.Hear(s_valley);

        this.Press(Key.Down);
        _scene.List.FocusedRow.Should().Be(2);
        this.Press(Key.Enter);

        _changes.Should().ContainSingle().Which.Should().BeOfType<ServerJoinScene>();
        _flow.Target.SelectedServer.Should().BeEquivalentTo(new { Host = "192.168.1.20", Port = (ushort)40000 });
    }

    [Fact]
    public void AWorldOfAnotherVersion_IsNotJoined_AndTheScreenSaysWhy()
    {
        this.Hear(s_old);

        this.Press(Key.Down);
        this.Press(Key.Enter);

        _changes.Should().BeEmpty();
        _scene.Status.Message.Should().Be(GameText.Get("multiplayer.lan_other_version"));
        _scene.Browser.MayJoin(_flow.Target.SelectedServer).Should().BeFalse();
    }

    [Fact]
    public void TheFocusedWorld_GoingAway_LeavesTheFocusOnARowThatCanBeChosen()
    {
        this.Hear(s_valley);
        this.Press(Key.Down);

        this.Hear();

        this.Rows[_scene.List.FocusedRow].CanChoose.Should().BeTrue();
    }

    private void Hear(params LanWorld[] worlds)
    {
        _watch.Heard = worlds;
        this.Step();
    }

    private void Step()
    {
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        _scene.Update(_context, 0.016);
    }

    private void Press(Key key)
    {
        bool[] keys = new bool[512];
        keys[(int)key] = true;
        _keyboard = new KeyboardSnapshot(keys, new bool[512]);
        _scene.Update(_context, 0.016);
        this.Step();
    }
}
