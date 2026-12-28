// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Scenes.Heroes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy.Rules;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The choosing of a hero in an own world (ADR-204 D2): what the page shows, and what its keys ask of the world.</summary>
[Collection(GameTextGroup.Name)]
public sealed class HeroChoiceSceneTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-heroes-{Guid.NewGuid():N}");
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly List<IScene> _changes = [];
    private readonly List<CharacterRosterEntry> _roster = [];
    private readonly FileLocalWorldStore _worlds;
    private readonly SceneContext _context;
    private readonly MenuFlow _flow;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);

    public HeroChoiceSceneTests()
    {
        _ = GameText.Initialize("en");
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
        _session.Progression.Returns(new SyncedProgressionConfig());
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([.. _roster]));
        _session.EnterWorldAsync(Arg.Any<Guid>(), Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult((true, "entered")));
        _flow = new MenuFlowBuilder { Session = _session, Worlds = _worlds }.Build();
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
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task EnteringWithSeveralHeroes_AsksWhichOne()
    {
        this.Heroes("kestrel", "mira");

        WorldEntryOutcome outcome = await _flow.Hero.EnterAsync("kestrel", CancellationToken.None).ConfigureAwait(true);

        outcome.MustChoose.Should().BeTrue();
        await _session.DidNotReceiveWithAnyArgs()
            .EnterWorldAsync(Guid.Empty, null, CancellationToken.None).ConfigureAwait(true);
    }

    [Fact]
    public async Task ThePage_EntersAsTheHeroWalkedTo_AndKeepsItsLook()
    {
        this.Heroes("kestrel", "mira", "thorne");
        using HeroChoiceScene scene = this.Shown();

        this.Press(scene, Key.Right);
        this.Press(scene, Key.Enter);
        scene.Update(_context, 0.016);

        scene.Page.Cards.Count.Should().Be(3);
        await _session.Received(1).EnterWorldAsync(_roster[1].CharacterId, null, Arg.Any<CancellationToken>()).ConfigureAwait(true);
        _changes.Should().ContainSingle().Which.Should().BeOfType<WorldGameplayScene>();
    }

    [Theory]
    [InlineData(1, false, true)]
    [InlineData(Household.MaxHeroes - 1, false, true)]
    [InlineData(Household.MaxHeroes, false, false)]
    [InlineData(1, true, false)]
    public void AnotherHero_IsOfferedUpToTheLimit_AndNeverInAWorldOfOneLife(int heroes, bool oneLife, bool offered)
    {
        this.Heroes([.. Names(heroes)]);
        _flow.Target.PlayLocally(_worlds.Create(
            "home", 1, rules: oneLife ? new WorldRules { Difficulty = Difficulty.OneLife } : null));
        using HeroChoiceScene scene = this.Shown();

        scene.Page.Choice.MayMakeAnother.Should().Be(offered);
    }

    [Fact]
    public async Task AHeroAskedFor_IsMadeAndEnteredAtOnce()
    {
        CharacterLook look = TestRaces.Synced().Current!.DefaultLook();
        _session.CreateCharacterAsync("mira", look, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            this.Heroes("mira");
            return Task.FromResult(new CharacterCreationOutcome(CharacterCreationStatus.Created));
        });
        using HeroChoiceScene scene = new(_flow, new NewHeroRequest("mira", look));

        scene.Enter(_context);
        scene.Update(_context, 0.016);

        await _session.Received(1).EnterWorldAsync(_roster[0].CharacterId, look, Arg.Any<CancellationToken>()).ConfigureAwait(true);
        _changes.Should().ContainSingle().Which.Should().BeOfType<WorldGameplayScene>();
    }

    [Fact]
    public void AHeroTheWorldWillNotMake_ReturnsToItsPage()
    {
        _session.CreateCharacterAsync(Arg.Any<string>(), Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new CharacterCreationOutcome(CharacterCreationStatus.NameTaken)));
        using HeroChoiceScene scene = new(_flow, new NewHeroRequest("kestrel", default));

        scene.Enter(_context);
        scene.Update(_context, 0.016);

        _changes.Should().ContainSingle().Which.Should().BeOfType<NewHeroScene>();
    }

    private static IEnumerable<string> Names(int count)
    {
        for (int i = 0; i < count; i++)
        {
            yield return $"hero{i}";
        }
    }

    private void Heroes(params string[] names)
    {
        foreach (string name in names)
        {
            _roster.Add(new CharacterRosterEntry(Guid.NewGuid(), name, 4, 1, 0f, 0f));
        }
    }

    private HeroChoiceScene Shown()
    {
        HeroChoiceScene scene = new(_flow);
        scene.Enter(_context);
        scene.Update(_context, 0.016);
        return scene;
    }

    private void Press(HeroChoiceScene scene, Key key)
    {
        bool[] down = new bool[512];
        down[(int)key] = true;
        _keyboard = new KeyboardSnapshot(down, new bool[512]);
        scene.Update(_context, 0.016);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
    }
}
