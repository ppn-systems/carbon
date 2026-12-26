// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Sinks;

namespace Carbon.Application.World.Replication;

/// <summary>
/// Double-buffered outbound replication queue (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>). The tick
/// stages messages into <see cref="Pending"/> under the world lock; <see cref="Swap"/> hands them to the dispatch side,
/// and <see cref="Dispatch"/> sends them through the <see cref="WorldSinks"/> after the lock is released, in a
/// fixed order. No allocations in steady state.
/// </summary>
internal sealed class OutboundTickBuffer
{
    private OutboundBatch _pending = new();
    private OutboundBatch _dispatching = new();

    /// <summary>Gets the batch the current tick writes into (only under the world lock).</summary>
    public OutboundBatch Pending => _pending;

    /// <summary>Hands the staged batch to the dispatch side and starts an empty one. Call under the world lock.</summary>
    public void Swap()
    {
        (_pending, _dispatching) = (_dispatching, _pending);
        _pending.Clear();
    }

    /// <summary>Sends the swapped batch through <paramref name="sinks"/>, then clears it. Call after the world lock is released.</summary>
    public void Dispatch(WorldSinks sinks)
    {
        ArgumentNullException.ThrowIfNull(sinks);
        _dispatching.Send(sinks);
        _dispatching.Clear();
    }
}
