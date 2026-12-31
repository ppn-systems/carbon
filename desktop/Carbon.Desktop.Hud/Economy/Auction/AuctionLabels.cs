// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Auction;

/// <summary>
/// The auction window's strings, built when the pushed contents, the window's own state or the language changes, so that
/// drawing an unchanged window allocates nothing.
/// </summary>
internal sealed class AuctionLabels
{
    private AuctionContents? _contents;
    private int _revision = -1;
    private int _version;

    public AuctionRow[] Found { get; private set; } = [];

    public AuctionRow[] Mine { get; private set; } = [];

    public AuctionRow[] Claims { get; private set; } = [];

    /// <summary>How many listings the search found.</summary>
    public string Total { get; private set; } = string.Empty;

    public string Category { get; private set; } = string.Empty;

    public string Tier { get; private set; } = string.Empty;

    public string Sort { get; private set; } = string.Empty;

    /// <summary>The choices of the open list.</summary>
    public string[] Choices { get; private set; } = [];

    /// <summary>The line above the own listings.</summary>
    public string MineHeader { get; private set; } = string.Empty;

    /// <summary>The listing fee: its amount once a price is typed, otherwise its rate.</summary>
    public string FeeRate { get; private set; } = string.Empty;

    public string TaxRate { get; private set; } = string.Empty;

    /// <summary>Rebuilds the strings when something they show has changed.</summary>
    /// <param name="contents">What the server pushed.</param>
    /// <param name="view">The window's own state.</param>
    /// <param name="inventory">Names the items.</param>
    public void Refresh(AuctionContents contents, AuctionViewState view, IWorldInventoryView inventory)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(inventory);
        int version = GameText.Current.Version;
        if (ReferenceEquals(_contents, contents) && _revision == view.Revision && _version == version)
        {
            return;
        }

        _contents = contents;
        _revision = view.Revision;
        _version = version;

        this.Found = Rows(contents.Found, AuctionLimits.PageSize, inventory, seller: true);
        this.Mine = Rows(contents.Mine, AuctionLayout.MineRows, inventory, seller: false);
        this.Claims = Rows(contents.Claims, AuctionLimits.MaxClaimsShown, inventory, seller: false);
        this.Total = GameText.Format("auction.total", new TextArg("total", contents.Total));
        this.Category = AuctionText.Category(view.Category);
        this.Tier = view.Tier == AuctionLimits.Any
            ? GameText.Get("auction.filter.any_tier")
            : GameText.Format("tooltip.tier", new TextArg("tier", view.Tier));
        this.Sort = AuctionFilterChoices.Label(AuctionFilter.Sort, (int)view.Sort);
        string[] choices = new string[AuctionFilterChoices.Count(view.Open)];
        for (int i = 0; i < choices.Length; i++)
        {
            choices[i] = AuctionFilterChoices.Label(view.Open, i);
        }

        this.Choices = choices;
        this.MineHeader = GameText.Format(
            "auction.mine.header", new TextArg("count", contents.Mine.Count), new TextArg("max", contents.Terms.MaxListings));
        this.FeeRate = GameText.Numbers.Percent(contents.Terms.FeePercent, 0);
        this.TaxRate = GameText.Numbers.Percent(contents.Terms.TaxPercent, 0);
    }

    /// <summary>Gets the name of a stack, with its level.</summary>
    public static string Name(IWorldInventoryView inventory, in ItemSlot item)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        string name = inventory.Items.GetDisplayName(item.ItemId);
        return item.UpgradeLevel > 0
            ? GameText.Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", item.UpgradeLevel))
            : name;
    }

    /// <summary>Gets the name of a stack with how many of it there are.</summary>
    public static string Counted(IWorldInventoryView inventory, in ItemSlot item) => item.Quantity > 1
        ? Name(inventory, in item) + " x" + GameText.Numbers.Quantity(item.Quantity)
        : Name(inventory, in item);

    private static AuctionRow[] Rows(IReadOnlyList<AuctionEntry> entries, int most, IWorldInventoryView inventory, bool seller)
    {
        AuctionRow[] rows = new AuctionRow[Math.Min(entries.Count, most)];
        for (int i = 0; i < rows.Length; i++)
        {
            AuctionEntry entry = entries[i];
            string time = entry.SecondsLeft > 0 ? DurationTextFormatter.Format(entry.SecondsLeft) : string.Empty;

            // The time leads, so that a long name is what a narrow line cuts.
            string second = !seller || entry.Seller.Length == 0 ? time
                : time.Length == 0 ? entry.Seller
                : time + " · " + entry.Seller;
            rows[i] = entry.Item.IsEmpty
                ? new AuctionRow(GameText.Format("auction.gold", new TextArg("gold", entry.Gold)), second, 0L)
                : new AuctionRow(Counted(inventory, entry.Item), second, entry.Gold);
        }

        return rows;
    }
}
