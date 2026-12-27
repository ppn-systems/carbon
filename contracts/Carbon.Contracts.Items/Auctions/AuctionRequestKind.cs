// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Auctions;

/// <summary>What an auction request asks for (ADR-086). Values are stable on the wire.</summary>
public enum AuctionRequestKind : byte
{
    /// <summary>A page of listings.</summary>
    Query = 0,

    /// <summary>Put a bag stack up for sale.</summary>
    Create = 1,

    /// <summary>Buy a listing at its price.</summary>
    Buy = 2,

    /// <summary>Take an own listing down.</summary>
    Cancel = 3,

    /// <summary>Collect one entry of the claim box.</summary>
    Claim = 4,
}
