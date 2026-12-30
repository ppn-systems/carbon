// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Contracts.Items.Auctions;

namespace Carbon.Abstractions.Auction;

/// <summary>Everything one auction step changes, saved in one transaction (ADR-086 D7).</summary>
/// <param name="OperationId">Unique id; tells a lost commit answer apart from a failed commit.</param>
/// <param name="Kind">Create, Buy, Cancel or Claim.</param>
/// <param name="Character">The acting character after the step; <see langword="null"/> for a cancel, which changes neither bag nor wallet.</param>
/// <param name="Listing">The listing: the new one for a create, the one the player saw for the rest.</param>
/// <param name="ActorId">The acting character.</param>
/// <param name="ActorAccount">The acting account.</param>
/// <param name="SellerProceeds">For a buy: the gold that goes to the seller's claim box.</param>
/// <param name="MaxListings">For a create: active listings one character may have.</param>
/// <param name="NowUnixMs">Time of the step.</param>
public sealed record AuctionCommit(
    Guid OperationId,
    AuctionRequestKind Kind,
    CharacterRecord? Character,
    AuctionListingRecord Listing,
    Guid ActorId,
    Guid ActorAccount,
    long SellerProceeds,
    int MaxListings,
    long NowUnixMs);
