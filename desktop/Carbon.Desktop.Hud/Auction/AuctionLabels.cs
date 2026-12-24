// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>
/// The auction window's strings, built when the pushed contents, the window's own state or the language changes, so that
/// drawing an unchanged window allocates nothing.
/// </summary>
public sealed class AuctionLabels
{
    private const float SearchNameWidth = 232f;
    private const float SellerWidth = 108f;
    private AuctionContents? _contents;
    private int _revision = -1;
    private int _version;
    private long _gold = -1L;
    private int _goldVersion;

    /// <summary>Gets the search rows.</summary>
    public AuctionRow[] Found { get; private set; } = [];

    /// <summary>Gets the own listing rows.</summary>
    public AuctionRow[] Mine { get; private set; } = [];

    /// <summary>Gets the claim box rows.</summary>
    public AuctionRow[] Claims { get; private set; } = [];

    /// <summary>Gets the page line.</summary>
    public string Page { get; private set; } = string.Empty;

    /// <summary>Gets the category button.</summary>
    public string Category { get; private set; } = string.Empty;

    /// <summary>Gets the tier button.</summary>
    public string Tier { get; private set; } = string.Empty;

    /// <summary>Gets the order button.</summary>
    public string Sort { get; private set; } = string.Empty;

    /// <summary>Gets the line above the own listings.</summary>
    public string MineHeader { get; private set; } = string.Empty;

    /// <summary>Gets the name of the item chosen to sell.</summary>
    public string Chosen { get; private set; } = string.Empty;

    /// <summary>Gets the fee line of the sell panel.</summary>
    public string Fee { get; private set; } = string.Empty;

    /// <summary>Gets the tax line.</summary>
    public string Tax { get; private set; } = string.Empty;

    /// <summary>Gets the line saying what the seller receives.</summary>
    public string Proceeds { get; private set; } = string.Empty;

    /// <summary>Gets the line saying how much gold the player has.</summary>
    public string Wallet { get; private set; } = string.Empty;

    /// <summary>Rebuilds the gold line when the amount or the language changes.</summary>
    /// <param name="gold">The player's gold.</param>
    public void RefreshWallet(long gold)
    {
        int version = GameText.Current.Version;
        if (_gold != gold || _goldVersion != version)
        {
            _gold = gold;
            _goldVersion = version;
            this.Wallet = GameText.Format("auction.wallet", new TextArg("gold", AuctionText.Gold(gold)));
        }
    }

    /// <summary>Rebuilds the strings when something they show has changed.</summary>
    /// <param name="contents">What the server pushed.</param>
    /// <param name="view">The window's own state.</param>
    /// <param name="inventory">Names the items.</param>
    /// <param name="chosenItem">Item in the chosen bag slot, or 0.</param>
    /// <param name="font">Font the names are cut to fit, or <see langword="null"/> to leave them whole.</param>
    public void Refresh(AuctionContents contents, AuctionViewState view, IWorldInventoryView inventory, uint chosenItem, BitmapFont? font)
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

        this.Found = new AuctionRow[Math.Min(contents.Found.Count, AuctionLimits.PageSize)];
        for (int i = 0; i < this.Found.Length; i++)
        {
            this.Found[i] = Line(contents.Found[i], inventory, font, SearchNameWidth);
        }

        this.Mine = new AuctionRow[Math.Min(contents.Mine.Count, AuctionLayout.MineRows)];
        for (int i = 0; i < this.Mine.Length; i++)
        {
            this.Mine[i] = Line(contents.Mine[i], inventory, font, SearchNameWidth);
        }

        this.Claims = new AuctionRow[Math.Min(contents.Claims.Count, AuctionLimits.MaxClaimsShown)];
        for (int i = 0; i < this.Claims.Length; i++)
        {
            this.Claims[i] = Line(contents.Claims[i], inventory, font, SearchNameWidth);
        }

        int pages = Math.Max(1, (contents.Total + AuctionLimits.PageSize - 1) / AuctionLimits.PageSize);
        this.Page = GameText.Format(
            "auction.page", new TextArg("page", contents.Page + 1), new TextArg("pages", pages), new TextArg("total", contents.Total));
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
        this.Chosen = chosenItem == 0u ? GameText.Get("auction.sell.pick") : Cut(font, inventory.Items.GetDisplayName(chosenItem), 264f);

        bool priced = view.SellFee > 0L || view.SellProceeds > 0L;
        this.Fee = priced
            ? GameText.Format("auction.sell.fee", new TextArg("gold", AuctionText.Gold(view.SellFee)))
            : GameText.Format("auction.sell.fee_rate", new TextArg("percent", contents.Terms.FeePercent));
        this.Tax = priced
            ? GameText.Format("auction.sell.tax", new TextArg("gold", AuctionText.Gold(view.SellTax)))
            : GameText.Format("auction.sell.tax_rate", new TextArg("percent", contents.Terms.TaxPercent));
        this.Proceeds = priced
            ? GameText.Format("auction.sell.proceeds", new TextArg("gold", AuctionText.Gold(view.SellProceeds)))
            : string.Empty;
    }

    private static AuctionRow Line(in AuctionEntry entry, IWorldInventoryView inventory, BitmapFont? font, float width)
    {
        string item;
        if (entry.Item.IsEmpty)
        {
            item = GameText.Format("auction.gold", new TextArg("gold", AuctionText.Gold(entry.Gold)));
        }
        else
        {
            item = inventory.Items.GetDisplayName(entry.Item.ItemId);
            if (entry.Item.UpgradeLevel > 0)
            {
                item = $"{item} +{entry.Item.UpgradeLevel.ToString(CultureInfo.InvariantCulture)}";
            }

            if (entry.Item.Quantity > 1)
            {
                item = $"{item} x{entry.Item.Quantity.ToString(CultureInfo.InvariantCulture)}";
            }
        }

        return new AuctionRow(
            Cut(font, item, width),
            Cut(font, entry.Seller, SellerWidth),
            entry.SecondsLeft > 0 ? DurationTextFormatter.Format(entry.SecondsLeft) : string.Empty,
            entry.Item.IsEmpty ? string.Empty : AuctionText.Gold(entry.Gold));
    }

    private static string Cut(BitmapFont? font, string text, float width) =>
        font is null || text.Length == 0 ? text : NineSliceUiSkin.TruncateToWidth(font, text, width, 1f);
}
