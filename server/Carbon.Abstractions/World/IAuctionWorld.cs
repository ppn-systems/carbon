// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Auction;

namespace Carbon.Abstractions.World;

/// <summary>
/// The world half of an auction step (ADR-086 D7): both calls run on the tick. Between them the character's saves are held,
/// so nothing but the auction transaction writes it.
/// </summary>
public interface IAuctionWorld
{
    /// <summary>Identifies the sender, checks the request, applies what leaves them and builds the record to commit.</summary>
    ValueTask PrepareAuctionAsync(AuctionTicket ticket);

    /// <summary>Releases the hold: gives the player what the commit moved to them, or returns what did not move.</summary>
    ValueTask CompleteAuctionAsync(AuctionTicket ticket, bool committed);
}
