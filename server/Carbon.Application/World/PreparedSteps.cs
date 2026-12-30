// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Lifecycle;

namespace Carbon.Application.World;

/// <summary>A prepared step runs in the sender's world and finishes in the world that prepared it.</summary>
/// <param name="senderWorld">The port of the world a connection plays in.</param>
internal sealed class PreparedSteps<TTicket>(Func<ulong, IPreparedStepWorld<TTicket>> senderWorld) : IPreparedStepWorld<TTicket>
    where TTicket : class, IPreparedTicket<TTicket>
{
    /// <inheritdoc/>
    public ValueTask PrepareAsync(TTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return senderWorld(ticket.ConnectionId).PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteAsync(TTicket ticket, bool committed)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return ticket.Origin?.CompleteAsync(ticket, committed) ?? ValueTask.CompletedTask;
    }
}
