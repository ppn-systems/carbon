// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Hud.Social;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>The three tabs of the auction window.</summary>
public enum AuctionTab
{
    /// <summary>Search and buy.</summary>
    Search,

    /// <summary>Own listings and selling.</summary>
    Mine,

    /// <summary>The claim box.</summary>
    Claims,
}

/// <summary>Client-only state of the auction window: tab, filters, what is typed, and what waits for a second click.</summary>
public sealed class AuctionViewState
{
    /// <summary>Longest name searched for.</summary>
    public const int NameLength = 32;

    /// <summary>Digits of the highest price.</summary>
    public const int PriceLength = 9;

    /// <summary>Gets the window's cached strings.</summary>
    public AuctionLabels Labels { get; } = new();

    /// <summary>Gets the name search box.</summary>
    public SocialTextInput Name { get; } = new(NameLength);

    /// <summary>Gets the price box of the sell panel.</summary>
    public SocialTextInput Price { get; } = new(PriceLength);

    /// <summary>Gets or sets the tab shown.</summary>
    public AuctionTab Tab { get; set; }

    /// <summary>Gets or sets the category filter, or <see cref="AuctionLimits.Any"/>.</summary>
    public byte Category { get; set; } = AuctionLimits.Any;

    /// <summary>Gets or sets the item tier filter, or <see cref="AuctionLimits.Any"/>.</summary>
    public byte Tier { get; set; } = AuctionLimits.Any;

    /// <summary>Gets or sets the order.</summary>
    public AuctionSort Sort { get; set; }

    /// <summary>Gets or sets the bag slot chosen to sell, or -1.</summary>
    public int SellSlot { get; set; } = -1;

    /// <summary>Gets or sets the fee of the typed price, or 0 while the price cannot be asked.</summary>
    public long SellFee { get; set; }

    /// <summary>Gets or sets the tax of the typed price.</summary>
    public long SellTax { get; set; }

    /// <summary>Gets or sets what the seller receives for the typed price.</summary>
    public long SellProceeds { get; set; }

    /// <summary>Gets or sets whether the sell button was clicked once: the fee is not refunded, so it takes two.</summary>
    public bool ConfirmSell { get; set; }

    /// <summary>Gets or sets the listing whose buy button was clicked once, or 0.</summary>
    public ulong ConfirmBuy { get; set; }

    /// <summary>Gets whether a text box has the keyboard.</summary>
    public bool IsCapturingText => this.Name.IsFocused || this.Price.IsFocused;

    /// <summary>Gets a number that changes whenever something the cached strings show has changed.</summary>
    public int Revision { get; private set; }

    /// <summary>Marks the cached strings as stale.</summary>
    public void Touch() => this.Revision++;

    /// <summary>Back to the first page of the search with nothing typed or pending.</summary>
    public void Reset()
    {
        this.Tab = AuctionTab.Search;
        this.Category = AuctionLimits.Any;
        this.Tier = AuctionLimits.Any;
        this.Sort = AuctionSort.EndingSoon;
        this.SellSlot = -1;
        this.SellFee = 0L;
        this.SellTax = 0L;
        this.SellProceeds = 0L;
        this.ConfirmSell = false;
        this.ConfirmBuy = 0UL;
        this.Name.IsFocused = false;
        this.Name.Clear();
        this.Price.IsFocused = false;
        this.Price.Clear();
        this.Touch();
    }
}
