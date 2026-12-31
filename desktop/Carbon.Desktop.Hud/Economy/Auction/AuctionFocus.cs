// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Hud.Economy.Auction.Selling;
using Carbon.Desktop.Ui.Controls;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Auction;

/// <summary>
/// The keyboard's stops in the auction window: only what is drawn and can be pressed. An open list holds only its choices.
/// </summary>
internal static class AuctionFocus
{
    public static void Collect(
        HudFocusTargets targets, IWorldEconomyView economy, IWorldInventoryView inventory, AuctionContents contents, AuctionViewState view,
            in AuctionLayout layout)
    {
        if (view.Open != AuctionFilter.None)
        {
            for (int i = 0; i < AuctionFilterChoices.Count(view.Open); i++)
            {
                targets.Add(layout.Option(view.Open, i));
            }

            return;
        }

        for (int i = 0; i < AuctionLayout.TabCount; i++)
        {
            targets.Add(UiTabStrip.TabRect(layout.Tabs, i, AuctionLayout.TabCount));
        }

        switch (view.Tab)
        {
            case AuctionTab.Search:
                Search(targets, economy, contents, view, in layout);
                break;
            case AuctionTab.Mine:
                Mine(targets, inventory, contents, view, in layout);
                break;
            case AuctionTab.Claims:
            default:
                for (int i = 0; i < AuctionLayout.ClaimsInView && (view.ClaimRows.First * 2) + i < contents.Claims.Count; i++)
                {
                    targets.Add(layout.ClaimButton(i));
                }

                break;
        }

        targets.Add(layout.Close);
    }

    // No Buy without the gold for it, no pager for one page.
    private static void Search(
        HudFocusTargets targets, IWorldEconomyView economy, AuctionContents contents, AuctionViewState view, in AuctionLayout layout)
    {
        targets.Add(layout.Name);
        targets.Add(layout.Category);
        targets.Add(layout.Tier);
        targets.Add(layout.Sort);
        for (int i = 0; i < contents.Found.Count && i < AuctionLimits.PageSize; i++)
        {
            targets.Add(layout.Found(i));
        }

        if (!view.Done.StandsOn(AuctionTab.Search) && AuctionPick.Found(contents, view) is { Own: false } found && found.Gold <= economy.LocalPlayerGold)
        {
            targets.Add(layout.PaneButton);
        }

        if (contents.Total > AuctionLimits.PageSize)
        {
            targets.Add(UiPager.PreviousRect(layout.Pager));
            targets.Add(UiPager.NextRect(layout.Pager));
        }
    }

    // A press on a bag slot only chooses what to sell, so the slots that hold something take focus.
    private static void Mine(
        HudFocusTargets targets, IWorldInventoryView inventory, AuctionContents contents, AuctionViewState view, in AuctionLayout layout)
    {
        for (int i = 0; i < contents.Mine.Count && i < AuctionLayout.MineRows; i++)
        {
            targets.Add(layout.Mine(i));
        }

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!bag[i].IsEmpty)
            {
                targets.Add(layout.Bag.SlotRect(i));
            }
        }

        bool own = AuctionPick.Own(contents, view) is not null;
        if (!own && !view.Done.StandsOn(AuctionTab.Mine))
        {
            targets.Add(layout.Price);
        }

        ItemSlot picked = AuctionSalePanel.Chosen(view, bag);
        if (own || AuctionSale.Check(in picked, view.Price.Text, contents.Terms) == AuctionSaleState.Ready)
        {
            targets.Add(layout.PaneButton);
        }
    }
}
