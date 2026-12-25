// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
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

[Collection("GameText")]
public sealed class ProfileSceneTests : IDisposable
{
    private readonly string _settingsPath = Path.Combine(Path.GetTempPath(), $"carbon-profile-{Guid.NewGuid():N}.ini");
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly IWorldSession _session = Substitute.For<IWorldSession>();
    private readonly List<IScene> _changes = [];
    private readonly SceneContext _context;
    private readonly MenuFlow _flow;
    private readonly UiSettings _settings;
    private readonly List<Action<char>> _charHandlers = [];
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);
    private MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);

    public ProfileSceneTests()
    {
        _ = GameText.Initialize("en");
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(_ => _mouse);
        _input.When(i => i.CharacterReceived += Arg.Any<Action<char>>())
            .Do(call => _charHandlers.Add(call.Arg<Action<char>>()));
        _input.When(i => i.CharacterReceived -= Arg.Any<Action<char>>())
            .Do(call => _charHandlers.Remove(call.Arg<Action<char>>()));

        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(_input);
        _scenes.When(m => m.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
            .Do(call => _changes.Add(call.Arg<IScene>()));
        _context = new SceneContext(window, new Camera2D(1280f, 720f), _scenes);
        _session.Races.Returns(TestRaces.Synced());

        _settings = UiSettings.LoadOrDefault(_settingsPath);
        _flow = new MenuFlowBuilder
        {
            Session = _session,
            Options = new DesktopOptions(),
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
            Probe = Substitute.For<IServerProbe>(),
            LoadProfileSettings = () => UiSettings.LoadOrDefault(_settingsPath),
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
        if (File.Exists(_settingsPath))
        {
            File.Delete(_settingsPath);
        }
    }

    [Fact]
    public void ProfileScene_SavePersistsNameAndSkin_AndCancelLeavesSettingsUntouched()
    {
        using ProfileScene scene = new(_flow, settings: _settings, races: TestRaces.Synced().Current);
        scene.Enter(_context);
        scene.Update(_context, 0.016);

        // Toggle body to female (body index 1), step option row 2 (hair_style), rotate turntable, rename hero.
        this.Click(RightHalfOf(scene.BodyToggleBounds));
        scene.Update(_context, 0.016);
        this.Click(NextArrowOf(scene.OptionBounds(2)));
        scene.Update(_context, 0.016);
        int turnBefore = scene.TurnIndex;
        this.Click(CenterOf(scene.TurnRightButtonBounds));
        scene.Update(_context, 0.016);
        scene.TurnIndex.Should().NotBe(turnBefore);

        scene.NameField.Text = "kestrel";
        CharacterLook expectedLook = scene.Look;
        expectedLook.BodyType.Should().Be(1);
        expectedLook.GetOption(0).Should().Be(1);

        // Clicking Cancel returns to StartScene without writing file.
        this.Click(CenterOf(scene.CancelButtonBounds));
        scene.Update(_context, 0.016);
        _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();
        File.Exists(_settingsPath).Should().BeFalse("Cancel must not save profile changes");

        // Re-open, apply edits again, click Save -> persists to temp settings.ini.
        _changes.Clear();
        this.ClearInput();
        using ProfileScene editAgain = new(_flow, settings: _settings, races: TestRaces.Synced().Current);
        editAgain.Enter(_context);
        editAgain.Update(_context, 0.016);
        this.Click(RightHalfOf(editAgain.BodyToggleBounds));
        editAgain.Update(_context, 0.016);
        editAgain.NameField.Text = "kestrel";
        CharacterLook savedLook = editAgain.Look;

        this.Click(CenterOf(editAgain.SaveButtonBounds));
        editAgain.Update(_context, 0.016);
        _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();

        UiSettings reloaded = UiSettings.LoadOrDefault(_settingsPath);
        reloaded.CharacterName.Should().Be("kestrel");
        reloaded.GetCharacterLook().Should().Be(savedLook);
    }

    [Fact]
    public void ProfileScene_InvalidShortName_BlocksSaveUntilCorrected()
    {
        using ProfileScene scene = new(_flow, settings: _settings, races: TestRaces.Synced().Current);
        scene.Enter(_context);
        scene.Update(_context, 0.016);

        scene.NameField.Text = "a";
        this.Click(CenterOf(scene.SaveButtonBounds));
        scene.Update(_context, 0.016);

        _changes.Should().BeEmpty("names shorter than 2 characters are rejected before saving");
        scene.NameField.IsFocused.Should().BeTrue();
    }

    [Fact]
    public async Task EnterAsync_CreatesWhenEmpty_AndSyncsLookWhenExisting()
    {
        UiSettings profile = UiSettings.LoadOrDefault(_settingsPath);
        profile.CharacterName = "solstice";
        CharacterLook firstLook = new(1, 1, [2, 1, 0, 3]);
        profile.SetCharacterLook(firstLook);
        profile.Save();

        Guid heroId = Guid.NewGuid();
        int listCalls = 0;
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                listCalls++;
                return Task.FromResult<IReadOnlyList<CharacterRosterEntry>>(
                    listCalls == 1 ? [] : [new CharacterRosterEntry(heroId, "solstice", 1, 1, 0f, 0f, firstLook)]);
            });
        _session.CreateCharacterAsync("solstice", firstLook, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new CharacterCreationOutcome(CharacterCreationStatus.Created)));
        _session.EnterWorldAsync(heroId, firstLook, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult((true, "entered")));

        bool firstOk = (await _flow.Hero.EnterAsync().ConfigureAwait(true)).Succeeded;
        firstOk.Should().BeTrue();
        await _session.Received(1).CreateCharacterAsync("solstice", firstLook, Arg.Any<CancellationToken>()).ConfigureAwait(true);
        await _session.Received(1).EnterWorldAsync(heroId, firstLook, Arg.Any<CancellationToken>()).ConfigureAwait(true);

        // Next session with changed skin syncs new look to the existing character without creating a second one.
        CharacterLook updatedLook = new(1, 0, [1, 3, 2, 1]);
        profile.SetCharacterLook(updatedLook);
        profile.Save();
        _session.ClearReceivedCalls();
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([new CharacterRosterEntry(heroId, "solstice", 5, 1, 0f, 0f, firstLook)]));
        _session.EnterWorldAsync(heroId, updatedLook, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult((true, "entered")));

        bool secondOk = (await _flow.Hero.EnterAsync().ConfigureAwait(true)).Succeeded;
        secondOk.Should().BeTrue();
        await _session.DidNotReceive().CreateCharacterAsync(Arg.Any<string>(), Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>()).ConfigureAwait(true);
        await _session.Received(1).EnterWorldAsync(heroId, updatedLook, Arg.Any<CancellationToken>()).ConfigureAwait(true);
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

    private static Vector2 RightHalfOf(RectangleF rect) => new(rect.X + (rect.Width * 0.75f), rect.Y + (rect.Height * 0.5f));

    private static Vector2 NextArrowOf(RectangleF rect) => new(rect.Right - 14f, rect.Y + (rect.Height * 0.5f));
}
