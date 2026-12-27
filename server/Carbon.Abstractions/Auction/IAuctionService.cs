// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.Auction;

/// <summary>The auction house as the packet handlers see it (ADR-086). Each call answers exactly once.</summary>
public interface IAuctionService
{
    /// <summary>Searches the listings, then pushes the sender's own status.</summary>
    ValueTask QueryAsync(ulong connectionId, AuctionFilter filter);

    /// <summary>Puts a bag stack up for sale.</summary>
    ValueTask CreateAsync(ulong connectionId, int bagSlot, ushort expectedItemId, int expectedQuantity, long price);

    /// <summary>Buys a listing at the price the window showed.</summary>
    ValueTask BuyAsync(ulong connectionId, long listingId, long price);

    /// <summary>Takes the seller's own listing back.</summary>
    ValueTask CancelAsync(ulong connectionId, long listingId);

    /// <summary>Takes what an entry of the claim box holds.</summary>
    ValueTask ClaimAsync(ulong connectionId, long claimId);
}
