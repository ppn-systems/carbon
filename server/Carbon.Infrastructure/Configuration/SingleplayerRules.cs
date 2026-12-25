// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Infrastructure.Configuration;

/// <summary>
/// What a singleplayer world is (ADR-064), settled after the last source, so it does not matter which one asked for it: no
/// WebSocket listener, no config watching. Without it nothing that only such a world has is left.
/// </summary>
internal static class SingleplayerRules
{
    public static ServerLaunch Apply(LaunchDraft draft)
    {
        ServerLaunch launch = draft.Launch;
        return draft.AsksSingleplayer
            ? launch with
            {
                Singleplayer = draft.Sidecar,
                Listeners = launch.Listeners with { WebSocketEnabled = false, WebSocketPort = 0 },
                Content = launch.Content with { HotReload = false },
            }
            : launch with { Singleplayer = null };
    }
}
