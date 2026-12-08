// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>One side's offer in a trade (ADR-059).</summary>
internal sealed class PlayerTradeOfferBook
{
    /// <summary>Gets or sets the gold offered.</summary>
    public long Gold { get; set; }

    /// <summary>Gets the offered lines: bag slot and the item as it was when offered, with the offered quantity.</summary>
    public List<PlayerTradeLine> Lines { get; } = new(PlayerTradeService.MaxLines);
}
