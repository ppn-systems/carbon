// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Host.Lifecycle;
using Carbon.Host.Networking;
using Nalix.Hosting;

namespace Carbon.Host.Composition;

/// <summary>The built network app, its ports and what says that it listens. Closing it closes the app.</summary>
internal sealed record HostNetwork : IAsyncDisposable
{
    public required NetworkApplication App { get; init; }

    public required IReadOnlyList<ListenerPort> Ports { get; init; }

    public required HostReadyNotice Ready { get; init; }

    /// <summary>Gets a value indicating whether the server is a local world, which takes no console commands.</summary>
    public required bool LocalWorld { get; init; }

    /// <summary>
    /// Opens the listeners, says that the server is ready and serves until <paramref name="stop"/> is cancelled. A listener
    /// that cannot be opened throws before anything says ready.
    /// </summary>
    public async Task RunAsync(CancellationToken stop)
    {
        // A stop asked for during the start opens nothing.
        stop.ThrowIfCancellationRequested();
        await this.App.ActivateAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            await this.Ready.WriteAsync().ConfigureAwait(false);
            await this.App.RunAsync(stop).ConfigureAwait(false);
        }
        finally
        {
            await this.App.DeactivateAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    public ValueTask DisposeAsync() => this.App.DisposeAsync();
}
