// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>
/// Manages the lifecycle of the integrated local <c>Carbon.Host</c> sidecar process for offline singleplayer (ADR-064).
/// </summary>
public interface ILocalWorldHost : IAsyncDisposable
{
    /// <summary>Gets whether a local world host process is currently running.</summary>
    bool IsRunning { get; }

    /// <summary>Starts the local host for <paramref name="world"/> and awaits listener readiness.</summary>
    Task<LocalWorldEndpoint> StartAsync(LocalWorldEntry world, CancellationToken cancellationToken = default);

    /// <summary>Gracefully stops any running local host process and waits for exit.</summary>
    Task StopAsync();
}
