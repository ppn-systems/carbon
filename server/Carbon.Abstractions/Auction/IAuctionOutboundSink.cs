// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Auctions;

namespace Carbon.Abstractions.Auction;

/// <summary>Sends auction house packets.</summary>
public interface IAuctionOutboundSink
{
    /// <summary>Sends a page of listings.</summary>
    void SendListAuctionsReply(ulong connectionId, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs);

    /// <summary>Sends the recipient's listings and claim box.</summary>
    void SendOwnAuctionsChangedEvent(ulong connectionId, AuctionOwnView view);

    /// <summary>Sends the outcome of a request.</summary>
    void SendAuctionResultEvent(ulong connectionId, AuctionRequestKind request, AuctionResultCode result, long id);
}
