// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Hud.Economy.Auction.Selling;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;

namespace Carbon.Desktop.Hud.Economy.Auction;

/// <summary>Client-only state of the auction window: tab, filters, what is typed, and what waits for a second click.</summary>
public sealed class AuctionViewState
{
    /// <summary>Longest name searched for.</summary>
    public const int NameLength = 32;

    /// <summary>Digits of the highest price.</summary>
    public const int MaxDigits = 9;

    internal AuctionLabels Labels { get; } = new();

    /// <summary>Gets the name search box.</summary>
    public TextFieldBuffer Name { get; } = new(NameLength);

    /// <summary>Gets the price box of the sell panel.</summary>
    public TextFieldBuffer Price { get; } = new(MaxDigits, TextLetters.Digits);

    /// <summary>Gets or sets the tab shown.</summary>
    public AuctionTab Tab { get; set; }

    /// <summary>Gets or sets the category filter, or <see cref="AuctionLimits.Any"/>.</summary>
    public ItemCategory Category { get; set; }

    /// <summary>Gets or sets the item tier filter, or <see cref="AuctionLimits.Any"/>.</summary>
    public byte Tier { get; set; } = AuctionLimits.Any;

    /// <summary>Gets or sets the order.</summary>
    public AuctionSort Sort { get; set; }

    /// <summary>Gets or sets the listing of the search page shown in the pane, or 0 for the first.</summary>
    public ulong Chosen { get; set; }

    /// <summary>Gets or sets the own listing shown in the pane, or 0 while the pane holds the sale.</summary>
    public ulong ChosenOwn { get; set; }

    /// <summary>Gets or sets the filter whose list is open.</summary>
    public AuctionFilter Open { get; set; }

    /// <summary>Gets or sets the marked choice of the open list.</summary>
    public int Highlight { get; set; }

    /// <summary>Gets the rows of the claim box in view.</summary>
    internal ScrollRange ClaimRows { get; } = new();

    /// <summary>Gets the claim box's scroll bar.</summary>
    internal UiScrollBar ClaimBar { get; } = new();

    internal AuctionDone Done { get; } = new();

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

    /// <summary>Gets or sets the own listing whose cancel button was clicked once, or 0.</summary>
    public ulong ConfirmCancel { get; set; }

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
        this.Category = ItemCategory.None;
        this.Tier = AuctionLimits.Any;
        this.Sort = AuctionSort.EndingSoon;
        this.SellSlot = -1;
        this.Chosen = 0UL;
        this.ChosenOwn = 0UL;
        this.Open = AuctionFilter.None;
        this.Highlight = 0;
        _ = this.ClaimRows.MoveTo(0);
        this.ClaimBar.Release();
        this.Done.Clear();
        this.SellFee = 0L;
        this.SellTax = 0L;
        this.SellProceeds = 0L;
        this.ConfirmSell = false;
        this.ConfirmBuy = 0UL;
        this.ConfirmCancel = 0UL;
        this.Name.IsFocused = false;
        this.Name.Clear();
        this.Price.IsFocused = false;
        this.Price.Clear();
        this.Touch();
    }
}
