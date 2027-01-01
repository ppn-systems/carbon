// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Launch;

namespace Carbon.App.Abstractions.Configuration;

/// <summary>
/// Immutable startup configuration of the desktop client, in four groups. A class that needs one group takes that group;
/// only the composition, the menu flow and the world scene hold them all.
/// </summary>
public sealed class DesktopOptions
{
    /// <summary>Initializes a new instance of the <see cref="DesktopOptions"/> class over the real player's folder.</summary>
    public DesktopOptions()
        : this(new PathOptions(), ResourcePathLocator.Machine())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DesktopOptions"/> class over what the machine made.</summary>
    /// <param name="paths">Where the client keeps files.</param>
    /// <param name="resources">Where the resources may lie.</param>
    public DesktopOptions(PathOptions paths, ResourceRoots resources)
    {
        this.Paths = paths ?? throw new ArgumentNullException(nameof(paths));
        this.Resources = resources ?? throw new ArgumentNullException(nameof(resources));
    }

    /// <summary>Gets the server to reach and the sign-in.</summary>
    public ServerOptions Server { get; init; } = new();

    /// <summary>Gets where the client keeps and finds files.</summary>
    public PathOptions Paths { get; init; }

    /// <summary>Gets where the resources may lie.</summary>
    public ResourceRoots Resources { get; init; }

    /// <summary>Gets the window, the start of the world, the forced quality, the motion and the language.</summary>
    public ViewOptions View { get; init; } = new();

    /// <summary>Gets what the client does by itself.</summary>
    public AutomationOptions Automation { get; init; } = new();

    /// <summary>Reads the options from the <c>CARBON_*</c> environment variables. A word that cannot be used says nothing.</summary>
    /// <param name="readEnv">Optional environment reader (defaults to <see cref="Environment.GetEnvironmentVariable(string)"/>).</param>
    public static DesktopOptions FromEnvironment(Func<string, string?>? readEnv = null) =>
        FromEnvironment(new PathOptions(), ResourcePathLocator.Machine(), readEnv);

    /// <summary>
    /// Reads the options from the <c>CARBON_*</c> environment variables; a variable that names a place moves it from where
    /// the machine put it.
    /// </summary>
    /// <param name="paths">The places as the machine made them.</param>
    /// <param name="resources">Where the resources may lie.</param>
    /// <param name="readEnv">Optional environment reader (defaults to <see cref="Environment.GetEnvironmentVariable(string)"/>).</param>
    public static DesktopOptions FromEnvironment(PathOptions paths, ResourceRoots resources, Func<string, string?>? readEnv = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return LaunchOptionsBuilder.Build(new EnvironmentWords(readEnv ?? Environment.GetEnvironmentVariable), paths, resources);
    }
}
