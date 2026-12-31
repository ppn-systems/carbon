// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Progression.Races;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Nalix.Abstractions.Primitives;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What entering the world with the saved hero does, as the join screen and the local world's loading screen show it,
/// and the order of leaving a sign-in and starting the next one.
/// </summary>
[Collection(GameTextGroup.Name)]
public sealed class WorldEntryScenesTests : IDisposable
{
    public enum Entry
    {
        HeroExists,
        NoHero,
        NameTaken,
        RefusedLook,
        ServerSaysNo,
        NameRefused,
    }

    private const string Refusal = "The server says no.";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-entry-{Guid.NewGuid():N}");
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly ILocalWorld _localWorld = Substitute.For<ILocalWorld>();
    private readonly List<IScene> _changes = [];
    private readonly List<string> _calls = [];
    private readonly List<CharacterRosterEntry> _roster = [];
    private readonly List<CharacterLook?> _looks = [];
    private readonly PlayerFiles _profile = SettingsFiles.With(static files =>
    {
        files.Settings.Settings.General.Language = "en";
        files.Heroes.Profile.Name = "kestrel";
    });
    private readonly Guid _heroId = Guid.NewGuid();
    private readonly SceneContext _context;
    private readonly FileRememberedAccountStore _accounts;
    private readonly FileLocalWorldStore _worlds;
    private readonly MenuFlow _flow;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);

    public WorldEntryScenesTests()
    {
        _ = GameText.Initialize("en");
        _accounts = new FileRememberedAccountStore(Path.Combine(_dir, "account.ini"));
        _worlds = new FileLocalWorldStore(Path.Combine(_dir, "worlds"));
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]));
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(_input);
        _scenes.When(m => m.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
            .Do(call => _changes.Add(call.Arg<IScene>()));
        _context = new SceneContext(window, new Camera2D(1280f, 720f), _scenes);
        _session.Races.Returns(TestRaces.Synced());
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([.. _roster]));
        _flow = new MenuFlowBuilder
        {
            Session = _session,
            Accounts = _accounts,
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 57207),
            Probe = Substitute.For<IServerProbe>(),
            Worlds = _worlds,
            LocalWorld = _localWorld,
            Files = _profile,
        }.Build();
    }

    public void Dispose()
    {
        foreach (IScene scene in _changes)
        {
            scene.Dispose();
        }

        _flow.Dispose();
        _scenes.Dispose();
        _session.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _localWorld.DisposeAsync().AsTask().GetAwaiter().GetResult();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(Entry.HeroExists)]
    [InlineData(Entry.NoHero)]
    [InlineData(Entry.NameTaken)]
    [InlineData(Entry.RefusedLook)]
    [InlineData(Entry.ServerSaysNo)]
    [InlineData(Entry.NameRefused)]
    public async Task ServerJoinScene_EnteringTheWorld_ShowsTheOutcome(Entry entry)
    {
        this.Arrange(entry);
        this.RememberKestrel();
        using ServerJoinScene scene = new(_flow);

        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);

        if (Succeeds(entry))
        {
            _changes.Should().ContainSingle().Which.Should().BeOfType<WorldGameplayScene>();
        }
        else
        {
            scene.Mode.Should().Be(entry == Entry.NameTaken ? ServerJoinMode.ChangeName : ServerJoinMode.Error);
            scene.Status.Message.Should().Be(entry == Entry.NameTaken
                ? GameText.Format("server_join.error.name_taken", new TextArg("name", "kestrel"))
                : WordsOf(entry));
        }

        this.AssertWhatWasAsked(entry);
        await _session.Received(Succeeds(entry) ? 0 : 1).LogoutAsync(Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(Entry.HeroExists)]
    [InlineData(Entry.NoHero)]
    [InlineData(Entry.NameTaken)]
    [InlineData(Entry.RefusedLook)]
    [InlineData(Entry.ServerSaysNo)]
    [InlineData(Entry.NameRefused)]
    public async Task WorldLoadingScene_EnteringTheWorld_ShowsTheOutcome(Entry entry)
    {
        this.Arrange(entry);
        LocalWorldEntry world = this.LocalWorldThatStarts();
        using WorldLoadingScene loading = new(_flow, world);

        loading.Enter(_context);
        await Eventually.CompletesAsync(loading.LaunchTask, "the loading screen ends its work").ConfigureAwait(true);
        loading.Update(_context, 0.016);

        loading.HasFailed.Should().Be(!Succeeds(entry));
        loading.ErrorMessage.Should().Be(WordsOf(entry));
        this.AssertWhatWasAsked(entry);
        await _localWorld.Received(Succeeds(entry) ? 0 : 1).StopAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task Leaving_WhileTheWorldIsEntered_EndsBeforeTheNextSignInBegins()
    {
        TaskCompletionSource<(bool, string)> entering = new(TaskCreationOptions.RunContinuationsAsynchronously);
        this.Arrange(Entry.HeroExists);
        this.RememberKestrel();
        _session.EnterWorldAsync(_heroId, Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>()).Returns(entering.Task);
        _session.LogoutAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _calls.Add("sign out");
            return Task.CompletedTask;
        });
        using ServerJoinScene first = new(_flow);
        first.Enter(_context);
        await first.PendingTask.ConfigureAwait(true);
        first.Update(_context, 0.016);
        bool[] escape = new bool[512];
        escape[(int)Key.Escape] = true;
        _keyboard = new KeyboardSnapshot(escape, new bool[512]);
        first.Update(_context, 0.016);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);

        using ServerJoinScene second = new(_flow);
        second.Enter(_context);
        second.Update(_context, 0.016);
        _calls.Should().Equal("sign in");

        entering.SetResult((true, "entered"));
        await second.PendingTask.ConfigureAwait(true);
        second.Update(_context, 0.016);

        _calls.Should().Equal("sign in", "sign out", "sign in");
    }

    private static bool Succeeds(Entry entry) => entry is Entry.HeroExists or Entry.NoHero or Entry.RefusedLook;

    // The words of a refusal as the loading screen shows them.
    private static string WordsOf(Entry entry)
    {
        if (entry == Entry.NameTaken)
        {
            return GameText.Get("auth.name_taken");
        }

        if (entry == Entry.NameRefused)
        {
            return GameText.Get("auth.invalid_name");
        }

        return entry == Entry.ServerSaysNo ? Refusal : string.Empty;
    }

    private void Arrange(Entry entry)
    {
        CharacterRosterEntry hero = new(_heroId, "kestrel", 4, 1, 0f, 0f);
        if (entry is Entry.HeroExists or Entry.RefusedLook or Entry.ServerSaysNo)
        {
            _roster.Add(hero);
        }

        if (entry == Entry.RefusedLook)
        {
            _profile.Heroes.Profile.Look = new CharacterLook(250, 9, [200, 200, 200, 200]);
        }

        _session.CreateCharacterAsync(Arg.Any<string>(), Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _roster.Add(hero);
            CharacterCreationStatus status = CharacterCreationStatus.Created;
            if (entry is Entry.NameTaken or Entry.NameRefused)
            {
                status = entry == Entry.NameTaken ? CharacterCreationStatus.NameTaken : CharacterCreationStatus.InvalidName;
            }

            return Task.FromResult(new CharacterCreationOutcome(status));
        });
        _session.EnterWorldAsync(_heroId, Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            _looks.Add(call.Arg<CharacterLook?>());
            return Task.FromResult(entry == Entry.ServerSaysNo ? (false, Refusal) : (true, "entered"));
        });
        _session.LoginWithTokenAsync(Arg.Any<string>(), Arg.Any<ushort>(), Arg.Any<Bytes32>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _calls.Add("sign in");
            return Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn, Guid.NewGuid()));
        });
    }

    private void AssertWhatWasAsked(Entry entry)
    {
        _session.Received(entry is Entry.NoHero or Entry.NameTaken or Entry.NameRefused ? 1 : 0)
            .CreateCharacterAsync("kestrel", Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>());
        if (entry is Entry.NameTaken or Entry.NameRefused)
        {
            _looks.Should().BeEmpty();
            return;
        }

        CharacterLook look = _looks.Should().ContainSingle().Which!.Value;
        TestRaces.Synced().Current!.Check(in look).Should().Be(CharacterLookStatus.Valid);
    }

    private void RememberKestrel()
    {
        byte[] bytes = new byte[32];
        bytes[0] = 1;
        _accounts.Save(new RememberedAccount("kestrel", "127.0.0.1", 57207, new Bytes32(bytes), ManualClock.DefaultStart.AddDays(7)));
    }

    private LocalWorldEntry LocalWorldThatStarts()
    {
        LocalWorldEntry world = _worlds.Create("Realm", 7UL);
        _localWorld.StartAsync(world, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new LocalWorldEndpoint("127.0.0.1", 59001, 59002, "local", "SECRET")));
        _session.LoginAsync("127.0.0.1", 59001, "local", "SECRET", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn)));
        return world;
    }
}
