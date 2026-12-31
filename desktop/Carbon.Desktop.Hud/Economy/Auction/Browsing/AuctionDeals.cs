// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Economy.Auction.Selling;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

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

    public void Buy(IWorldEconomyView economy, IAuctionSession auction, AuctionContents contents, ulong confirming)
    {
        // What was just bought stands on the stage: there is no button under it.
        if (view.Done.StandsOn(AuctionTab.Search) || AuctionPick.Found(contents, view) is not { Own: false } found)
        {
            return;
        }

        if (found.Gold > economy.LocalPlayerGold)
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
        else if (auction.TryBuy(found.Id, found.Gold))
        {
            view.Done.Ask(AuctionRequestKind.Buy, found.Item, found.Gold);
        }
    }

    public void Cancel(IAuctionSession auction, AuctionContents contents)
    {
        if (AuctionPick.Own(contents, view) is not { } own)
        {
            return;
        }

        // The listing fee is not given back: the first click asks, the second cancels.
        if (this.Confirmed((AuctionTarget.PaneButton, own.Id, 0L, 0, 0)))
        {
            _ = auction.TryCancel(own.Id);
        }
        else
        {
            view.ConfirmCancel = own.Id;
        }
    }

    public void Sell(IWorldInventoryView inventory, IAuctionSession auction, AuctionContents contents)
    {
        ItemSlot item = view.SellSlot < 0 ? ItemSlot.Empty : BagSlots.Read(inventory, view.SellSlot);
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

        if (auction.TryCreate((ushort)view.SellSlot, (ushort)item.ItemId, item.Quantity, price))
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
        (view.SellFee, view.SellTax, view.SellProceeds) =
            contents is null ? default : AuctionSale.Charges(view.Price.Text, contents.Terms);
        view.Touch();
    }

    private bool Confirmed((AuctionTarget Action, ulong Id, long Gold, int Slot, int Quantity) subject) =>
        _ask.Press(subject, time.GetElapsedTime(0).TotalSeconds);
}
