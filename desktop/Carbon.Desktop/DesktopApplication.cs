// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.App;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Diagnostics;
using Carbon.Desktop.LocalWorlds;
using Carbon.Configuration.Modding;
using Carbon.App.Menu;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Silk.Window;
using StbImageSharp;

namespace Carbon.Desktop;

/// <summary>
/// The game on the PC: makes the window and the local world, hands them to <see cref="ComposedGame"/> and runs the window
/// loop, with optional capture hooks.
/// </summary>
internal static class DesktopApplication
{
    /// <summary>Starts the session and the local host, and runs the window loop until exit.</summary>
    /// <param name="options">How the client is started.</param>
    /// <param name="capture">The capture hooks of the screenshot tool.</param>
    /// <param name="diagnostics">Where the run writes what happened.</param>
    /// <param name="sessionOpened">Hears of the session once, before any scene: a capture composes its pictures from it.</param>
    /// <param name="profile">The OpenGL profile of the window; the PC draws with 3.3 core, the screenshot tool may not.</param>
    public static async Task<int> RunAsync(
        DesktopOptions options,
        ICaptureSession? capture = null,
        RunDiagnostics? diagnostics = null,
        Action<IWorldSession>? sessionOpened = null,
        GraphicsProfile profile = GraphicsProfile.Core33)
    {
        diagnostics ??= RunDiagnostics.None();
        ArgumentNullException.ThrowIfNull(options);
        GameStart start = new(options, sessionOpened);
        ProcessLocalWorld? localWorld = null;
        try
        {
            localWorld = new ProcessLocalWorld(options.Paths);
            using ComposedGame game = new(options, start.ModAssets, start.Files, start.OpenSession, diagnostics, capture);
            RunWindowLoop(game, localWorld, options, profile);
            return 0;
        }
        finally
        {
            if (localWorld is not null)
            {
                await localWorld.DisposeAsync().ConfigureAwait(false);
            }

            await start.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static void RunWindowLoop(ComposedGame game, ProcessLocalWorld localWorld, DesktopOptions options, GraphicsProfile profile)
    {
        WindowSettings settings = new()
        {
            Title = GameText.Get("hud.window.app_title"),
            IsResizable = true,
            Profile = profile,
        };
        WindowPreferenceBinding windowPreferences = new(options.View.WindowSize, UiSettingsStore.PathIn(options.Paths.PlayerFolder));
        windowPreferences.Configure(settings);
        TryApplyWindowIcon(settings);

        using GameWindow window = new(settings);
        try
        {
            window.Load += w => game.Load(
                w,
                localWorld,
                Path.Combine(AppContext.BaseDirectory, "resources", "audio"),
                Path.Combine(AppContext.BaseDirectory, ModDirectoryLocator.DefaultFolderName),
                FileBrowser.Show);
            window.Update += (_, dt) => game.Update(dt);
            window.DisplayChanged += windowPreferences.Save;
            window.FocusChanged += (_, focused) => game.SetFocused(focused);
            window.Render += (_, dt) => game.Render(dt);
            window.Resize += (_, width, height) => game.Resize(width, height);
            window.Closing += closing =>
            {
                windowPreferences.Save(closing);
                game.Dispose();
            };

            window.Run();
        }
        finally
        {
            // Before the window goes: what load made draws with its device.
            game.Dispose();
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
