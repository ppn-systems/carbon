// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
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
    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly List<IScene> _changes = [];
    private readonly SceneContext _context;
    private readonly MenuFlow _flow;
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

        _flow = new MenuFlowBuilder
        {
            Session = _session,
            Options = new DesktopOptions(),
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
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
        File.Delete(_settingsPath);
        File.Delete(SettingsFiles.HeroPathBeside(_settingsPath));
    }

    [Fact]
    public void The_line_under_the_name_stands_clear_of_the_look_heading()
    {
        using ProfileScene scene = new(_flow, races: TestRaces.Synced().Current);
        scene.Enter(_context);
        scene.Update(_context, 0.016);

        // The line starts 4 below the field and is 20 high; the page keeps 8 between blocks.
        (scene.Page.HeadingTop - scene.Page.NameField.Bounds.Bottom).Should().BeGreaterThanOrEqualTo(4f + 20f + 8f);
        (scene.Page.OptionBounds(0).Y - scene.Page.HeadingTop).Should().BeGreaterThanOrEqualTo(22f);
    }

    [Fact]
    public void A_swatch_picks_its_colour_and_the_arrows_still_step()
    {
        using ProfileScene scene = new(_flow, races: TestRaces.Synced().Current);
        scene.Enter(_context);
        scene.Update(_context, 0.016);

        // Row 2 shows a vector part (the hair style), which has no colour; row 3 is its tone.
        scene.Page.SwatchBounds(2, 0).Should().Be(default(RectangleF));
        scene.Page.SwatchBounds(3, 0).Width.Should().Be(14f);
        scene.Page.SwatchBounds(3, 0).X.Should().BeLessThan(scene.Page.SwatchBounds(3, 3).X);

        this.Click(CenterOf(scene.Page.SwatchBounds(3, 2)));
        scene.Update(_context, 0.016);
        this.Click(NextArrowOf(scene.Page.OptionBounds(3)));
        scene.Update(_context, 0.016);
        this.Click(CenterOf(scene.Page.SwatchBounds(4, 1)));
        scene.Update(_context, 0.016);
        this.Click(CenterOf(scene.Page.SaveButtonBounds));
        scene.Update(_context, 0.016);

        CharacterLook saved = _flow.Files.Heroes.Profile.Look;
        saved.GetOption(1).Should().Be(3, "the swatch chose the third tone and the arrow went one on");
        saved.GetOption(2).Should().Be(1);
    }

    [Fact]
    public void ProfileScene_SavePersistsNameAndSkin_AndCancelLeavesSettingsUntouched()
    {
        using ProfileScene scene = new(_flow, races: TestRaces.Synced().Current);
        scene.Enter(_context);
        scene.Update(_context, 0.016);

        // Toggle body to female (body index 1), step option row 2 (hair_style), rotate turntable, rename hero.
        this.Click(RightHalfOf(scene.Page.BodyToggleBounds));
        scene.Update(_context, 0.016);
        this.Click(NextArrowOf(scene.Page.OptionBounds(2)));
        scene.Update(_context, 0.016);
        int turnBefore = scene.Page.TurnIndex;
        this.Click(CenterOf(scene.Page.TurnRightButtonBounds));
        scene.Update(_context, 0.016);
        scene.Page.TurnIndex.Should().NotBe(turnBefore);

        scene.Page.NameField.Text = "kestrel";
        CharacterLook expectedLook = scene.Page.Look;
        expectedLook.BodyType.Should().Be(1);
        expectedLook.GetOption(0).Should().Be(1);

        // Clicking Cancel returns to StartScene without writing file.
        this.Click(CenterOf(scene.Page.CancelButtonBounds));
        scene.Update(_context, 0.016);
        _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();
        File.Exists(SettingsFiles.HeroPathBeside(_settingsPath)).Should().BeFalse("Cancel must not save profile changes");
        File.Exists(_settingsPath).Should().BeFalse("the profile screen writes no setting");

        // Re-open, apply edits again, click Save -> persists to the temp hero's file.
        _changes.Clear();
        this.ClearInput();
        using ProfileScene editAgain = new(_flow, races: TestRaces.Synced().Current);
        editAgain.Enter(_context);
        editAgain.Update(_context, 0.016);
        this.Click(RightHalfOf(editAgain.Page.BodyToggleBounds));
        editAgain.Update(_context, 0.016);
        editAgain.Page.NameField.Text = "kestrel";
        CharacterLook savedLook = editAgain.Page.Look;

        this.Click(CenterOf(editAgain.Page.SaveButtonBounds));
        editAgain.Update(_context, 0.016);
        _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();

        HeroStore reloaded = SettingsFiles.Heroes(_settingsPath);
        reloaded.Profile.Name.Should().Be("kestrel");
        reloaded.Profile.Look.Should().Be(savedLook);
    }

    [Fact]
    public void A_profile_that_cannot_be_written_keeps_the_page_open()
    {
        string heroes = SettingsFiles.HeroPathBeside(_settingsPath);
        _ = Directory.CreateDirectory(heroes);
        try
        {
            using ProfileScene scene = new(_flow, races: TestRaces.Synced().Current);
            scene.Enter(_context);
            scene.Update(_context, 0.016);
            scene.Page.NameField.Text = "kestrel";

            this.Click(CenterOf(scene.Page.SaveButtonBounds));
            scene.Update(_context, 0.016);

            _changes.Should().BeEmpty("the page stays open");
            scene.Page.NameField.FeedbackMessage.Should().Be("Your hero could not be saved on this computer.");
            _flow.Files.Heroes.Profile.Name.Should().Be("kestrel", "the hero stays in memory");
        }
        finally
        {
            Directory.Delete(heroes, recursive: true);
        }
    }

    [Fact]
    public void ProfileScene_InvalidShortName_BlocksSaveUntilCorrected()
    {
        using ProfileScene scene = new(_flow, races: TestRaces.Synced().Current);
        scene.Enter(_context);
        scene.Update(_context, 0.016);

        scene.Page.NameField.Text = "a";
        this.Click(CenterOf(scene.Page.SaveButtonBounds));
        scene.Update(_context, 0.016);

        _changes.Should().BeEmpty("names shorter than 2 characters are rejected before saving");
        scene.Page.NameField.IsFocused.Should().BeTrue();
    }

    [Fact]
    public void ProfileScene_TabReachesEveryButton_AndEnterPressesIt()
    {
        // Counted backwards from the name: the last stop is Cancel, then Save, Randomize, Turn Right and Turn Left.
        using ProfileScene cancel = this.OpenAndTabBack(1);
        this.Press(cancel, Key.Enter);
        _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();
        File.Exists(SettingsFiles.HeroPathBeside(_settingsPath)).Should().BeFalse();

        _changes.Clear();
        using ProfileScene save = this.OpenAndTabBack(2);
        save.Page.NameField.Text = "kestrel";
        this.Press(save, Key.Enter);
        _changes.Should().ContainSingle();
        SettingsFiles.Heroes(_settingsPath).Profile.Name.Should().Be("kestrel");

        using ProfileScene randomize = this.OpenAndTabBack(3);
        CharacterLook before = randomize.Page.Look;
        for (int i = 0; i < 20 && randomize.Page.Look == before; i++)
        {
            this.Press(randomize, Key.Space);
        }

        randomize.Page.Look.Should().NotBe(before);

        using ProfileScene right = this.OpenAndTabBack(4);
        int turn = right.Page.TurnIndex;
        this.Press(right, Key.Enter);
        int turnedRight = right.Page.TurnIndex;
        turnedRight.Should().NotBe(turn);

        using ProfileScene left = this.OpenAndTabBack(5);
        this.Press(left, Key.Enter);
        left.Page.TurnIndex.Should().NotBe(turn).And.NotBe(turnedRight);
    }

    [Fact]
    public void ProfileScene_ARefusedSave_PutsTheFocusOnTheName()
    {
        // The focus on Cancel, then a click on Save with a name that is too short.
        using ProfileScene scene = this.OpenAndTabBack(1);
        scene.Page.NameField.Text = "a";
        this.Click(CenterOf(scene.Page.SaveButtonBounds));
        scene.Update(_context, 0.016);
        this.ClearInput();
        _changes.Should().BeEmpty();

        scene.Page.NameField.Text = "kestrel";
        this.Press(scene, Key.Enter);

        _changes.Should().ContainSingle();
        SettingsFiles.Heroes(_settingsPath).Profile.Name.Should().Be("kestrel");
    }

    private ProfileScene OpenAndTabBack(int presses)
    {
        this.ClearInput();
        ProfileScene scene = new(_flow, races: TestRaces.Synced().Current);
        scene.Enter(_context);
        scene.Update(_context, 0.016);
        for (int i = 0; i < presses; i++)
        {
            this.Press(scene, Key.Tab, shift: true);
        }

        return scene;
    }

    private void Press(ProfileScene scene, Key key, bool shift = false)
    {
        bool[] down = new bool[512];
        down[(int)key] = true;
        down[(int)Key.ShiftLeft] = shift;
        _keyboard = new KeyboardSnapshot(down, new bool[512]);
        scene.Update(_context, 0.016);
        this.ClearInput();
    }

    [Fact]
    public async Task EnterAsync_CreatesWhenEmpty_AndSyncsLookWhenExisting()
    {
        HeroStore heroes = _flow.Files.Heroes;
        heroes.Profile.Name = "solstice";
        CharacterLook firstLook = new(1, 1, [2, 1, 0, 3]);
        heroes.Profile.Look = firstLook;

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

        bool firstOk = (await _flow.Hero.EnterAsync(_flow.Files.Heroes.Profile.Name).ConfigureAwait(true)).Succeeded;
        firstOk.Should().BeTrue();
        await _session.Received(1).CreateCharacterAsync("solstice", firstLook, Arg.Any<CancellationToken>()).ConfigureAwait(true);
        await _session.Received(1).EnterWorldAsync(heroId, firstLook, Arg.Any<CancellationToken>()).ConfigureAwait(true);

        // Next session with changed skin syncs new look to the existing character without creating a second one.
        CharacterLook updatedLook = new(1, 0, [1, 3, 2, 1]);
        heroes.Profile.Look = updatedLook;
        _session.ClearReceivedCalls();
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([new CharacterRosterEntry(heroId, "solstice", 5, 1, 0f, 0f, firstLook)]));
        _session.EnterWorldAsync(heroId, updatedLook, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult((true, "entered")));

        bool secondOk = (await _flow.Hero.EnterAsync(_flow.Files.Heroes.Profile.Name).ConfigureAwait(true)).Succeeded;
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
