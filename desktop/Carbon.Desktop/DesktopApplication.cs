// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Audio;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Desktop.Scenes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Window;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using StbImageSharp;
using Carbon.Desktop.Abstractions.Configuration.Servers;

namespace Carbon.Desktop;

/// <summary>
/// Composition root running the Carbon Desktop session, Silk.NET window loop, and optional capture hooks.
/// </summary>
internal static class DesktopApplication
{
    /// <summary>Initializes networking pools, session, optional local host, and runs the window loop until exit.</summary>
    public static async Task<int> RunAsync(DesktopOptions options, ICaptureSession? capture = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        Probe.Mark("main");
        ModAssetRoots modAssets = ModAssetRoots.Discover(options.ResolveEffectiveModsDirectory());
        _ = GameText.Initialize(UiSettings.LoadOrDefault().Language, modAssets.Localization);

        using ObjectPoolManager packetPool = new();
        ObjectPoolManager.Configure(packetPool);
        PacketRegistry.Configure(ObjectPoolManager.Shared);
        // The session reads the game config, which needs neither the window nor OpenGL: build it while the window opens.
        Task<MultiplayerSession> connecting = Task.Run(() => new MultiplayerSession(options));
        LocalWorld localWorld = new(options);

        try
        {
            RunWindowLoop(() => connecting.GetAwaiter().GetResult(), localWorld, options, modAssets, capture);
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

    private static void RunWindowLoop(Func<IWorldSession> openSession, ILocalWorld localWorld, DesktopOptions options, ModAssetRoots modAssets, ICaptureSession? capture)
    {
        WindowSettings settings = new()
        {
            Title = GameText.Get("hud.window.app_title"),
            Width = options.WindowSize.Width,
            Height = options.WindowSize.Height,
            IsVSyncEnabled = true,
            IsResizable = true,
        };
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
                Probe.Mark("load.begin");
                Camera2D camera = new(w.Width, w.Height);
                spriteBatch = new SpriteBatch(w.Device);
                sceneDirector = new SceneDirector(w, camera);
                Probe.Mark("load.scenes");
                audio = GameAudio.Create(
                    Path.Combine(AppContext.BaseDirectory, "resources", "audio"),
                    UiSettings.LoadOrDefault(),
                    modAudioDirectories: modAssets.Audio);
                Probe.Mark("load.audio");
                menuFlow = new(
                    openSession(),
                    options,
                    camera,
                    new FileRememberedAccountStore(options.AccountFile),
                    ServerDirectory.Load(options, new FileUserServerStore(options.UserServersFile)),
                    readUiScaleChoice: static () => UiSettings.LoadOrDefault().UiScaleChoice,
                    worlds: new FileLocalWorldStore(options.WorldsDirectory),
                    localWorld: localWorld,
                    modAssets: modAssets)
                {
                    Audio = audio,
                    Capture = capture,
                };
                menuFlow.WarmVectorArt();
                sceneDirector.ChangeScene(
                    options.AutoLogin || capture?.SkipSplash == true
                        ? new StartScene(menuFlow)
                        : new BootSplashScene(menuFlow));

                Probe.Mark("load.end");
                Console.WriteLine("=== CARBON ONLINE DESKTOP ===");
                Console.WriteLine($"Target Server: {options.ServerHost}:{options.ServerTcpPort} (TCP + Authenticated UDP)");
            };

            FrameStatsSampler? frameStats = options.FrameStatsFrames > 0
                ? new FrameStatsSampler(() => window.Device?.DrawCallCount ?? 0L)
                : null;

            window.Update += (_, dt) =>
            {
                frameStats?.BeginFrame();
                System.Diagnostics.Stopwatch psw = System.Diagnostics.Stopwatch.StartNew();
                sceneDirector?.Update(dt);
                if (psw.ElapsedMilliseconds > 40) { Console.WriteLine($"[Probe] update_ms {psw.ElapsedMilliseconds} {sceneDirector?.CurrentScene?.GetType().Name}"); }
                audio?.Update((float)dt);
            };
            window.FocusChanged += (_, focused) => audio?.SetWindowFocused(focused);
            window.Render += (_, dt) =>
            {
                if (sceneDirector is not null && spriteBatch is not null)
                {
                    System.Diagnostics.Stopwatch rsw = System.Diagnostics.Stopwatch.StartNew();
                    sceneDirector.Render(spriteBatch, dt);
                    if (rsw.ElapsedMilliseconds > 40) { Console.WriteLine($"[Probe] render_ms {rsw.ElapsedMilliseconds} {sceneDirector?.CurrentScene?.GetType().Name}"); }
                    // Render can close the window (auto-exit), and Closing nulls sceneDirector: re-read it.
                    frameStats?.EndFrame(sceneDirector?.CurrentScene?.GetType().Name ?? "none");
                    Probe.Frame(sceneDirector?.CurrentScene?.GetType().Name ?? "none", window);
                }
            };
            window.Resize += (_, width, height) => sceneDirector?.Resize(width, height);
            window.Closing += _ =>
            {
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

internal static class Probe
{
    private static readonly System.Diagnostics.Stopwatch s_frame = new();
    private static string s_scene = "";
    private static int s_n, s_world;
    private static double s_worst;

    public static void Mark(string name) => Console.WriteLine(FormattableString.Invariant(
        $"[Probe] {name} {(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds:F0}"));

    public static void Frame(string scene, GameWindow window)
    {
        double wall = s_frame.Elapsed.TotalMilliseconds;
        s_frame.Restart();
        if (s_n++ == 0) { Mark("frame.first"); }
        if (scene != s_scene) { s_scene = scene; Mark("scene." + scene); }
        if (scene == "WorldGameplayScene")
        {
            // Interval ending at this frame; the first one holds the scene's load.
            if (s_world < 120) { s_worst = Math.Max(s_worst, wall); if (wall > 100) { Console.WriteLine($"[Probe] world.slow frame={s_world} ms={wall:F0}"); } }
            if (++s_world == 120) { Console.WriteLine($"[Probe] world.longest {s_worst:F0}"); window.Close(); }
        }
        else if (scene == "StartScene" && Environment.GetEnvironmentVariable("PROBE_EXIT_MENU") == "1") { window.Close(); }
    }
}
