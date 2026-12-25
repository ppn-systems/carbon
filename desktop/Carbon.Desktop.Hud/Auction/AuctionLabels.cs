// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Auction;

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

    /// <summary>The line above the own listings.</summary>
    public string MineHeader { get; private set; } = string.Empty;

    /// <summary>The name of the item chosen to sell, or what to do while none is.</summary>
    public string Chosen { get; private set; } = string.Empty;

    /// <summary>The listing fee: its amount once a price is typed, otherwise its rate.</summary>
    public string FeeRate { get; private set; } = string.Empty;

    public string TaxRate { get; private set; } = string.Empty;

    /// <summary>Rebuilds the strings when something they show has changed.</summary>
    /// <param name="contents">What the server pushed.</param>
    /// <param name="view">The window's own state.</param>
    /// <param name="inventory">Names the items.</param>
    /// <param name="chosen">The stack in the chosen bag slot, or empty.</param>
    /// <param name="font">Font the names are cut to fit, or <see langword="null"/> to leave them whole.</param>
    public void Refresh(AuctionContents contents, AuctionViewState view, IWorldInventoryView inventory, in ItemSlot chosen, BitmapFont? font)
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

        this.Found = Rows(contents.Found, AuctionLimits.PageSize, inventory, font, AuctionLayout.NameWidth);
        this.Mine = Rows(contents.Mine, AuctionLayout.MineRows, inventory, font, AuctionLayout.NameWidth);
        this.Claims = Rows(contents.Claims, AuctionLimits.MaxClaimsShown, inventory, font, 196f);
        this.Total = GameText.Format("auction.total", new TextArg("total", contents.Total));
        this.Category = AuctionText.Category(view.Category == AuctionLimits.Any ? (byte)0 : view.Category);
        this.Tier = view.Tier == AuctionLimits.Any
            ? GameText.Get("auction.filter.any_tier")
            : GameText.Format("tooltip.tier", new TextArg("tier", view.Tier.ToString(CultureInfo.InvariantCulture)));
        this.Sort = GameText.Get(view.Sort switch
        {
            AuctionSort.PriceAscending => "auction.sort.price_ascending",
            AuctionSort.PriceDescending => "auction.sort.price_descending",
            AuctionSort.EndingSoon or _ => "auction.sort.ending_soon",
        });
        this.MineHeader = GameText.Format(
            "auction.mine.header", new TextArg("count", contents.Mine.Count), new TextArg("max", contents.Terms.MaxListings));
        this.Chosen = chosen.IsEmpty
            ? GameText.Get("auction.sell.pick")
            : Cut(font, Name(inventory, in chosen), 168f);
        this.FeeRate = contents.Terms.FeePercent.ToString(CultureInfo.InvariantCulture) + "%";
        this.TaxRate = contents.Terms.TaxPercent.ToString(CultureInfo.InvariantCulture) + "%";
    }

    private static AuctionRow[] Rows(IReadOnlyList<AuctionEntry> entries, int most, IWorldInventoryView inventory, BitmapFont? font, float width)
    {
        AuctionRow[] rows = new AuctionRow[Math.Min(entries.Count, most)];
        Span<char> gold = stackalloc char[32];
        for (int i = 0; i < rows.Length; i++)
        {
            AuctionEntry entry = entries[i];
            string item = entry.Item.IsEmpty
                ? GameText.Format("auction.gold", new TextArg("gold", new string(MoneyText.Format(entry.Gold, gold))))
                : Name(inventory, entry.Item);
            rows[i] = new AuctionRow(
                Cut(font, item, width),
                entry.Item.Quantity > 1 ? "x" + entry.Item.Quantity.ToString(CultureInfo.InvariantCulture) : string.Empty,
                Cut(font, entry.Seller, AuctionLayout.SellerWidth, UiMetrics.CaptionScale),
                entry.SecondsLeft > 0 ? DurationTextFormatter.Format(entry.SecondsLeft) : string.Empty,
                entry.Item.IsEmpty ? 0L : entry.Gold);
        }

        return rows;
    }

    private static string Name(IWorldInventoryView inventory, in ItemSlot item)
    {
        string name = inventory.Items.GetDisplayName(item.ItemId);
        return item.UpgradeLevel > 0
            ? GameText.Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", item.UpgradeLevel))
            : name;
    }

    private static string Cut(BitmapFont? font, string text, float width, float scale = UiMetrics.BodyScale) =>
        font is null || text.Length == 0 ? text : NineSliceUiSkin.TruncateToWidth(font, text, width, scale);
}
