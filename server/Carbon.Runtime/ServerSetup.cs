// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Runtime.Launch;
using Carbon.Runtime.Launch.Settings;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime;

/// <summary>Everything a <see cref="CarbonServer"/> is handed. It looks nothing up by itself.</summary>
public sealed record ServerSetup
{
    /// <summary>
    /// Gets what the server runs with. The database, config and mods folders are in it; a mods folder left empty loads
    /// no mods.
    /// </summary>
    public required ServerLaunch Launch { get; init; }

    /// <summary>Gets where the server writes what is not the database.</summary>
    public required ServerFolders Folders { get; init; }

    /// <summary>Gets the loggers. The server does not dispose them.</summary>
    public required ILoggerFactory Loggers { get; init; }

    /// <summary>Gets the stop notice and the backups.</summary>
    public OperationsSettings Operations { get; init; } = new();

    /// <summary>Gets what runs once the listeners are open, before a connection is served.</summary>
    public Func<ServerPorts, Task>? OnReady { get; init; }

    /// <summary>
    /// Gets what is told whether the door of a local world is open and which guests are in, on every change of either.
    /// It is called under a lock and must be quick.
    /// </summary>
    public Action<bool, IReadOnlyList<string>>? OnDoorChanged { get; init; }

    /// <summary>Gets what runs once the worlds are loaded and the accounts of the owners are made.</summary>
    internal Action<CarbonServer>? OnBooted { get; init; }

    /// <summary>
    /// Gets what runs once the server is built, before it listens. What it returns is closed with the commands, before the
    /// stores.
    /// </summary>
    internal Func<CarbonServer, IDisposable?>? OnServing { get; init; }

    /// <summary>Gets what stands between the tick runner and the worlds; <c>tools/load-bots</c> times the ticks there.</summary>
    internal Func<IWorldSimulationLoop, IWorldSimulationLoop> TickLoop { get; init; } = static world => world;
}
