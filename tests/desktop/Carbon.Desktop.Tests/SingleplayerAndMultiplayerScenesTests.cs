// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.Repair;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;
using Carbon.Desktop.Ui.Menu;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Configuration.Ini;

namespace Carbon.Desktop.Tests;

/// <summary>
/// End-to-end behavioural tests for Title Screen, Options, Singleplayer World Browser,
/// upgraded Multiplayer Server Browser, and Singleplayer HUD gating (ADR-064).
/// </summary>
[Collection("GameText")]
public sealed partial class SingleplayerAndMultiplayerScenesTests : IDisposable, IAsyncDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-scenes-{Guid.NewGuid():N}");
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly IWorldSession _session = Substitute.For<IWorldSession>();
    private readonly ILocalWorld _localWorld = Substitute.For<ILocalWorld>();
    private readonly IServerProbe _probe = Substitute.For<IServerProbe>();
    private readonly List<IScene> _changes = [];
    private readonly SceneContext _context;
    private readonly ServerDirectory _servers;
    private readonly FileLocalWorldStore _worlds;
    private readonly MenuFlow _flow;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);
    private MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);

    public SingleplayerAndMultiplayerScenesTests()
    {
        _ = GameText.Initialize("en");
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(_ => _mouse);
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(_input);
        _scenes.When(m => m.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
            .Do(call => _changes.Add(call.Arg<IScene>()));
        _context = new SceneContext(window, new Camera2D(1280f, 720f), _scenes);
        _probe.ProbeAsync(Arg.Any<GameServer>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TimeSpan?>(TimeSpan.FromMilliseconds(25)));
        _session.Races.Returns(TestRaces.Synced());
        _session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([new CharacterRosterEntry(Guid.NewGuid(), "adventurer", 1, 1, 0f, 0f)]));
        _session.EnterWorldAsync(Arg.Any<Guid>(), Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult((true, string.Empty)));

        FileUserServerStore userStore = new(Path.Combine(_dir, "user_servers.ini"));
        IniDocument shipped = IniDocument.Parse("[server.home]\nname = Home Realm\nhost = 127.0.0.1\nport = 57207\n");
        _servers = ServerDirectory.FromIni(shipped, "127.0.0.1", 57207, userStore.Load(), userStore);
        _worlds = new FileLocalWorldStore(Path.Combine(_dir, "worlds"));

        DesktopOptions options = new()
        {
            WorldsDirectory = _worlds.RootDirectory,
            UserServersFile = Path.Combine(_dir, "user_servers.ini"),
            AccountFile = Path.Combine(_dir, "account.ini"),
        };
        _flow = new MenuFlow(
            _session,
            options,
            new Camera2D(1280f, 720f),
            new FileRememberedAccountStore(options.AccountFile),
            _servers,
            _probe,
            worlds: _worlds,
            localWorld: _localWorld,
            loadProfileSettings: static () => new UiSettings { Language = "en" });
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
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    public async ValueTask DisposeAsync()
    {
        this.Dispose();
        await _localWorld.DisposeAsync().ConfigureAwait(false);
        await _session.DisposeAsync().ConfigureAwait(false);
    }

    [Fact]
    public void StartScene_OpensSingleplayerLanguageAndOptions()
    {
        using StartScene start = new(_flow);
        start.Enter(_context);
        start.Update(_context, 0.016);

        // Singleplayer is focused first: Enter opens SingleplayerWorldScene.
        this.Press(Key.Enter);
        start.Update(_context, 0.016);
        _changes.Should().ContainSingle().Which.Should().BeOfType<SingleplayerWorldScene>();

        // Clicking globe icon opens LanguageScene; clicking Options opens MenuSettingsScene.
        _changes.Clear();
        this.ClearInput();
        this.Click(CenterOf(start.ButtonBounds(StartMenuAction.Language)));
        start.Update(_context, 0.016);
        _changes.Should().ContainSingle().Which.Should().BeOfType<LanguageScene>();

        _changes.Clear();
        this.ClearInput();
        this.Click(CenterOf(start.ButtonBounds(StartMenuAction.Options)));
        start.Update(_context, 0.016);
        _changes.Should().ContainSingle().Which.Should().BeOfType<MenuSettingsScene>();

        _changes.Clear();
        this.ClearInput();
        this.Click(CenterOf(start.ButtonBounds(StartMenuAction.Profile)));
        start.Update(_context, 0.016);
        _changes.Should().ContainSingle().Which.Should().BeOfType<ProfileScene>();
    }

    [Fact]
    public void BootSplashScene_AdvancesAndTransitionsToStartScene()
    {
        using BootSplashScene splash = new(_flow);
        splash.Enter(_context);

        splash.Update(_context, BootSplashScene.SplashSeconds * 0.5);
        splash.Progress.Should().BeApproximately(0.5f, 0.01f);
        _changes.Should().BeEmpty();

        splash.Update(_context, BootSplashScene.SplashSeconds);
        splash.Progress.Should().Be(1f);
        _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();
    }

    [Fact]
    public void LanguageScene_FiltersLocalesAndAppliesSelectionLive()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"carbon-lang-test-{Guid.NewGuid():N}.ini");
        string beforeLang = GameText.Current.Language;
        try
        {
            UiSettings settings = UiSettings.LoadOrDefault(tempPath);
            using LanguageScene language = new(_flow, settings: settings);
            language.Enter(_context);
            language.Update(_context, 0.016);

            language.FilteredLocales.Count.Should().BeGreaterThanOrEqualTo(2);
            LocaleInfo? vi = null;
            for (int i = 0; i < language.FilteredLocales.Count; i++)
            {
                if (string.Equals(language.FilteredLocales[i].Code, "vi", StringComparison.Ordinal))
                {
                    vi = language.FilteredLocales[i];
                    break;
                }
            }

            vi.Should().NotBeNull();
            language.SelectLocale(vi!);
            GameText.Current.Language.Should().Be("vi");
            language.SearchField.Placeholder.Should().Be(GameText.Get("menu.language.search_hint"));

            language.SearchField.Text = "English";
            language.Update(_context, 0.016);
            language.FilteredLocales.Should().ContainSingle().Which.Code.Should().Be("en");

            this.Click(CenterOf(language.DoneButtonBounds));
            language.Update(_context, 0.016);
            _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();
        }
        finally
        {
            _ = GameText.Current.SetLanguage(beforeLang);
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    [Fact]
    public void MenuSettingsScene_HubNavigatesSubPagesAndReturnsToHubBeforeTitle()
    {
        using MenuSettingsScene settings = new(_flow);
        settings.Enter(_context);
        settings.Update(_context, 0.016);
        settings.ActiveView.Should().Be(MenuSettingsScene.SettingsHubPage.Hub);

        this.Click(CenterOf(settings.HubButtonBounds(3)));
        settings.Update(_context, 0.016);
        settings.ActiveView.Should().Be(MenuSettingsScene.SettingsHubPage.Audio);
        settings.CurrentPage.Should().Be(SettingsPage.Audio);

        this.ClearInput();
        this.Press(Key.Escape);
        settings.Update(_context, 0.016);
        settings.ActiveView.Should().Be(MenuSettingsScene.SettingsHubPage.Hub);

        this.ClearInput();
        this.Press(Key.Escape);
        settings.Update(_context, 0.016);
        _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();
    }

    [Fact]
    public void SingleplayerWorldScene_SearchEditAndRecreateWorkCleanly()
    {
        LocalWorldEntry alpha = _worlds.Create("Alpha Realm", 1111UL);
        _ = _worlds.Create("Beta Cavern", 2222UL);

        using SingleplayerWorldScene sp = new(_flow);
        sp.Enter(_context);
        sp.Update(_context, 0.016);
        sp.Worlds.Should().HaveCount(2);

        sp.SearchField.Text = "Alpha";
        sp.Update(_context, 0.016);
        sp.Worlds.Should().ContainSingle().Which.Id.Should().Be(alpha.Id);

        sp.OpenEditMode(alpha);
        sp.IsEditMode.Should().BeTrue();
        sp.AllowCheatsChecked.Should().BeFalse();
        sp.NameField.Text = "Alpha Prime";
        sp.AllowCheatsChecked = true;
        this.PressEnter(sp);
        LocalWorldEntry edited = _worlds.List().Should().ContainSingle(w => w.Id == alpha.Id).Subject;
        edited.Name.Should().Be("Alpha Prime");
        edited.AllowCheats.Should().BeTrue();

        sp.OpenRecreateMode(edited);
        sp.IsCreateMode.Should().BeTrue();
        sp.SeedField.Text.Should().Be("1111");
        sp.AllowCheatsChecked.Should().BeTrue();
    }

    [Fact]
    public void SingleplayerWorldScene_CreateLaunchAndTwoStepDeleteWorkCleanly()
    {
        _localWorld.StartAsync(Arg.Any<LocalWorldEntry>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new LocalWorldEndpoint("127.0.0.1", 59001, 59002, "local", "SECRET")));
        _session.LoginAsync("127.0.0.1", 59001, "local", "SECRET", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn)));

        WorldSeed.Resolve("4242").Should().Be(4242UL);
        WorldSeed.Resolve("carbon-seed").Should().Be(WorldSeed.Resolve("carbon-seed"));

        using SingleplayerWorldScene sp = new(_flow);
        sp.Enter(_context);
        sp.Update(_context, 0.016);
        sp.Worlds.Should().BeEmpty();

        sp.OpenCreateMode();
        sp.Update(_context, 0.016);
        this.PressEnter(sp);
        sp.Update(_context, 0.016);

        _worlds.List().Should().ContainSingle();
        WorldLoadingScene loading = _changes.Should().ContainSingle().Which.Should().BeOfType<WorldLoadingScene>().Subject;

        _changes.Clear();
        loading.Enter(_context);
        loading.Update(_context, 0.5);
        loading.Update(_context, 0.5);

        loading.Progress.Should().Be(1f);
        _flow.IsSingleplayer.Should().BeTrue();
        _flow.ActiveLocalWorld.Should().NotBeNull();
        _changes.Should().ContainSingle().Which.Should().BeOfType<WorldGameplayScene>();

        // Re-open list, verify two-step Delete confirmation.
        _changes.Clear();
        using SingleplayerWorldScene listScene = new(_flow);
        listScene.Enter(_context);
        listScene.Update(_context, 0.016);
        listScene.Worlds.Should().ContainSingle();

        this.Click(CenterOf(listScene.DeleteButtonBounds));
        listScene.Update(_context, 0.016);
        listScene.IsConfirmingDelete.Should().BeTrue();
        _worlds.List().Should().ContainSingle("first click only asks confirmation");

        this.Click(CenterOf(listScene.ConfirmDeleteButtonBounds));
        listScene.Update(_context, 0.016);
        listScene.IsConfirmingDelete.Should().BeFalse();
        _worlds.List().Should().BeEmpty("confirm delete deletes the world");
    }

    [Fact]
    public async Task SingleplayerWorldScene_WhenHostMissing_ShowsFriendlyErrorAndClearsSingleplayerFlag()
    {
        _ = _worlds.Create("BrokenWorld", 7UL);
        _localWorld.StartAsync(Arg.Any<LocalWorldEntry>(), Arg.Any<CancellationToken>())
            .Returns<LocalWorldEndpoint>(_ => throw new FileNotFoundException("missing host"));

        using SingleplayerWorldScene sp = new(_flow);
        sp.Enter(_context);
        sp.Update(_context, 0.016);

        this.Click(CenterOf(sp.PlayButtonBounds));
        sp.Update(_context, 0.016);
        WorldLoadingScene loading = _changes.Should().ContainSingle().Which.Should().BeOfType<WorldLoadingScene>().Subject;

        _changes.Clear();
        this.ClearInput();
        loading.Enter(_context);
        await loading.LaunchTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(true);
        loading.Update(_context, 0.016);

        loading.HasFailed.Should().BeTrue();
        loading.ErrorMessage.Should().Be(GameText.Get("singleplayer.error.host_missing"));
        _flow.IsSingleplayer.Should().BeFalse();
        await _localWorld.Received(1).StopAsync().ConfigureAwait(true);

        this.Click(CenterOf(loading.BackButtonBounds));
        loading.Update(_context, 0.016);
        _changes.Should().ContainSingle().Which.Should().BeOfType<SingleplayerWorldScene>();
    }

    [Fact]
    public async Task WorldLoadingScene_AdvancesChunkColormapAcrossPhasesAndEntersWorldGameplay()
    {
        LocalWorldEntry world = _worlds.Create("ChunkWorld", 987654321UL);
        TaskCompletionSource<LocalWorldEndpoint> hostGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _localWorld.StartAsync(world, Arg.Any<CancellationToken>()).Returns(hostGate.Task);
        _session.LoginAsync("127.0.0.1", 59001, "local", "SECRET", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn)));

        using WorldLoadingScene loading = new(_flow, world);
        loading.Enter(_context);
        loading.Update(_context, 0.25);

        loading.Progress.Should().BeGreaterThan(0f).And.BeLessThan(0.5f);
        loading.ChunkGridBounds.Width.Should().Be(loading.ChunkGridBounds.Height);
        _changes.Should().BeEmpty();

        hostGate.SetResult(new LocalWorldEndpoint("127.0.0.1", 59001, 59002, "local", "SECRET"));
        await loading.LaunchTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(true);
        for (int i = 0; i < 40 && _changes.Count == 0; i++)
        {
            loading.Update(_context, 0.5);
        }

        loading.Progress.Should().Be(1f);
        _changes.Should().ContainSingle().Which.Should().BeOfType<WorldGameplayScene>();
    }

    [Fact]
    public async Task WorldLoadingScene_WhenLocalWorldTimesOut_ShowsFailureAndAllowsReturning()
    {
        LocalWorldEntry timeoutWorld = _worlds.Create("TimeoutWorld", 11UL);
        _localWorld.StartAsync(timeoutWorld, Arg.Any<CancellationToken>())
            .Returns<LocalWorldEndpoint>(_ => throw new TimeoutException("timed out"));

        using WorldLoadingScene timeoutLoading = new(_flow, timeoutWorld);
        timeoutLoading.Enter(_context);
        await timeoutLoading.LaunchTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(true);
        timeoutLoading.Update(_context, 0.016);

        timeoutLoading.HasFailed.Should().BeTrue();
        timeoutLoading.ErrorMessage.Should().Be(GameText.Get("singleplayer.error.start_failed"));
        _flow.IsSingleplayer.Should().BeFalse();
        await _localWorld.Received(1).StopAsync().ConfigureAwait(true);

        LocalWorldEntry cancelWorld = _worlds.Create("CanceledWorld", 12UL);
        _localWorld.ClearReceivedCalls();
        _localWorld.StartAsync(cancelWorld, Arg.Any<CancellationToken>())
            .Returns<LocalWorldEndpoint>(_ => throw new OperationCanceledException("internal timeout"));

        using WorldLoadingScene cancelLoading = new(_flow, cancelWorld);
        cancelLoading.Enter(_context);
        await cancelLoading.LaunchTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(true);
        cancelLoading.Update(_context, 0.016);

        cancelLoading.HasFailed.Should().BeTrue("uncancelled internal OperationCanceledException must surface failure instead of hanging");
        cancelLoading.ErrorMessage.Should().Be(GameText.Get("singleplayer.error.start_failed"));
        _flow.IsSingleplayer.Should().BeFalse();
        await _localWorld.Received(1).StopAsync().ConfigureAwait(true);
    }

    [Fact]
    public void ServerSelectScene_SupportsAddEditDeleteAndDirectConnect()
    {
        using ServerSelectScene browser = new(_flow);
        browser.Enter(_context);
        browser.Update(_context, 0.016);

        browser.EnterAddMode();
        browser.Mode.Should().Be(ServerSelectScene.BrowserMode.AddServer);
        this.SubmitServerForm(browser, "Friends", "friends.carbon.gg:57222");
        _flow.Servers.Servers.Should().HaveCount(2);
        _flow.SelectedServer.Name.Should().Be("Friends");

        browser.EnterEditMode(_flow.SelectedServer);
        this.SubmitServerForm(browser, "Friends Updated", "friends.carbon.gg:57223");
        _flow.SelectedServer.Name.Should().Be("Friends Updated");
        _flow.SelectedServer.Port.Should().Be(57223);

        browser.EnterDirectConnectMode();
        this.SubmitServerForm(browser, name: null, "198.51.100.8:58000");
        _flow.SelectedServer.Host.Should().Be("198.51.100.8");
        _flow.SelectedServer.Port.Should().Be(58000);
        _changes.Should().ContainSingle().Which.Should().BeOfType<ServerJoinScene>();
    }

    [Fact]
    public async Task MenuFlow_ReturnToTitleInSingleplayer_StopsLocalWorld()
    {
        LocalWorldEntry world = _worlds.Create("Solo", 123UL);
        _flow.IsSingleplayer = true;
        _flow.ActiveLocalWorld = world;

        await _flow.ReturnToTitleAsync().ConfigureAwait(true);

        await _session.Received(1).LogoutAsync(Arg.Any<CancellationToken>()).ConfigureAwait(true);
        await _localWorld.Received(1).StopAsync().ConfigureAwait(true);
        _flow.IsSingleplayer.Should().BeFalse();
        _flow.ActiveLocalWorld.Should().BeNull();
    }

    [Fact]
    public void GameplayHotkeyRouter_InSingleplayer_IgnoresSocialToggle()
    {
        HudUiState state = new() { IsSingleplayer = true };
        using HudOverlayRenderer hud = new(
            Substitute.For<IGraphicsDevice>(),
            Carbon.Desktop.VectorArt.VectorArtLibrary.LoadOrDefault(),
            state,
            _flow.Ui);
        InventoryInputController inv = new(_session);
        RepairInteraction repair = new(_session, state, _flow.Options, _flow.Ui);
        GameplayHotkeyRouter router = new(_session, hud, state, inv, repair, static () => { });

        DesktopInputFrame frame = new() { ToggleSocialPressed = true };
        router.RouteToggles(in frame);

        state.Social.IsOpen.Should().BeFalse("singleplayer disables the Friends & Guild panel");
    }

    [Fact]
    public void WorldLoadingScene_MergesHorizontalChunkRunsToReduceGpuQuads()
    {
        LocalWorldEntry world = _worlds.Create("ChunkPerf", 777UL);
        using WorldLoadingScene loading = new(_flow, world);

        loading.CountMergedQuads(0f).Should().Be(0);
        loading.CountMergedQuads(0.58f).Should().BeLessThan(220);
        loading.CountMergedQuads(1f).Should().Be(21, "completed 21x21 white grid merges into 1 quad per row instead of 441");
    }

    [Fact]
    public void MenuListScrollbar_And_SettingsHelpers_MaintainExpectedBoundsAndTransitions()
    {
        MenuListScrollbar.EnsureVisible(-1, 10, 5, 3).Should().Be(0);
        MenuListScrollbar.EnsureVisible(0, 10, 5, 4).Should().Be(0);
        MenuListScrollbar.EnsureVisible(7, 10, 5, 0).Should().Be(3);
        MenuListScrollbar.EnsureVisible(9, 10, 5, 99).Should().Be(5);

        MenuListScrollbar.ComputeGeometry(100f, 50f, 300f, 4, 5, 0, out RectangleF emptyTrack, out RectangleF emptyThumb);
        emptyTrack.Should().Be(default(RectangleF));
        emptyThumb.Should().Be(default(RectangleF));

        MenuListScrollbar.ComputeGeometry(100f, 50f, 300f, 10, 5, 5, out RectangleF track, out RectangleF thumb);
        track.Should().Be(new RectangleF(100f, 50f, 6f, 300f));
        thumb.Height.Should().Be(150f);
        thumb.Y.Should().BeApproximately(200f, 0.01f);

        UiSettings.NextCameraZoomPreset(0).Should().Be(1);
        UiSettings.NextCameraZoomPreset(2).Should().Be(0);
        SettingsOptionLabels.ZoomLabelKey(99).Should().Be("settings.zoom.close");
        UiSettings.NextGraphicsQuality(GraphicsQuality.High).Should().Be(GraphicsQuality.Low);
        SettingsOptionLabels.GraphicsQualityLabelKey(GraphicsQuality.Medium).Should().Be("settings.quality.medium");
    }

    [Fact]
    public async Task WorldLoadingScene_WhenCanceledDuringLogin_StopsLocalWorld()
    {
        LocalWorldEntry world = _worlds.Create("CancelLoginWorld", 555UL);
        TaskCompletionSource<bool> loginStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<AuthenticationOutcome> loginGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _localWorld.StartAsync(world, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new LocalWorldEndpoint("127.0.0.1", 59003, 59004, "local", "SECRET")));
        _session.LoginAsync("127.0.0.1", 59003, "local", "SECRET", Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                CancellationToken ct = call.Arg<CancellationToken>();
                ct.Register(() => loginGate.TrySetCanceled(ct));
                loginStarted.TrySetResult(true);
                return loginGate.Task;
            });

        using WorldLoadingScene loading = new(_flow, world);
        loading.Enter(_context);
        await loginStarted.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(true);

        loading.Leave(_context);
        await loading.LaunchTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(true);

        await _localWorld.Received(1).StopAsync().ConfigureAwait(true);
    }

    [Fact]
    public void MenuSettingsScene_HoldingMouseOnAudioToggle_DoesNotFlipRepeatedly()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"carbon-menu-hold-{Guid.NewGuid():N}.ini");
        try
        {
            UiSettings initial = UiSettings.LoadOrDefault(tempPath);
            bool beforeMute = initial.MuteAll;
            using MenuSettingsScene settings = new(_flow, initial);
            settings.Enter(_context);
            settings.SelectHubView(MenuSettingsScene.SettingsHubPage.Audio);
            settings.Update(_context, 0.016);

            Vector2 muteAllCenter = CenterOf(SettingsModalWidget.GetAudioRowRectForTesting(1280, 720, 6));
            bool[] down = new bool[8];
            down[(int)MouseButton.Left] = true;

            _mouse = new MouseSnapshot(muteAllCenter, Vector2.Zero, Vector2.Zero, down, new bool[8]);
            settings.Update(_context, 0.016);

            // Held mouse button across subsequent frames (currentButtons and previousButtons both down) must NOT re-toggle MuteAll.
            _mouse = new MouseSnapshot(muteAllCenter, Vector2.Zero, Vector2.Zero, down, down);
            settings.Update(_context, 0.016);
            settings.Update(_context, 0.016);

            UiSettings.LoadOrDefault(tempPath).MuteAll.Should().Be(!beforeMute, "toggle only flips once on initial press");
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    [Fact]
    public void MenuSettingsScene_And_SettingsModalWidget_CycleGraphicsQualityAndPersist()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"carbon-gfx-{Guid.NewGuid():N}.ini");
        try
        {
            UiSettings initial = UiSettings.LoadOrDefault(tempPath);
            initial.GraphicsQuality.Should().Be(GraphicsQuality.High);

            using MenuSettingsScene scene = new(_flow, initial);
            scene.Enter(_context);
            scene.Update(_context, 0.016);

            this.Click(CenterOf(scene.HubButtonBounds(1)));
            scene.Update(_context, 0.016);

            initial.GraphicsQuality.Should().Be(GraphicsQuality.Low);
            initial.EffectiveGraphicsQuality.Should().Be(GraphicsQuality.Low);

            UiSettings reloaded = UiSettings.LoadOrDefault(tempPath);
            reloaded.GraphicsQuality.Should().Be(GraphicsQuality.Low);
            reloaded.EffectiveGraphicsQuality.Should().Be(GraphicsQuality.Low);

            SettingsModalWidget modal = new();
            modal.SelectTab(SettingsPage.Options);
            RectangleF gfxOption = SettingsModalLayout.GetDisplayOptionRect(
                SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720).Ox,
                SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720).Oy,
                (int)SettingsOptionId.GraphicsQuality);
            modal.HandleClick(CenterOf(gfxOption), reloaded, 1280, 720).Should().Be(SettingsModalAction.SettingChanged);
            reloaded.GraphicsQuality.Should().Be(GraphicsQuality.Medium);
            reloaded.EffectiveGraphicsQuality.Should().Be(GraphicsQuality.Medium);
            UiSettings.LoadOrDefault(tempPath).GraphicsQuality.Should().Be(GraphicsQuality.Medium);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    [Fact]
    public async Task LocalWorld_DisposeAsync_IsIdempotentAndClearsIsRunning()
    {
        using Carbon.Desktop.Networking.Singleplayer.LocalWorld host = new(new DesktopOptions());
        await host.DisposeAsync().ConfigureAwait(true);
        await host.DisposeAsync().ConfigureAwait(true);

        host.IsRunning.Should().BeFalse();
        await FluentActions.Awaiting(() => host.StartAsync(_worlds.Create("Disposed", 1UL)))
            .Should().ThrowAsync<ObjectDisposedException>();
    }

    [Fact]
    public void LocalWorld_SyncDispose_IsIdempotent()
    {
        using Carbon.Desktop.Networking.Singleplayer.LocalWorld host = new(new DesktopOptions());
        host.Dispose();
        host.Dispose();

        host.IsRunning.Should().BeFalse();
    }

    // Submits the world form as a player does: Enter in the name field it opens on.
    private void PressEnter(SingleplayerWorldScene scene)
    {
        this.ClearInput();
        scene.Update(_context, 0.016);
        this.Press(Key.Enter);
        scene.Update(_context, 0.016);
        this.ClearInput();
    }

    // Fills the server form as a player does: the name, Tab, the address, Enter. Direct Connect has no name.
    private void SubmitServerForm(ServerSelectScene browser, string? name, string address)
    {
        this.ClearInput();
        browser.Update(_context, 0.016);
        if (name is not null)
        {
            this.Retype(name);
            this.Press(Key.Tab);
            browser.Update(_context, 0.016);
            this.ClearInput();
        }

        this.Retype(address);
        this.Press(Key.Enter);
        browser.Update(_context, 0.016);
        this.ClearInput();
    }

    // Erases the focused field of the scene on show and types into it.
    private void Retype(string text)
    {
        for (int i = 0; i < 128; i++)
        {
            _input.BackspaceTyped += Raise.Event<Action>();
        }

        foreach (char ch in text)
        {
            _input.CharacterReceived += Raise.Event<Action<char>>(ch);
        }
    }

    private void Press(Key key)
    {
        bool[] keys = new bool[512];
        keys[(int)key] = true;
        _keyboard = new KeyboardSnapshot(keys, new bool[512]);
        _mouse = new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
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

    private static Vector2 CenterOf(RectangleF rect) =>
        new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
