// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Abstractions.Singleplayer.Storage;
using Carbon.App.Audio.Playback;
using Carbon.App.Hud.Settings.Diagnostics;
using Carbon.App.Networking.Connection.Transport;
using Carbon.App.Networking.Singleplayer.Discovery;
using Carbon.App.Ui.Fonts;
using Carbon.App.VectorArt;
using Carbon.App.Diagnostics;
using Carbon.App.Input;
using Carbon.App.Menu;
using Carbon.App.Menu.ModPacks;
using Carbon.App.Scenes;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.App;

/// <summary>
/// The game on a window: composes the screens at load and answers the window's update, render, resize, focus and close.
/// The machine makes the window and hands it over with the other things only it has.
/// </summary>
/// <param name="options">How the client is started.</param>
/// <param name="modAssets">The mod packs found at start.</param>
/// <param name="files">The player's files.</param>
/// <param name="openSession">Gives the session, once, at load.</param>
/// <param name="diagnostics">Where the run writes what happened.</param>
/// <param name="capture">The capture hooks of the screenshot tool.</param>
internal sealed class ComposedGame(
    DesktopOptions options,
    ModAssetRoots modAssets,
    PlayerFiles files,
    Func<IWorldSession> openSession,
    RunDiagnostics diagnostics,
    ICaptureSession? capture = null) : IDisposable
{
    private IGameWindow? _window;
    private SpriteBatch? _spriteBatch;
    private SceneDirector? _sceneDirector;
    private GameAudio? _audio;
    private MenuFlow? _menuFlow;
    private FrameStatsSampler? _frameStats;

    /// <summary>Gets the screen that shows (tests).</summary>
    internal IScene? CurrentScene => _sceneDirector?.CurrentScene;

    /// <summary>Gets the menu flow that load made (tests).</summary>
    internal MenuFlow? Flow => _menuFlow;

    /// <summary>Gets the sprite batch that load made (tests).</summary>
    internal SpriteBatch? Sprites => _spriteBatch;

    /// <summary>Gets what opens an audio output instead of the machine's own (tests).</summary>
    internal Func<string, IAudioBackend>? AudioOutput { get; init; }

    /// <summary>Composes the game on <paramref name="window"/>, which has loaded.</summary>
    /// <param name="window">The window the game is drawn in and read from.</param>
    /// <param name="localWorld">The local world of this machine; <see langword="null"/> on one that offers none.</param>
    /// <param name="soundsFolder">Where the game's sounds are.</param>
    /// <param name="modsFolder">Where mod packs are kept when no folder of them is set or found.</param>
    /// <param name="showFolder">Shows a folder to the player; <see langword="false"/> when it was not shown.</param>
    public void Load(IGameWindow window, ILocalWorld? localWorld, string soundsFolder, string modsFolder, Func<string, bool> showFolder)
    {
        ArgumentNullException.ThrowIfNull(window);
        _window = window;
        if (options.Automation.FrameStatsFrames > 0)
        {
            _frameStats = new FrameStatsSampler(() => window.Device?.DrawCallCount ?? 0L, () => window.Device?.VertexCount ?? 0L, Console.Out);
        }

        Camera2D camera = new(window.Width, window.Height);
        _spriteBatch = new SpriteBatch(window.Device);
        _sceneDirector = new SceneDirector(window, camera);
        _audio = this.AudioOutput is null
            ? GameAudio.Create(soundsFolder, files.Settings.Settings.Audio, modAudioDirectories: modAssets.Audio)
            : GameAudio.Create(soundsFolder, files.Settings.Settings.Audio, this.AudioOutput, Console.WriteLine, modAssets.Audio);
        _menuFlow = this.ComposeMenuFlow(openSession(), camera, localWorld, _audio);
        _menuFlow.Stage.Window = window;
        _menuFlow.Stage.GraphicsChip = window.Device.Capabilities?.Renderer;
        _menuFlow.Stage.Capture = capture;
        _menuFlow.Stage.OpenLogFolder = new LogFolder(diagnostics.LogFolder, showFolder).Open;
        _menuFlow.Stage.OpenModsFolder = new PackFolder(options.Paths, modsFolder, showFolder).Open;
        _menuFlow.Stage.ShowFolder = showFolder;
        _menuFlow.Stage.Overlay = new DebugOverlay(files.Settings.Settings.Display, new DebugPanelText(diagnostics.Ring), ComposeDebugFacts(_menuFlow))
        {
            Pinned = capture?.PinnedDebugFacts,
        };
#pragma warning disable CA2000 // The director owns the scene it is handed and disposes it.
        _sceneDirector.ChangeScene(
            options.Server.AutoLogin || capture?.SkipSplash == true
                ? new StartScene(_menuFlow)
                : new BootSplashScene(_menuFlow));
#pragma warning restore CA2000

        Console.WriteLine("=== CARBON ONLINE DESKTOP ===");
        Console.WriteLine($"Target Server: {options.Server.ServerHost}:{options.Server.ServerTcpPort} (TCP + Authenticated UDP)");
    }

    /// <summary>Moves the game on by <paramref name="dt"/> seconds.</summary>
    public void Update(double dt)
    {
        _frameStats?.BeginFrame();
        if (_window is { } window)
        {
            FullscreenShortcut.Apply(window, _sceneDirector?.CurrentScene, GameText.Keys);
        }

        _menuFlow?.Session.MeasurePing();
        _sceneDirector?.Update(dt);
        _audio?.Update((float)dt);
    }

    /// <summary>Draws the frame.</summary>
    public void Render(double dt)
    {
        if (_sceneDirector is not null && _spriteBatch is not null)
        {
            _sceneDirector.Render(_spriteBatch, dt);
            diagnostics.HasDrawn = true;
            // Render can close the window (auto-exit), and closing nulls the director: re-read it.
            _frameStats?.EndFrame(_sceneDirector?.CurrentScene?.GetType().Name ?? "none");
        }
    }

    /// <summary>Lays the screen out anew for a window of another size.</summary>
    public void Resize(int width, int height) => _sceneDirector?.Resize(width, height);

    /// <summary>Hears whether the window has the input focus.</summary>
    public void SetFocused(bool focused) => _audio?.SetWindowFocused(focused);

    /// <summary>Releases what load made; a second call does nothing.</summary>
    public void Dispose()
    {
        _sceneDirector?.Dispose();
        _sceneDirector = null;
        _menuFlow?.Dispose();
        _menuFlow = null;
        _spriteBatch?.Dispose();
        _spriteBatch = null;
        _audio?.Dispose();
        _audio = null;
    }

    private static Func<DebugSample, DebugFacts> ComposeDebugFacts(MenuFlow flow)
    {
        DebugFactsSource source = new(flow.Session, flow.Session, flow.Entrance.Target, flow.Stage);
        return sample => source.Take(in sample);
    }

    // The parts of the menu flow, each given only what it calls.
    private MenuFlow ComposeMenuFlow(IWorldSession session, Camera2D camera, ILocalWorld? localWorld, GameAudio audio)
    {
        UiSettings settings = files.Settings.Settings;
        IRememberedAccountStore accounts = new FileRememberedAccountStore(options.Paths.AccountFile);
        ServerDirectory servers = ServerDirectory.Load(options.Server, new FileUserServerStore(options.Paths.UserServersFile), options.Resources);
        UiScaleState? ui = null;
        EffectiveModAssets? mods = null;
        try
        {
            ui = new UiScaleState(() => settings.Display.UiScaleChoice);
            ResourceRoots resources = options.Resources;
            mods = new EffectiveModAssets(
                session, options.Paths, modAssets, ui, audio, settings, overlays => VectorArtLibrary.LoadOrDefault(resources, overlayDirectories: overlays));
            MenuNotice notice = new();
            PlayTarget target = new(options.Server, servers);
            LocalWorlds worlds = new(new FileLocalWorldStore(options.Paths.WorldsDirectory), localWorld);
            MenuStage stage = new(camera, ui, audio, mods, options, files, new TitleSplash(Random.Shared.Next(TitleSplash.Keys.Count)));
            PlayEntrance entrance = new(
                session, target, new RememberedSignIns(session, accounts, target, notice), new HeroWorldEntry(session, files.Heroes), notice, worlds);
            MenuFlow flow = new(session, options, files, new KnownServers(accounts, servers, new TcpServerProbe()), worlds, stage, entrance);
            flow.Servers.Nearby = new LanWorldListener();

            // The flow disposes both.
            ui = null;
            mods = null;
            return flow;
        }
        finally
        {
            mods?.Dispose();
            ui?.Dispose();
        }
    }
}
