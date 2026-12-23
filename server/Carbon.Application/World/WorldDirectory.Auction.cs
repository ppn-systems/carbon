// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.World;

namespace Carbon.Application.World;

// The auction house (ADR-086): a request runs in the sender's world and finishes in the world that prepared it.
public sealed partial class WorldDirectory : IAuctionWorld
{
    /// <inheritdoc/>
    public ValueTask PrepareAuctionAsync(AuctionTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return this.ResolveForConnection(ticket.ConnectionId).PrepareAuctionAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteAuctionAsync(AuctionTicket ticket, bool committed)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return ticket.Origin is AuthoritativeWorld world ? world.CompleteAuctionAsync(ticket, committed) : ValueTask.CompletedTask;
    }
}
