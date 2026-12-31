// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Singleplayer.Lan;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>
/// Manages the lifecycle of the integrated local <c>Carbon.Host</c> sidecar process for offline singleplayer (ADR-064).
/// </summary>
public interface ILocalWorld : IAsyncDisposable
{
    /// <summary>Gets what the land of a local world will grow from.</summary>
    ILandSettings Land { get; }

    /// <summary>Gets whether a local world host process is currently running.</summary>
    bool IsRunning { get; }

    /// <summary>Starts the local host for <paramref name="world"/> and awaits listener readiness.</summary>
    Task<LocalWorldEndpoint> StartAsync(LocalWorldEntry world, CancellationToken cancellationToken = default);

    /// <summary>Stops any running local host process, waiting for its last save, and says whether the world was saved.</summary>
    Task<LocalWorldStop> StopAsync();

    /// <summary>Updates Allow Cheats live on a running local host sidecar via its control pipe (ADR-065).</summary>
    bool TrySetCheatsEnabled(bool enabled) => false;

    /// <summary>Switches the active singleplayer GameMode live on a running local host sidecar when cheats are enabled (ADR-078).</summary>
    bool TrySetGameMode(Carbon.Contracts.Common.Sidecar.GameMode mode) => false;

    /// <summary>Stops the ticks of the running local world, or starts them again (ADR-199); whether the line was sent.</summary>
    bool TrySetPaused(bool paused) => false;

    /// <summary>Gets the door of the running local world (ADR-203). Safe to read on any thread, every frame.</summary>
    LanStatus Lan => LanStatus.Closed;

    /// <summary>Asks the running local world to open to the local network, or to close; whether the line was sent.</summary>
    bool TrySetLanOpen(bool open) => false;

    /// <summary>Asks the running local world to send a guest out; whether the line was sent.</summary>
    bool TrySendOut(string guest) => false;
}
