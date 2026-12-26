// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Windows;
using Carbon.Economy.Auction;
using Carbon.Economy.Config;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>The mouse and the typing in the auction window (ADR-086): clicks and typed words become requests.</summary>
/// <param name="window">The auction window.</param>
/// <param name="toasts">Where a refusal is said.</param>
/// <param name="time">The clock the questions are asked by.</param>
internal sealed class AuctionClicks(AuctionWindow window, ToastFeedWidget toasts, TimeProvider time)
{
    private const byte HighestTier = 6;

    private readonly AskFirst<(AuctionTarget Action, ulong Id, long Gold, int Slot, int Quantity)> _ask = new();
    private IWorldSession? _session;

    private AuctionViewState View => window.View;

    private IWorldSession Session => _session ?? throw new InvalidOperationException("The auction window has not followed a session.");

    /// <summary>
    /// Takes the session the requests go to, and listens to the typed boxes once: typing in the name box searches again,
    /// typing a price prices the letter again.
    /// </summary>
    public void Follow(IWorldSession session)
    {
        if (_session is null)
        {
            this.View.Name.Typed += this.SearchFromFirstPage;
            this.View.Price.Typed += this.Reprice;
        }

        _session = session;
    }

    /// <summary>Handles the pointer and the wheel over the open window, once a frame.</summary>
    public void Handle(AuctionContents contents, in HudWindowInput input)
    {
        if (this.View.Tab == AuctionTab.Search && input.Wheel != 0)
        {
            this.Turn(contents, Math.Sign(input.Wheel));
        }

        if (!input.LeftPressed)
        {
            return;
        }

        AuctionLayout layout = AuctionLayout.For(input.ViewportWidth, input.ViewportHeight);
        AuctionTarget target = layout.HitTest(input.Mouse, this.View.Tab, out int index);
        if (target == AuctionTarget.Close || !layout.Window.Contains(input.Mouse))
        {
            window.Show(null);
            return;
        }

        this.Press(contents, target, index);
    }

    private void Press(AuctionContents contents, AuctionTarget target, int index)
    {
        ulong confirmingBuy = this.View.ConfirmBuy;
        bool confirmingSell = this.View.ConfirmSell;
        ulong confirmingCancel = this.View.ConfirmCancel;
        if (confirmingBuy == 0UL && !confirmingSell && confirmingCancel == 0UL)
        {
            // The window dropped its question (another click, a new price): the next one starts over.
            _ask.Reset();
        }

        this.View.ConfirmCancel = 0UL;
        this.View.ConfirmBuy = 0UL;
        this.View.ConfirmSell = false;
        this.View.Name.IsFocused = target == AuctionTarget.Name;
        this.View.Price.IsFocused = target == AuctionTarget.Price;

        switch (target)
        {
            case AuctionTarget.Tab:
                this.View.Tab = (AuctionTab)index;
                break;
            case AuctionTarget.Category:
                this.View.Category = this.View.Category == AuctionLimits.Any
                    ? (byte)ItemCategory.Resource
                    : this.View.Category >= (byte)ItemCategory.Quest ? AuctionLimits.Any : (byte)(this.View.Category + 1);
                this.SearchFromFirstPage();
                break;
            case AuctionTarget.Tier:
                this.View.Tier = this.View.Tier == AuctionLimits.Any
                    ? (byte)0
                    : this.View.Tier >= HighestTier ? AuctionLimits.Any : (byte)(this.View.Tier + 1);
                this.SearchFromFirstPage();
                break;
            case AuctionTarget.Sort:
                this.View.Sort = this.View.Sort >= AuctionSort.PriceDescending ? AuctionSort.EndingSoon : this.View.Sort + 1;
                this.SearchFromFirstPage();
                break;
            case AuctionTarget.Previous:
                this.Turn(contents, -1);
                break;
            case AuctionTarget.Next:
                this.Turn(contents, 1);
                break;
            case AuctionTarget.Buy when index < contents.Found.Count && !contents.Found[index].Own:
                AuctionEntry found = contents.Found[index];

                if (found.Gold > this.Session.LocalPlayerGold)
                {
                    toasts.Push(GameText.Get("auction.error.not_enough_gold"), NoticeTone.Warning);
                    break;
                }

                // Gold leaves the wallet for good: the first click asks, the second buys, at the price on screen.
                if (this.Confirmed((AuctionTarget.Buy, found.Id, found.Gold, 0, 0)))
                {
                    _ = this.Session.Auction.TryBuy(found.Id, found.Gold);
                }
                else
                {
                    this.View.ConfirmBuy = found.Id;
                }

                break;
            case AuctionTarget.Cancel when index < contents.Mine.Count:
                // The listing fee is not given back: the first click asks, the second cancels.
                if (this.Confirmed((AuctionTarget.Cancel, contents.Mine[index].Id, 0L, 0, 0)))
                {
                    _ = this.Session.Auction.TryCancel(contents.Mine[index].Id);
                }
                else
                {
                    this.View.ConfirmCancel = contents.Mine[index].Id;
                }

                break;
            case AuctionTarget.BagSlot when !BagSlots.Read(this.Session, index).IsEmpty:
                this.View.SellSlot = index;
                break;
            case AuctionTarget.Sell:
                this.Sell(contents);
                break;
            case AuctionTarget.Claim when index < contents.Claims.Count:
                _ = this.Session.Auction.TryClaim(contents.Claims[index].Id);
                break;
            case AuctionTarget.None:
            case AuctionTarget.Close:
            case AuctionTarget.Name:
            case AuctionTarget.Price:
            case AuctionTarget.Buy:
            case AuctionTarget.Cancel:
            case AuctionTarget.BagSlot:
            case AuctionTarget.Claim:
            default:
                break;
        }

        this.View.Touch();
    }

    private bool Confirmed((AuctionTarget Action, ulong Id, long Gold, int Slot, int Quantity) subject) =>
        _ask.Press(subject, time.GetElapsedTime(0).TotalSeconds);

    private void Sell(AuctionContents contents)
    {
        ItemSlot item = this.View.SellSlot < 0 ? ItemSlot.Empty : BagSlots.Read(this.Session, this.View.SellSlot);
        // The button is disabled, with the reason beside it, until the sale can be listed.
        if (AuctionSale.Check(in item, this.View.Price.Text, contents.Terms) != AuctionSaleState.Ready)
        {
            return;
        }

        long price = AuctionSale.Price(this.View.Price.Text);

        // The window shows fee, tax and proceeds; only the second click lists.
        if (!this.Confirmed((AuctionTarget.Sell, item.ItemId, price, this.View.SellSlot, item.Quantity)))
        {
            this.View.ConfirmSell = true;
            return;
        }

        if (this.Session.Auction.TryCreate((ushort)this.View.SellSlot, (ushort)item.ItemId, item.Quantity, price))
        {
            this.View.SellSlot = -1;
            this.View.Price.Clear();
            this.Reprice();
        }
    }

    private void Reprice()
    {
        this.View.ConfirmSell = false;
        this.View.SellFee = 0L;
        this.View.SellTax = 0L;
        this.View.SellProceeds = 0L;
        long price = AuctionSale.Price(this.View.Price.Text);
        if (window.Content is { } contents && price >= contents.Terms.MinPrice && price <= contents.Terms.MaxPrice)
        {
            // The server's arithmetic on the server's terms, so the window shows what will be charged.
            AuctionConfig terms = new() { FeePercent = contents.Terms.FeePercent, TaxPercent = contents.Terms.TaxPercent, MinFee = contents.Terms.MinFee };
            this.View.SellFee = AuctionRules.Fee(terms, price);
            this.View.SellTax = AuctionRules.Tax(terms, price);
            this.View.SellProceeds = AuctionRules.Proceeds(terms, price);
        }

        this.View.Touch();
    }

    private void Turn(AuctionContents contents, int step)
    {
        int last = Math.Max(0, (contents.Total - 1) / AuctionLimits.PageSize);
        int page = Math.Clamp(contents.Page + step, 0, last);
        if (page != contents.Page)
        {
            this.Search((ushort)page);
        }
    }

    private void SearchFromFirstPage()
    {
        this.View.Touch();
        this.Search(0);
    }

    private void Search(ushort page) =>
        _ = this.Session.Auction.TrySearch(new AuctionSearch(page, this.View.Category, this.View.Tier, this.View.Sort, this.Matching(this.View.Name.Text)));

    // Names are the client's language, so the client turns the typed words into item ids; id 0 matches nothing.
    private IReadOnlyList<ushort> Matching(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        List<ushort> ids = new(AuctionLimits.MaxSearchItemIds);
        CompareInfo compare = CultureInfo.InvariantCulture.CompareInfo;
        foreach (ItemCatalogEntry item in this.Session.Items.Rules.ItemCatalog.All)
        {
            if (item.Id <= ushort.MaxValue &&
                compare.IndexOf(this.Session.Items.GetDisplayName(item.Id), text.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
            {
                ids.Add((ushort)item.Id);
                if (ids.Count == AuctionLimits.MaxSearchItemIds)
                {
                    break;
                }
            }
        }

        return ids.Count == 0 ? [0] : ids;
    }
}
