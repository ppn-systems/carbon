// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Desktop;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Headless art-showcase (<c>--showcase</c>, <c>filmstrip.sh</c>) and automated world/menu screenshot runner (<c>capture.sh</c>).
/// </summary>
public static class Program
{
    /// <summary>Runs either the offline showcase generator or the full desktop loop with automated capture hooks.</summary>
    public static Task<int> Main(string[] args)
    {
        if (args is { Length: >= 2 } && string.Equals(args[0], "--showcase", StringComparison.OrdinalIgnoreCase))
        {
            string saved = new UiSettingsStore(UiSettingsStore.PlayerPath).Settings.General.Language;
            _ = GameText.Initialize(saved, DesktopOptions.FromEnvironment().View.Language);
            return Task.FromResult(ArtShowcaseRunner.Run(args[1]));
        }

        DesktopOptions options = DesktopOptions.FromEnvironment();
        ToolWords words = ToolWords.Read(Environment.GetEnvironmentVariable);
        DesktopCaptureSession capture = new(options.Paths, options.Automation, words);
        return DesktopApplication.RunAsync(options, capture, words.Debug ? CaptureDebugSample.Diagnostics() : null, capture.Attach);
    }
}
