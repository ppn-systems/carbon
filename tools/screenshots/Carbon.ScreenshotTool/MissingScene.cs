// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The one way a scenario fails: a line that names the scene, which <c>capture.sh</c> echoes. Nothing is saved, so no
/// other picture ever stands under the scenario's name.
/// </summary>
internal static class MissingScene
{
    /// <summary>Reports that the scenario of <paramref name="options"/> did not reach its scene.</summary>
    /// <param name="options">Desktop options.</param>
    /// <param name="reason">What is missing.</param>
    public static void Report(DesktopOptions options, string reason)
    {
        ArgumentNullException.ThrowIfNull(options);
        Console.WriteLine($"[Scene] MISSING {Path.GetFileNameWithoutExtension(options.ScreenshotPath)}: {reason}");
    }
}
