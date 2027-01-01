// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Abstractions.Singleplayer.Storage;

namespace Carbon.App.Menu;

/// <summary>The local singleplayer worlds (ADR-064): where they are kept, the host that runs one and how it stopped.</summary>
/// <param name="store">Where the worlds are kept.</param>
/// <param name="host">What runs one; <see langword="null"/> on a machine that cannot (ADR-221 D4).</param>
internal sealed class LocalWorlds(ILocalWorldStore store, ILocalWorld? host)
{
    private StrongBox<LocalWorldStop>? _unsaved;

    public ILocalWorldStore Store { get; } = store ?? throw new ArgumentNullException(nameof(store));

    /// <summary>Gets what runs a local world; <see langword="null"/> when this machine offers none.</summary>
    public ILocalWorld? Host { get; } = host;

    /// <summary>Stops the world that runs, and keeps how it stopped when it was not saved.</summary>
    public async Task StopAsync()
    {
        if (this.Host is not { } running)
        {
            return;
        }

        LocalWorldStop stop = await running.StopAsync().ConfigureAwait(false);
        if (stop.Save != LocalWorldSave.Saved)
        {
            _unsaved = new(stop);
        }
    }

    /// <summary>Hands over, once, how the last local world stopped when it was not saved.</summary>
    public LocalWorldStop? TakeUnsavedWorld() => Interlocked.Exchange(ref _unsaved, null)?.Value;
}
