// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;

namespace Carbon.Desktop.Menu;

/// <summary>The local singleplayer worlds (ADR-064): where they are kept, the host that runs one and how it stopped.</summary>
internal sealed class LocalWorlds(ILocalWorldStore store, ILocalWorld host)
{
    private StrongBox<LocalWorldStop>? _unsaved;

    public ILocalWorldStore Store { get; } = store ?? throw new ArgumentNullException(nameof(store));

    /// <summary>Gets the local singleplayer host sidecar controller.</summary>
    public ILocalWorld Host { get; } = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>Stops the world that runs, and keeps how it stopped when it was not saved.</summary>
    public async Task StopAsync()
    {
        LocalWorldStop stop = await this.Host.StopAsync().ConfigureAwait(false);
        if (stop.Save != LocalWorldSave.Saved)
        {
            _unsaved = new(stop);
        }
    }

    /// <summary>Hands over, once, how the last local world stopped when it was not saved.</summary>
    public LocalWorldStop? TakeUnsavedWorld() => Interlocked.Exchange(ref _unsaved, null)?.Value;
}
