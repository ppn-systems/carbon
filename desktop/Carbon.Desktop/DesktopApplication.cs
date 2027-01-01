// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Networking.Singleplayer;
using Carbon.Configuration.Modding;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Menu;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Window;
using StbImageSharp;

namespace Carbon.Desktop;

/// <summary>
/// The game on the PC: makes the window and the local world, hands them to <see cref="GameClient"/> and runs the window
/// loop, with optional capture hooks.
/// </summary>
internal static class DesktopApplication
{
    /// <summary>Starts the session and the local host, and runs the window loop until exit.</summary>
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
        ClientStart start = new(options, sessionOpened);
        LocalWorld? localWorld = null;
        try
        {
            localWorld = new LocalWorld(options.Paths);
            using GameClient client = new(options, start.ModAssets, start.Files, start.OpenSession, diagnostics, capture);
            RunWindowLoop(client, localWorld, options);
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

    private static void RunWindowLoop(GameClient client, LocalWorld localWorld, DesktopOptions options)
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
        try
        {
            window.Load += w => client.Load(
                w,
                localWorld,
                Path.Combine(AppContext.BaseDirectory, "resources", "audio"),
                Path.Combine(AppContext.BaseDirectory, ModDirectoryLocator.DefaultFolderName),
                FileBrowser.Show);
            window.Update += (_, dt) => client.Update(dt);
            window.DisplayChanged += windowPreferences.Save;
            window.FocusChanged += (_, focused) => client.SetFocused(focused);
            window.Render += (_, dt) => client.Render(dt);
            window.Resize += (_, width, height) => client.Resize(width, height);
            window.Closing += closing =>
            {
                windowPreferences.Save(closing);
                client.Dispose();
            };

            window.Run();
        }
        finally
        {
            // Before the window goes: what load made draws with its device.
            client.Dispose();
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
