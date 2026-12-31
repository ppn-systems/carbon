// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Lifecycle;

namespace Carbon.Abstractions.World;

/// <summary>
/// Role-segregated fixed-tick simulation loop and persistence flush port consumed by the hosted tick runner (ISP).
/// </summary>
public interface IWorldSimulationLoop
{
    /// <summary>Gets the fixed simulation tick rate in Hertz.</summary>
    ushort TickRate { get; }

    /// <summary>Gets the current monotonically increasing authoritative server tick.</summary>
    ulong CurrentTick { get; }

    /// <summary>Advances the authoritative simulation by one fixed tick and dispatches AoI snapshots.</summary>
    void StepFixedTick();

    /// <summary>Flushes dirty chunk deltas and active player character state to the configured stores.</summary>
    Task FlushDirtyPersistenceAsync(CancellationToken ct = default);

    /// <summary>Counts what a flush still has to write, one running now included.</summary>
    UnsavedWorldRows CountUnsaved();

    /// <summary>Completes every queued, unprocessed world command with a failure status (host shutdown, ADR-017 D4).</summary>
    void FailPendingCommands();

    /// <summary>
    /// Stops the world generator's background builds once no tick will run again (host shutdown, ADR-045 D10).
    /// </summary>
    /// <param name="timeout">How long to wait for running builds.</param>
    /// <returns><see langword="true"/> if every build finished within <paramref name="timeout"/>.</returns>
    bool StopBackgroundBuilds(TimeSpan timeout);
}
