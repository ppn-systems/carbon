// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Hud.Inventory.Bags;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The mouse and the typing in the auction window (ADR-086): clicks and typed words become requests.</summary>
/// <param name="window">The auction window.</param>
/// <param name="toasts">Where a refusal is said.</param>
/// <param name="time">The clock the questions are asked by.</param>
/// <param name="auction">The auction house the requests go to.</param>
/// <param name="inventory">The bag a sale comes from.</param>
/// <param name="economy">The gold a buy is paid with.</param>
internal sealed class AuctionClicks(
    AuctionWindow window, ToastFeedWidget toasts, TimeProvider time,
    IAuctionSession auction, IWorldInventoryView inventory, IWorldEconomyView economy)
{
    private readonly AuctionDeals _deals = new(window.View, toasts, time);
    private readonly AuctionBrowsing _browsing = new(window.View);

    private AuctionViewState View => window.View;

    /// <summary>
    /// Listens to the typed boxes, once: typing in the name box searches again, typing a price prices the letter again.
    /// </summary>
    public void Listen()
    {
        this.View.Name.Typed += () => _browsing.SearchFromFirstPage(inventory, auction);
        this.View.Price.Typed += () => _deals.Reprice(window.Content);
    }

    /// <summary>Handles the pointer and the wheel over the open window, once a frame.</summary>
    public void Handle(AuctionContents contents, in HudWindowInput input)
    {
        if (input.Confirm && this.View.Open != AuctionFilter.None)
        {
            _browsing.Take(inventory, auction, this.View.Highlight);
            return;
        }

        if (this.View.Tab == AuctionTab.Claims && this.Scroll(contents, in input))
        {
            return;
        }

        if (input.Wheel != 0 && this.View.Open == AuctionFilter.None)
        {
            _browsing.Wheel(inventory, auction, contents, Math.Sign(input.Wheel));
        }

        if (!input.LeftPressed)
        {
            return;
        }

        AuctionLayout layout = AuctionLayout.For(input.ViewportWidth, input.ViewportHeight);
        AuctionTarget target = AuctionHit.Test(in layout, input.Mouse, this.View, out int index);
        // A press beside an open list only closes it; a chip may open its own.
        if (this.View.Open != AuctionFilter.None && target is not (AuctionTarget.Option or AuctionTarget.Filter or AuctionTarget.Close))
        {
            this.View.Open = AuctionFilter.None;
            this.View.Touch();
            return;
        }

        if (target == AuctionTarget.Close || (!layout.Window.Contains(input.Mouse) && target != AuctionTarget.Option))
        {
            window.Show(null);
            return;
        }

        this.Press(contents, target, index);
    }

    // The claim box's own bar: a press or a held drag on it is not a click on a row.
    private bool Scroll(AuctionContents contents, in HudWindowInput input)
    {
        this.View.ClaimRows.Resize((contents.Claims.Count + 1) / 2, AuctionLayout.ClaimsInView / 2);
        AuctionLayout layout = AuctionLayout.For(input.ViewportWidth, input.ViewportHeight);
        return this.View.ClaimBar.HandlePointer(
            layout.ClaimTrack, this.View.ClaimRows, input.Mouse, input.LeftPressed, input.LeftPressed || input.LeftHeld);
    }

    private void Press(AuctionContents contents, AuctionTarget target, int index)
    {
        ulong confirmingBuy = this.View.ConfirmBuy;
        bool confirmingSell = this.View.ConfirmSell;
        ulong confirmingCancel = this.View.ConfirmCancel;
        if (confirmingBuy == 0UL && !confirmingSell && confirmingCancel == 0UL)
        {
            // The window dropped its question (another click, a new price): the next one starts over.
            _deals.Forget();
        }

        this.View.ConfirmCancel = 0UL;
        this.View.ConfirmBuy = 0UL;
        this.View.ConfirmSell = false;
        this.View.Name.IsFocused = target == AuctionTarget.Name;
        this.View.Price.IsFocused = target == AuctionTarget.Price;

        AuctionFilter open = this.View.Open;
        if (target != AuctionTarget.Option)
        {
            this.View.Open = AuctionFilter.None;
        }

        switch (target)
        {
            case AuctionTarget.Tab:
                this.View.Tab = (AuctionTab)index;
                break;
            case AuctionTarget.Filter when open != (AuctionFilter)index:
                this.View.Open = (AuctionFilter)index;
                this.View.Highlight = AuctionFilterChoices.Current(this.View.Open, this.View);
                break;
            case AuctionTarget.Option:
                _browsing.Take(inventory, auction, index);
                break;
            case AuctionTarget.Previous:
                _browsing.Turn(inventory, auction, contents, -1);
                break;
            case AuctionTarget.Next:
                _browsing.Turn(inventory, auction, contents, 1);
                break;
            case AuctionTarget.Row:
                this.Choose(contents, index);
                break;
            case AuctionTarget.Buy:
                _deals.Buy(economy, auction, contents, confirmingBuy);
                break;
            case AuctionTarget.BagSlot when !BagSlots.Read(inventory, index).IsEmpty:
                this.View.SellSlot = index;
                this.View.ChosenOwn = 0UL;
                this.View.Done.Clear();
                break;
            // The chosen listing may have sold or been taken back: the pane then shows the sale again.
            case AuctionTarget.PaneButton when AuctionPick.Own(contents, this.View) is not null:
                _deals.Cancel(auction, contents);
                break;
            case AuctionTarget.PaneButton:
                _deals.Sell(inventory, auction, contents);
                break;
            case AuctionTarget.Claim when index < contents.Claims.Count:
                _ = auction.TryClaim(contents.Claims[index].Id);
                break;
            case AuctionTarget.None:
            case AuctionTarget.Close:
            case AuctionTarget.Name:
            case AuctionTarget.Filter:
            case AuctionTarget.Price:
            case AuctionTarget.BagSlot:
            case AuctionTarget.Claim:
            default:
                break;
        }

        this.View.Touch();
    }

    // Another listing takes the question back and what was just bought off the stage.
    private void Choose(AuctionContents contents, int index)
    {
        if (this.View.Tab == AuctionTab.Search && index < contents.Found.Count)
        {
            this.View.Chosen = contents.Found[index].Id;
            this.View.Done.Clear();
        }
        else if (this.View.Tab == AuctionTab.Mine && index < contents.Mine.Count)
        {
            this.View.ChosenOwn = contents.Mine[index].Id;
            this.View.Done.Clear();
        }
    }

}
