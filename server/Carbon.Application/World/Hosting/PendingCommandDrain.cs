// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Core;

namespace Carbon.Application.World.Hosting;

/// <summary>Drains and closes pending command queues and in-flight commits on host shutdown (ADR-017 D4).</summary>
/// <param name="gate">The world lock.</param>
/// <param name="parts">What closes, in the order it is told.</param>
internal sealed class PendingCommandDrain(Lock gate, IClosesWithWorld[] parts)
{
    /// <summary>Completes every queued command and pending commit with a shutdown failure.</summary>
    public void FailAll()
    {
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i].FailPending();
        }

        lock (gate)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].CloseLocked();
            }
        }
    }
}
