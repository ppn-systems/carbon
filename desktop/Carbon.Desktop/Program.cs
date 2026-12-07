// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop;

/// <summary>
/// Entry point for the Carbon Desktop application.
/// </summary>
public static class Program
{
    /// <summary>Starts the Carbon Desktop window loop with environment-configured options.</summary>
    public static Task<int> Main() =>
        DesktopApplication.RunAsync(DesktopOptions.FromEnvironment());
}
