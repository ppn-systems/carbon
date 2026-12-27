// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Items.Auctions;

namespace Carbon.Abstractions.Auction;

/// <summary>The auction house as the packet handlers see it (ADR-086). Each call answers exactly once.</summary>
public interface IAuctionService
{
    /// <summary>Searches the listings, then pushes the sender's own status.</summary>
    ValueTask QueryAsync(ulong connectionId, AuctionFilter filter);

    /// <summary>Puts a bag stack up for sale.</summary>
    ValueTask CreateAsync(ulong connectionId, int bagSlot, ushort expectedItemId, int expectedQuantity, long price);

    /// <summary>Buys, cancels or claims.</summary>
    ValueTask CommandAsync(ulong connectionId, AuctionRequestKind action, long id, long price);
}
