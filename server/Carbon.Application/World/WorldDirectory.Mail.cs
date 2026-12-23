// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.World;

namespace Carbon.Application.World;

// Mail (ADR-110): a request runs in the sender's world and finishes in the world that prepared it.
public sealed partial class WorldDirectory : IMailWorld
{
    /// <inheritdoc/>
    public ValueTask PrepareMailAsync(MailTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return this.ResolveForConnection(ticket.ConnectionId).PrepareMailAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteMailAsync(MailTicket ticket, bool committed)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return ticket.Origin is AuthoritativeWorld world ? world.CompleteMailAsync(ticket, committed) : ValueTask.CompletedTask;
    }
}
