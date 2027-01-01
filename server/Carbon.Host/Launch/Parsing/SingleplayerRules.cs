// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Hosting.Launch;

namespace Carbon.Host.Launch.Parsing;

/// <summary>
/// What a singleplayer world is (ADR-064), settled after the last source, so it does not matter which one asked for it: no
/// WebSocket listener, no config watching. Without it nothing that only such a world has is left.
/// </summary>
internal static class SingleplayerRules
{
    public static ServerLaunch Apply(LaunchDraft draft)
    {
        ServerLaunch launch = draft.Launch with { Singleplayer = draft.AsksSingleplayer ? draft.Sidecar : null };
        return LaunchCheck.AsWhatItIs(launch);
    }
}
