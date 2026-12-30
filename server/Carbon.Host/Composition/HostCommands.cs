// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Application.Commands;
using Carbon.Application.Permissions;
using Carbon.Host.Configuration.Reload;
using Carbon.Host.Lifecycle.Operations;
using Carbon.Host.Lifecycle.Shutdown;
using Carbon.Host.Lifecycle.Singleplayer;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition;

/// <summary>
/// The command engine and what listens beside it. Closing it stops the config watcher and then the parent watchdog.
/// </summary>
internal sealed record HostCommands : IDisposable
{
    public required CommandDispatcher Dispatcher { get; init; }

    public required RoleCommandAuthorization Authorization { get; init; }

    public required ParentProcessWatchdog Watchdog { get; init; }

    public required ConfigHotReloadWatcher? Watcher { get; init; }

    /// <summary>Gets the pause of a local world; a server has none.</summary>
    public WorldPause? Pause { get; init; }

    /// <summary>Reads commands from the console of a public server until <paramref name="ct"/> is cancelled.</summary>
    public void StartConsole(ILogger logger, CancellationToken ct) =>
        _ = new ServerConsoleCommandLoop(this.Dispatcher, this.Authorization, logger).StartBackground(ct);

    public void Dispose()
    {
        this.Watcher?.Dispose();
        this.Watchdog.Dispose();
    }
}
