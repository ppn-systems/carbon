// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Hosting.Launch;
using Carbon.Host.Launch.Parsing;
using Carbon.Hosting.Launch.Settings;

namespace Carbon.Host.Launch;

/// <summary>
/// A launch while its sources are read. Whether the server is a singleplayer world is known only after the last of them,
/// so what was asked of one is kept beside the launch until <see cref="SingleplayerRules"/> settles it.
/// </summary>
/// <param name="Launch">What is read so far; its <see cref="ServerLaunch.Singleplayer"/> is not set yet.</param>
internal sealed record LaunchDraft(ServerLaunch Launch)
{
    /// <summary>Gets a value indicating whether a source asked for a singleplayer world.</summary>
    public bool AsksSingleplayer { get; init; }

    /// <summary>Gets what a singleplayer world would have.</summary>
    public SingleplayerSettings Sidecar { get; init; } = new();
}
