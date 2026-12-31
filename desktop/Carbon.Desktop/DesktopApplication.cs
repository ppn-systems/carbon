// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Hud.Settings.Diagnostics;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Networking.Connection.Transport;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Desktop.Networking.Singleplayer.Discovery;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Window;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using StbImageSharp;

namespace Carbon.Desktop;

/// <summary>
/// Composition root running the Carbon Desktop session, Silk.NET window loop, and optional capture hooks.
/// </summary>
internal static class DesktopApplication
{
    /// <summary>Initializes networking pools, session, optional local host, and runs the window loop until exit.</summary>
    /// <param name="options">How the client is started.</param>
    /// <param name="capture">The capture hooks of the screenshot tool.</param>
    /// <param name="diagnostics">Where the run writes what happened.</param>
    /// <param name="sessionOpened">Hears of the session once, before any scene: a capture composes its pictures from it.</param>
    public static async Task<int> RunAsync(
        DesktopOptions options,
        ICaptureSession? capture = null,
        RunDiagnostics? diagnostics = null,
        Action<IWorldSession>? sessionOpened = null)
    {
        diagnostics ??= RunDiagnostics.None();
        ArgumentNullException.ThrowIfNull(options);
        ModAssetRoots modAssets = ClientModPacks.Discover(options.Paths.ResolveEffectiveModsDirectory());
        PlayerFiles files = PlayerFiles.OfPlayer();
        _ = GameText.Initialize(files.Settings.Settings.General.Language, modAssets.Localization, options.View.Language);
        GameText.UseKeys(files.Settings.Settings.Keys.Bindings);

        using ObjectPoolManager packetPool = new();
        ObjectPoolManager.Configure(packetPool);
        PacketRegistry.Configure(ObjectPoolManager.Shared);
        // The session reads the game config, which needs neither the window nor OpenGL: build it while the window opens.
        Task<MultiplayerSession> connecting = Task.Run(() => new MultiplayerSession(options.Server, options.Paths));
        LocalWorld localWorld = new(options.Paths);

        IWorldSession OpenSession()
        {
            MultiplayerSession opened = connecting.GetAwaiter().GetResult();
            sessionOpened?.Invoke(opened);
            return opened;
        }

        try
        {
            RunWindowLoop(OpenSession, localWorld, options, modAssets, files, capture, diagnostics);
            return 0;
        }
        finally
        {
            await localWorld.DisposeAsync().ConfigureAwait(false);
            MultiplayerSession session = await connecting.ConfigureAwait(false);
            await session.DisposeAsync().ConfigureAwait(false);
            PacketRegistry.Configure(null);
        }
    }

    private static void RunWindowLoop(Func<IWorldSession> openSession, ILocalWorld localWorld, DesktopOptions options, ModAssetRoots modAssets, PlayerFiles files, ICaptureSession? capture, RunDiagnostics diagnostics)
    {
        WindowSettings settings = new()
        {
            Title = GameText.Get("hud.window.app_title"),
            IsResizable = true,
        };
        WindowPreferenceBinding windowPreferences = new(options.View.WindowSize);
        windowPreferences.Configure(settings);
        TryApplyWindowIcon(settings);

        using GameWindow window = new(settings);
        SpriteBatch? spriteBatch = null;
        SceneDirector? sceneDirector = null;
        GameAudio? audio = null;
        MenuFlow? menuFlow = null;

        try
        {
            window.Load += w =>
            {
                Camera2D camera = new(w.Width, w.Height);
                spriteBatch = new SpriteBatch(w.Device);
                sceneDirector = new SceneDirector(w, camera);
                audio = GameAudio.Create(
                    Path.Combine(AppContext.BaseDirectory, "resources", "audio"),
                    files.Settings.Settings.Audio,
                    modAudioDirectories: modAssets.Audio);
                menuFlow = ComposeMenuFlow(openSession(), options, camera, localWorld, modAssets, audio, files);
                menuFlow.Stage.Window = w;
                menuFlow.Stage.GraphicsChip = w.Device.Capabilities?.Renderer;
                menuFlow.Stage.Capture = capture;
                menuFlow.Stage.OpenLogFolder = new LogFolder(diagnostics.LogFolder).Open;
                menuFlow.Stage.Overlay = new DebugOverlay(files.Settings.Settings.Display, new DebugPanelText(diagnostics.Ring), ComposeDebugFacts(menuFlow))
                {
                    Pinned = capture?.PinnedDebugFacts,
                };
                sceneDirector.ChangeScene(
                    options.Server.AutoLogin || capture?.SkipSplash == true
                        ? new StartScene(menuFlow)
                        : new BootSplashScene(menuFlow));

                Console.WriteLine("=== CARBON ONLINE DESKTOP ===");
                Console.WriteLine($"Target Server: {options.Server.ServerHost}:{options.Server.ServerTcpPort} (TCP + Authenticated UDP)");
            };

            FrameStatsSampler? frameStats = options.Automation.FrameStatsFrames > 0
                ? new FrameStatsSampler(() => window.Device?.DrawCallCount ?? 0L, () => window.Device?.VertexCount ?? 0L, Console.Out)
                : null;

            window.Update += (_, dt) =>
            {
                frameStats?.BeginFrame();
                FullscreenShortcut.Apply(window, sceneDirector?.CurrentScene, GameText.Keys);
                menuFlow?.Session.MeasurePing();
                sceneDirector?.Update(dt);
                audio?.Update((float)dt);
            };
            window.DisplayChanged += windowPreferences.Save;
            window.FocusChanged += (_, focused) => audio?.SetWindowFocused(focused);
            window.Render += (_, dt) =>
            {
                if (sceneDirector is not null && spriteBatch is not null)
                {
                    sceneDirector.Render(spriteBatch, dt);
                    diagnostics.HasDrawn = true;
                    // Render can close the window (auto-exit), and Closing nulls sceneDirector: re-read it.
                    frameStats?.EndFrame(sceneDirector?.CurrentScene?.GetType().Name ?? "none");
                }
            };
            window.Resize += (_, width, height) => sceneDirector?.Resize(width, height);
            window.Closing += closing =>
            {
                windowPreferences.Save(closing);
                sceneDirector?.Dispose();
                sceneDirector = null;
                menuFlow?.Dispose();
                menuFlow = null;
                spriteBatch?.Dispose();
                spriteBatch = null;
                audio?.Dispose();
                audio = null;
            };

            window.Run();
        }
        finally
        {
            sceneDirector?.Dispose();
            menuFlow?.Dispose();
            spriteBatch?.Dispose();
            audio?.Dispose();
        }
    }

    // The parts of the menu flow, each given only what it calls.
    private static MenuFlow ComposeMenuFlow(
        IWorldSession session,
        DesktopOptions options,
        Camera2D camera,
        ILocalWorld localWorld,
        ModAssetRoots modAssets,
        GameAudio audio,
        PlayerFiles files)
    {
        UiSettings settings = files.Settings.Settings;
        IRememberedAccountStore accounts = new FileRememberedAccountStore(options.Paths.AccountFile);
        ServerDirectory servers = ServerDirectory.Load(options.Server, new FileUserServerStore(options.Paths.UserServersFile));
        UiScaleState? ui = null;
        EffectiveModAssets? mods = null;
        try
        {
            ui = new UiScaleState(() => settings.Display.UiScaleChoice);
            mods = new EffectiveModAssets(session, options.Paths, modAssets, ui, audio, settings);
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

    private static Func<DebugSample, DebugFacts> ComposeDebugFacts(MenuFlow flow)
    {
        DebugFactsSource source = new(flow.Session, flow.Session, flow.Entrance.Target, flow.Stage);
        return sample => source.Take(in sample);
    }

    private static void TryApplyWindowIcon(WindowSettings settings)
    {
        string iconPath = Path.Combine(AppContext.BaseDirectory, "resources", "ui", "app_icon.png");
        if (!File.Exists(iconPath))
        {
            return;
        }

        byte[] bytes = File.ReadAllBytes(iconPath);
        ImageResult image = ImageResult.FromMemory(bytes, ColorComponents.RedGreenBlueAlpha);
        settings.IconRgba = image.Data;
        settings.IconWidth = image.Width;
        settings.IconHeight = image.Height;
    }
}
