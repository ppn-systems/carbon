// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.CompilerServices;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Localization;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a machine hands the app, as a test hands it in: a player's folder of the run's own, never the real one, the
/// shipped resources, and no mods folder but the one a test names.
/// </summary>
internal static class TestMachine
{
    private static readonly string s_root = Path.Combine(Path.GetTempPath(), $"carbon-test-player-{Guid.NewGuid():N}");

    public static ResourceRoots Resources { get; } = new(AppContext.BaseDirectory, Directory.GetCurrentDirectory());

    /// <summary>Gets a player's folder nobody else has; it is made when something is written there.</summary>
    public static string NewPlayerFolder() => Path.Combine(s_root, Guid.NewGuid().ToString("N"));

    public static string? FindModsFolder(string? set) => string.IsNullOrWhiteSpace(set) ? null : Path.GetFullPath(set.Trim());

    public static PathOptions Paths() => new(NewPlayerFolder(), FindModsFolder);

    // The client reads its words once at start; a test run does it before its first test.
    [ModuleInitializer]
    [SuppressMessage("Usage", "CA2255:The 'ModuleInitializer' attribute should not be used in libraries", Justification = "The start of the test run.")]
    internal static void Start()
    {
        GameText.Load(Resources);
        AppDomain.CurrentDomain.ProcessExit += static (_, _) =>
        {
            if (Directory.Exists(s_root))
            {
                Directory.Delete(s_root, recursive: true);
            }
        };
    }
}
