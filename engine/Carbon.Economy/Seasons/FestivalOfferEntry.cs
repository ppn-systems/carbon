// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Seasons;

/// <summary>One offer of <c>festival.json</c>.</summary>
public sealed class FestivalOfferEntry
{
    /// <summary>Gets or sets the item code of the goods.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets the price in tokens.</summary>
    public int Tokens { get; set; }
}
