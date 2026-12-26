// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Menu;

/// <summary>Where the player plays: the chosen server, or the local world that is running (ADR-064).</summary>
internal sealed class PlayTarget
{
    public PlayTarget(ServerOptions options, ServerDirectory servers)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(servers);

        // An automatic sign-in joins the server of the options, listed or not.
        this.SelectedServer = servers.Find(options.ServerHost, options.ServerTcpPort)
            ?? (options.AutoLogin ? new GameServer(ServerDirectory.CustomId, string.Empty, options.ServerHost, options.ServerTcpPort) : servers.Servers[0]);
    }

    /// <summary>Gets or sets the server Login, Register and Continue connect to.</summary>
    public GameServer SelectedServer { get; set; }

    /// <summary>Gets the local world played in, or <see langword="null"/> on a server.</summary>
    public LocalWorldEntry? ActiveLocalWorld { get; private set; }

    /// <summary>Gets a value indicating whether the current or most recent session is a local world.</summary>
    public bool IsSingleplayer => this.ActiveLocalWorld is not null;

    /// <summary>
    /// Gets the name of where the player is playing: the single-player world, or the server's address and port
    /// (ADR-116 D1). A local world's port changes on every start, so it is named by its id.
    /// </summary>
    public string PlayPlace => this.ActiveLocalWorld is { } world
        ? $"world:{world.Id}"
        : string.Create(CultureInfo.InvariantCulture, $"server:{this.SelectedServer.Host.ToLowerInvariant()}:{this.SelectedServer.Port}");

    /// <summary>The player plays in <paramref name="world"/>.</summary>
    public void PlayLocally(LocalWorldEntry world) => this.ActiveLocalWorld = world ?? throw new ArgumentNullException(nameof(world));

    /// <summary>No local world is played any more.</summary>
    public void LeaveLocalWorld() => this.ActiveLocalWorld = null;
}
