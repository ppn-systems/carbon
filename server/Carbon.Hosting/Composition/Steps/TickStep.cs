// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Hosting.Launch.Settings;
using Carbon.Hosting.Lifecycle.Singleplayer;
using Carbon.Hosting.Lifecycle.Ticking;
using Microsoft.Extensions.Logging;

namespace Carbon.Hosting.Composition.Steps;

/// <summary>Builds the tick runner over the worlds.</summary>
internal static class TickStep
{
    /// <summary>Creates the runner; a failed tick stops the host (audit TS-5).</summary>
    public static WorldTickRunner Create(
        Func<IWorldSimulationLoop, IWorldSimulationLoop> tickLoop,
        HostWorlds worlds,
        HostCommunity community,
        HostMonitoring monitoring,
        WorldPause? pause,
        CancellationTokenSource stop,
        ILoggerFactory loggers) =>
        new(
            tickLoop(worlds.Directory),
            loggers.CreateLogger("Carbon.Host.Lifecycle.Ticking.WorldTickRunner"),
            stop.Cancel,
            community.Social.Flushing.FlushAsync,
            () => community.Social.Flushing.FlushAllAsync(ShutdownTimeouts.SocialSaves))
        {
            Statistics = monitoring.Statistics,
            Pause = pause,
        };
}
