// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Discovery;
using Carbon.App.Abstractions.Identity;

namespace Carbon.Desktop.Menu;

/// <summary>The servers the player can choose and what is remembered about them.</summary>
internal sealed class KnownServers(IRememberedAccountStore accounts, ServerDirectory directory, IServerProbe probe)
{
    public IRememberedAccountStore Accounts { get; } = accounts ?? throw new ArgumentNullException(nameof(accounts));

    public ServerDirectory Directory { get; } = directory ?? throw new ArgumentNullException(nameof(directory));

    /// <summary>Gets the reachability check the Server screen runs once per visit.</summary>
    public IServerProbe Probe { get; } = probe ?? throw new ArgumentNullException(nameof(probe));

    /// <summary>
    /// Gets or sets what hears the worlds on the local network (ADR-203 D11); <see langword="null"/> in tests and tools.
    /// </summary>
    public ILanWorldWatch? Nearby { get; set; }
}
