// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions;

namespace Carbon.Desktop.Abstractions.Auction;

/// <summary>One answer from the server.</summary>
/// <param name="Request">What was asked.</param>
/// <param name="Result">How it went.</param>
public readonly record struct AuctionReply(AuctionRequestKind Request, AuctionResultCode Result);
