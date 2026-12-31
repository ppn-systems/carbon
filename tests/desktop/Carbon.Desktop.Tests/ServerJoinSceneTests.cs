// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Nalix.Abstractions.Primitives;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

[Collection("GameText")]
public sealed partial class ServerJoinSceneTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-join-{Guid.NewGuid():N}");
    private readonly string _settingsPath;
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly List<IScene> _changes = [];
    private readonly SceneContext _context;
    private readonly FileRememberedAccountStore _accounts;
    private readonly MenuFlow _flow;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);
    private MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);

    public ServerJoinSceneTests()
    {
        _ = GameText.Initialize("en");
        _settingsPath = Path.Combine(_dir, "settings.ini");
        _accounts = new FileRememberedAccountStore(Path.Combine(_dir, "account.ini"));
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(_ => _mouse);
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(_input);
        _scenes.When(m => m.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
            .Do(call => _changes.Add(call.Arg<IScene>()));
        _context = new SceneContext(window, new Camera2D(1280f, 720f), _scenes);
        _session.Races.Returns(TestRaces.Synced());

        HeroStore initial = SettingsFiles.Heroes(_settingsPath);
        initial.Profile.Name = "kestrel";
        initial.Save(initial.Profile);

        _flow = new MenuFlowBuilder
        {
            Session = _session,
            Options = new DesktopOptions(),
            Camera = new Camera2D(1280f, 720f),
            Accounts = _accounts,
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 57207),
            Probe = Substitute.For<IServerProbe>(),
            Files = SettingsFiles.At(_settingsPath),
        }.Build();
    }

    public void Dispose()
    {
        _ = GameText.Initialize("en");
        foreach (IScene scene in _changes)
        {
            scene.Dispose();
        }

        _flow.Dispose();
        _scenes.Dispose();
        _session.DisposeAsync().AsTask().GetAwaiter().GetResult();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task MatchingRememberedToken_EntersWorldDirectlyWithoutPrompt()
    {
        byte[] tokenBytes = new byte[32];
        tokenBytes[0] = 1;
        Bytes32 token = new(tokenBytes);
        _accounts.Save(new RememberedAccount("kestrel", "127.0.0.1", 57207, token, ManualClock.DefaultStart.AddDays(7)));
        Guid heroId = Guid.NewGuid();
        _session.LoginWithTokenAsync("127.0.0.1", 57207, token, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn, Guid.NewGuid())));
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([new CharacterRosterEntry(heroId, "kestrel", 4, 1, 0f, 0f)]));
        _session.EnterWorldAsync(heroId, Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult((true, "entered")));

        using ServerJoinScene scene = new(_flow);
        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);

        _changes.Should().ContainSingle().Which.Should().BeOfType<WorldGameplayScene>();
        await _session.DidNotReceive().CheckProfileStatusAsync(Arg.Any<string>(), Arg.Any<ushort>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    [Fact]
    public async Task AvailableProfile_RegistersAndEntersWorldDirectly()
    {
        Guid heroId = Guid.NewGuid();
        int listCalls = 0;
        _session.CheckProfileStatusAsync("127.0.0.1", 57207, "kestrel", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(true, ProfileAvailability.Available)));
        _session.RegisterAsync("127.0.0.1", 57207, "kestrel", "secret123", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn, Guid.NewGuid())));
        byte[] rememberBytes = new byte[32];
        rememberBytes[0] = 9;
        _session.RequestRememberTokenAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<RememberTokenGrant?>(new RememberTokenGrant(new Bytes32(rememberBytes), ManualClock.DefaultStart.AddDays(30))));
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                listCalls++;
                return Task.FromResult<IReadOnlyList<CharacterRosterEntry>>(
                    listCalls == 1 ? [] : [new CharacterRosterEntry(heroId, "kestrel", 1, 1, 0f, 0f)]);
            });
        _session.CreateCharacterAsync("kestrel", Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new CharacterCreationOutcome(CharacterCreationStatus.Created)));
        _session.EnterWorldAsync(heroId, Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult((true, "entered")));

        using ServerJoinScene scene = new(_flow);
        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        scene.Update(_context, 0.016); // settle layout for Register mode

        scene.Mode.Should().Be(ServerJoinMode.Register);
        scene.PasswordField.Text = "secret123";
        scene.ConfirmField.Text = "secret123";
        this.Click(CenterOf(scene.PrimaryButtonBounds));
        scene.Update(_context, 0.016);
        this.ClearInput();

        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);

        _changes.Should().ContainSingle().Which.Should().BeOfType<WorldGameplayScene>();
        await _session.Received(1).RegisterAsync("127.0.0.1", 57207, "kestrel", "secret123", Arg.Any<CancellationToken>()).ConfigureAwait(true);
        await _session.Received(1).CreateCharacterAsync("kestrel", Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>()).ConfigureAwait(true);
        _accounts.LoadForServer("127.0.0.1", 57207)!.Username.Should().Be("kestrel");
    }

    [Fact]
    public async Task NameTakenOrOnline_OpensChangeName_SavesNewNameAndReProbes()
    {
        _session.CheckProfileStatusAsync("127.0.0.1", 57207, "kestrel", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(true, ProfileAvailability.Online, "already online")));
        _session.CheckProfileStatusAsync("127.0.0.1", 57207, "kestrel2", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(true, ProfileAvailability.Available)));

        using ServerJoinScene scene = new(_flow);
        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        scene.Update(_context, 0.016); // settle layout for ChangeName mode

        scene.Mode.Should().Be(ServerJoinMode.ChangeName);
        scene.Status.Message.Should().Be("already online");

        scene.NameField.Text = "kestrel2";
        this.Click(CenterOf(scene.PrimaryButtonBounds));
        scene.Update(_context, 0.016);
        this.ClearInput();

        SettingsFiles.Heroes(_settingsPath).Profile.Name.Should().Be("kestrel2");
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        scene.Mode.Should().Be(ServerJoinMode.Register);
    }

    [Fact]
    public async Task ConcurrentNameTakenOnCreate_LogsOutAndOpensChangeName()
    {
        _session.CheckProfileStatusAsync("127.0.0.1", 57207, "kestrel", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(true, ProfileAvailability.Registered)));
        _session.LoginAsync("127.0.0.1", 57207, "kestrel", "secret123", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn, Guid.NewGuid())));
        _session.RequestRememberTokenAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<RememberTokenGrant?>(null));
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([]));
        _session.CreateCharacterAsync("kestrel", Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new CharacterCreationOutcome(CharacterCreationStatus.NameTaken)));

        using ServerJoinScene scene = new(_flow);
        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        scene.Update(_context, 0.016); // settle layout for Login mode

        scene.Mode.Should().Be(ServerJoinMode.Login);
        scene.PasswordField.Text = "secret123";
        this.Click(CenterOf(scene.PrimaryButtonBounds));
        scene.Update(_context, 0.016);
        this.ClearInput();

        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);

        scene.Mode.Should().Be(ServerJoinMode.ChangeName);
        await _session.Received(1).LogoutAsync(Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    [Fact]
    public async Task UnreachableServer_ShowsErrorAndBackReturnsToServerSelect()
    {
        _session.CheckProfileStatusAsync("127.0.0.1", 57207, "kestrel", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(false, ProfileAvailability.Locked, GameText.Get("auth.server_unreachable"))));

        using ServerJoinScene scene = new(_flow);
        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        scene.Update(_context, 0.016); // settle layout for Error mode

        scene.Mode.Should().Be(ServerJoinMode.Error);
        this.Click(CenterOf(scene.BackButtonBounds));
        scene.Update(_context, 0.016);

        _changes.Should().ContainSingle().Which.Should().BeOfType<ServerSelectScene>();
    }

    private void Click(Vector2 canvasPos)
    {
        bool[] down = new bool[8];
        down[(int)MouseButton.Left] = true;
        _mouse = new MouseSnapshot(canvasPos, Vector2.Zero, Vector2.Zero, down, new bool[8]);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
    }

    private void ClearInput()
    {
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        _mouse = new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
    }

    private static Vector2 CenterOf(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
