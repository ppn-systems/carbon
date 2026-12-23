// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Auction;

/// <summary>
/// The auction house (ADR-086): sends the player's intent and keeps what the server pushed while the window is wanted.
/// Every rule is the server's.
/// </summary>
public interface IAuctionSession
{
    /// <summary>Gets what the open window shows, or <see langword="null"/>.</summary>
    AuctionContents? Active { get; }

    /// <summary>Asks to open the house at the auctioneer.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryOpen();

    /// <summary>Stops showing the house; later pushes are ignored.</summary>
    void Close();

    /// <summary>Searches; the same search runs again after a buy, a cancel or a new listing.</summary>
    /// <param name="search">The search.</param>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TrySearch(AuctionSearch search);

    /// <summary>Puts a bag stack up for sale.</summary>
    /// <param name="bagSlot">Bag slot.</param>
    /// <param name="itemId">Item the player saw there.</param>
    /// <param name="quantity">Quantity the player saw there.</param>
    /// <param name="price">Price of the whole stack.</param>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryCreate(ushort bagSlot, ushort itemId, int quantity, long price);

    /// <summary>Buys a listing at the price the player saw.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryBuy(ulong listingId, long price);

    /// <summary>Takes an own listing down.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryCancel(ulong listingId);

    /// <summary>Takes one claim from the claim box.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryClaim(ulong claimId);

    /// <summary>Gets the newest answer to a change or a refusal, once.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns><see langword="true"/> when there was one.</returns>
    bool TryTakeReply(out AuctionReply reply);
}
