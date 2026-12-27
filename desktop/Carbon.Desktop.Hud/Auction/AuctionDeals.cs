// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Economy.Auction;
using Carbon.Economy.Config;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>
/// Buying, listing and taking down (ADR-086): each spends something that does not come back, so the first press asks and
/// the second does it.
/// </summary>
/// <param name="view">The window's own state.</param>
/// <param name="toasts">Where a refusal is said.</param>
/// <param name="time">The clock the questions are asked by.</param>
internal sealed class AuctionDeals(AuctionViewState view, ToastFeedWidget toasts, TimeProvider time)
{
    private readonly AskFirst<(AuctionTarget Action, ulong Id, long Gold, int Slot, int Quantity)> _ask = new();

    /// <summary>Forgets the question asked: the window dropped it.</summary>
    public void Forget() => _ask.Reset();

    public void Buy(IWorldSession session, AuctionContents contents, ulong confirming)
    {
        // What was just bought stands on the stage: there is no button under it.
        if (view.Done.Shown || AuctionPick.Found(contents, view) is not { Own: false } found)
        {
            return;
        }

        if (found.Gold > session.LocalPlayerGold)
        {
            toasts.Push(GameText.Get("auction.error.not_enough_gold"), NoticeTone.Warning);
            return;
        }

        if (confirming != found.Id)
        {
            _ask.Reset();
        }

        // Gold leaves the wallet for good: the first click asks, the second buys, at the price on screen.
        if (!this.Confirmed((AuctionTarget.Buy, found.Id, found.Gold, 0, 0)))
        {
            view.Chosen = found.Id;
            view.ConfirmBuy = found.Id;
        }
        else if (session.Auction.TryBuy(found.Id, found.Gold))
        {
            view.Done.Ask(AuctionRequestKind.Buy, found.Item, found.Gold);
        }
    }

    public void Cancel(IWorldSession session, AuctionContents contents)
    {
        if (AuctionPick.Own(contents, view) is not { } own)
        {
            return;
        }

        // The listing fee is not given back: the first click asks, the second cancels.
        if (this.Confirmed((AuctionTarget.PaneButton, own.Id, 0L, 0, 0)))
        {
            _ = session.Auction.TryCancel(own.Id);
        }
        else
        {
            view.ConfirmCancel = own.Id;
        }
    }

    public void Sell(IWorldSession session, AuctionContents contents)
    {
        ItemSlot item = view.SellSlot < 0 ? ItemSlot.Empty : BagSlots.Read(session, view.SellSlot);
        // The button is disabled, with the reason beside it, until the sale can be listed.
        if (AuctionSale.Check(in item, view.Price.Text, contents.Terms) != AuctionSaleState.Ready)
        {
            return;
        }

        long price = AuctionSale.Price(view.Price.Text);

        // The window shows fee, tax and proceeds; only the second click lists.
        if (!this.Confirmed((AuctionTarget.PaneButton, item.ItemId, price, view.SellSlot, item.Quantity)))
        {
            view.ConfirmSell = true;
            return;
        }

        if (session.Auction.TryCreate((ushort)view.SellSlot, (ushort)item.ItemId, item.Quantity, price))
        {
            view.Done.Ask(AuctionRequestKind.Create, in item, price);
            view.SellSlot = -1;
            view.Price.Clear();
            this.Reprice(contents);
        }
    }

    /// <summary>Works out fee, tax and proceeds for the typed price.</summary>
    public void Reprice(AuctionContents? contents)
    {
        view.ConfirmSell = false;
        view.SellFee = 0L;
        view.SellTax = 0L;
        view.SellProceeds = 0L;
        long price = AuctionSale.Price(view.Price.Text);
        if (contents is not null && price >= contents.Terms.MinPrice && price <= contents.Terms.MaxPrice)
        {
            // The server's arithmetic on the server's terms, so the window shows what will be charged.
            AuctionConfig terms = new() { FeePercent = contents.Terms.FeePercent, TaxPercent = contents.Terms.TaxPercent, MinFee = contents.Terms.MinFee };
            view.SellFee = AuctionRules.Fee(terms, price);
            view.SellTax = AuctionRules.Tax(terms, price);
            view.SellProceeds = AuctionRules.Proceeds(terms, price);
        }

        view.Touch();
    }

    private bool Confirmed((AuctionTarget Action, ulong Id, long Gold, int Slot, int Quantity) subject) =>
        _ask.Press(subject, time.GetElapsedTime(0).TotalSeconds);
}
