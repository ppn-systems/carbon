// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Commands;
using Carbon.Runtime.Configuration.Reload;
using Carbon.Runtime.Lifecycle.Singleplayer;

namespace Carbon.Runtime.Composition.Parts;

/// <summary>The command engine and what listens beside it. Closing it stops the config watcher and the listener.</summary>
internal sealed record ServerCommands : IDisposable
{
    public required CommandDispatcher Dispatcher { get; init; }

    public required IConnectionRoleTracker Roles { get; init; }

    public required ConfigHotReloadWatcher? Watcher { get; init; }

    /// <summary>Gets what the owner of a local world asks of it; a server has none.</summary>
    public LocalWorldControls? Controls { get; init; }

    /// <summary>Gets the pause of a local world; a server has none.</summary>
    public WorldPause? Pause { get; init; }

    /// <summary>Gets or sets what the program around the server attends it with, closed with the commands.</summary>
    public IDisposable? Attendant { get; set; }

    public void Dispose()
    {
        this.Watcher?.Dispose();
        this.Attendant?.Dispose();
    }
}
