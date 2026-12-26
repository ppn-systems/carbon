// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The one way a scenario fails: a line that names the scene, which <c>capture.sh</c> echoes. Nothing is saved, so no
/// other picture ever stands under the scenario's name.
/// </summary>
internal static class MissingScene
{
    /// <summary>Reports that the scenario of <paramref name="words"/> did not reach its scene.</summary>
    /// <param name="words">The tool's own words.</param>
    /// <param name="reason">What is missing.</param>
    public static void Report(ToolWords words, string reason)
    {
        ArgumentNullException.ThrowIfNull(words);
        Console.WriteLine($"[Scene] MISSING {Path.GetFileNameWithoutExtension(words.ScreenshotPath)}: {reason}");
    }
}
