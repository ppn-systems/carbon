// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;

namespace Carbon.Application.World;

// The guild vault (ADR-085): a request runs in the sender's world and finishes in the world that prepared it.
public sealed partial class WorldDirectory : IGuildVaultWorld
{
    /// <inheritdoc/>
    public ValueTask PrepareVaultAsync(GuildVaultTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return this.ResolveForConnection(ticket.ConnectionId).PrepareVaultAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteVaultAsync(GuildVaultTicket ticket, bool committed)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return ticket.Origin is AuthoritativeWorld world ? world.CompleteVaultAsync(ticket, committed) : ValueTask.CompletedTask;
    }
}
