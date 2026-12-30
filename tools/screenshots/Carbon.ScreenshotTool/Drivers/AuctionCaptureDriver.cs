// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Hud.Composition;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// <c>auction</c> asks the auctioneer in view for the house, lists two stacks and arms the cancel button of the first one;
/// <c>auction_search</c> searches instead, so the listings are on the browse tab.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class AuctionCaptureDriver(CaptureSetup setup) : StagedWindowDriver(setup.Automation.CaptureModal is "auction" or "auction_search")
{
    private readonly IWorldSession _session = setup.Session;
    private readonly HudOverlayRenderer _hud = setup.Hud;
    private readonly bool _search = setup.Automation.CaptureModal == "auction_search";
    private readonly long _price = setup.Words.AuctionPrice;
    private int _done;

    protected override void TakeStep(in CaptureFrame view)
    {
        AuctionContents? contents = _hud.AuctionWindow.Content;
        if (contents is null)
        {
            for (int i = 0; i < view.Remotes.Count; i++)
            {
                if (view.Remotes[i].Kind == EntityKind.Npc && view.Remotes[i].ArchetypeId == WorldActorCatalog.Auctioneer)
                {
                    _ = _session.Auction.TryOpen();
                    return;
                }
            }

            return;
        }

        if (_done < 2)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            _session.CopyInventorySlots(bag);
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                if (!bag[i].IsEmpty)
                {
                    _ = _session.Auction.TryCreate((ushort)i, (ushort)bag[i].ItemId, bag[i].Quantity, _price * (_done + 1));
                    break;
                }
            }

            _done++;
            return;
        }

        if (_search)
        {
            this.FrameSearch(contents);
            return;
        }

        _hud.AuctionWindow.View.Tab = AuctionTab.Mine;
        if (contents.Mine.Count > 0)
        {
            _hud.AuctionWindow.View.ConfirmCancel = contents.Mine[0].Id;
        }

        _hud.AuctionWindow.View.Touch();
        if (_done == 2)
        {
            // One more step, so the captured frame has drawn the tab.
            _done = 3;
            return;
        }

        Console.WriteLine($"[Subject] auction framed: {contents.Mine.Count} listings, {_session.LocalPlayerGold} gold");
        this.Ready = true;
    }

    // The browse tab after a search, so the listings just made are on it.
    private void FrameSearch(AuctionContents contents)
    {
        if (_done == 2)
        {
            _ = _session.Auction.TrySearch(new AuctionSearch(0, ItemCategory.None, AuctionLimits.Any, AuctionSort.EndingSoon, []));
            _done = 3;
            return;
        }

        if (contents.Found.Count > 0)
        {
            Console.WriteLine($"[Subject] auction search framed: {contents.Found.Count} listings");
            this.Ready = true;
        }
    }
}
