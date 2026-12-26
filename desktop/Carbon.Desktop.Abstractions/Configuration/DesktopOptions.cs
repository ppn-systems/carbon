// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Launch;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Immutable startup configuration of the desktop client, in four groups. A class that needs one group takes that group;
/// only the composition, the menu flow and the world scene hold them all.
/// </summary>
public sealed class DesktopOptions
{
    /// <summary>Gets the server to reach and the sign-in.</summary>
    public ServerOptions Server { get; init; } = new();

    /// <summary>Gets where the client keeps and finds files.</summary>
    public PathOptions Paths { get; init; } = new();

    /// <summary>Gets the window, the start of the world, the forced quality, the motion and the language.</summary>
    public ViewOptions View { get; init; } = new();

    /// <summary>Gets what the client does by itself.</summary>
    public AutomationOptions Automation { get; init; } = new();

    /// <summary>Reads the options from the <c>CARBON_*</c> environment variables. A word that cannot be used says nothing.</summary>
    /// <param name="readEnv">Optional environment reader (defaults to <see cref="Environment.GetEnvironmentVariable(string)"/>).</param>
    public static DesktopOptions FromEnvironment(Func<string, string?>? readEnv = null) =>
        LaunchOptionsBuilder.Build(new EnvironmentWords(readEnv ?? Environment.GetEnvironmentVariable));
}
