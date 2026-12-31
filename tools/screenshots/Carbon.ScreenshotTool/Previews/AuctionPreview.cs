// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Networking.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>auction:&lt;state&gt;</c>: the auction house with a full page (<c>full</c>), the category list open (<c>filter</c>),
/// too little gold (<c>poor</c>), a purchase the server accepts after a moment (<c>bought</c>), the own page
/// (<c>sale</c>, <c>own</c>, <c>mine-empty</c>), the <c>claims</c> box or nothing found (<c>none</c>). The page is pushed
/// again each frame: the server's own would replace it.
/// </summary>
internal sealed class AuctionPreview(PreviewSeed seed) : UiPreview
{
    private const int MomentFrame = 21;

    private int _frame;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (seed.Session.Auction is not AuctionSession auction)
        {
            return null;
        }

        if (_frame++ == 0)
        {
            _ = auction.TryOpen();
        }

        this.Push(auction);
        AuctionViewState view = seed.Hud.AuctionWindow.View;
        view.Tab = seed.Argument switch
        {
            "sale" or "own" or "mine-empty" => AuctionTab.Mine,
            "claims" => AuctionTab.Claims,
            _ => AuctionTab.Search,
        };
        if (seed.Argument == "filter")
        {
            view.Open = AuctionFilter.Category;
            view.Highlight = 1;
        }
        else if (seed.Argument == "own")
        {
            view.ChosenOwn = 101UL;
        }
        else if (seed.Argument == "sale")
        {
            view.SellSlot = 2;
            view.Price.SetText("1200");
            view.SellFee = 24L;
            view.SellTax = 60L;
            view.SellProceeds = 1_140L;
        }
        else if (seed.Argument == "bought" && _frame == MomentFrame)
        {
            view.Done.Ask(AuctionRequestKind.Buy, new ItemSlot(StarterGameCatalog.IronSword, 1, UpgradeLevel: 8), 1250L);
            view.Done.Answer(new AuctionReply(AuctionRequestKind.Buy, AuctionResultCode.Ok));
        }
        else
        {
            view.Chosen = 1UL;
        }

        view.Touch();
        return null;
    }

    private void Push(AuctionSession auction)
    {
        int found = seed.Argument == "none" ? 0 : AuctionLimits.PageSize;
        ulong[] ids = new ulong[found];
        long[] prices = new long[found];
        int[] seconds = new int[found];
        string[] sellers = new string[found];
        ushort[] items = new ushort[found];
        int[] quantities = new int[found];
        byte[] levels = new byte[found];
        string[] names = ["bartholomewvale", "linhlan", "thanhphong", "minhquan", "anhthu"];
        ushort[] goods = [(ushort)StarterGameCatalog.IronSword, 4, 5];
        for (int i = 0; i < found; i++)
        {
            ids[i] = (ulong)(i + 1);
            prices[i] = seed.Argument == "poor" ? 99_999_999L : 1_250L + (i * 430L);
            seconds[i] = 3_600 * (i + 2);
            sellers[i] = names[i % names.Length];
            items[i] = goods[i % goods.Length];
            quantities[i] = items[i] == StarterGameCatalog.IronSword ? 1 : 12 + i;
            levels[i] = (byte)(items[i] == StarterGameCatalog.IronSword ? 8 - (i % 6) : 0);
        }

        using ListAuctionsReply page = new()
        {
            Total = found == 0 ? 0 : 47,
            Listings =
            [
                .. Enumerable.Range(0, found).Select(i => new AuctionListingWire
                {
                    ListingId = ids[i],
                    Price = prices[i],
                    SecondsLeft = seconds[i],
                    SellerName = sellers[i],
                    Stack = new ItemStackWire { ItemId = items[i], Quantity = quantities[i], UpgradeLevel = levels[i] },
                }),
            ],
        };
        auction.OnPage(page);
        this.PushOwn(auction);
    }

    private void PushOwn(AuctionSession auction)
    {
        int listings = seed.Argument == "mine-empty" ? 0 : 6;
        int claims = seed.Argument is "claims" ? 26 : 0;
        int count = listings + claims;
        ulong[] ids = new ulong[count];
        long[] gold = new long[count];
        int[] seconds = new int[count];
        ushort[] items = new ushort[count];
        int[] quantities = new int[count];
        for (int i = 0; i < count; i++)
        {
            bool money = i >= listings && i % 3 == 0;
            ids[i] = (ulong)(101 + i);
            gold[i] = money || i < listings ? 900L + (i * 310L) : 0L;
            seconds[i] = i < listings ? 3_600 * (i + 5) : 0;
            items[i] = money ? (ushort)0 : (ushort)(4 + (i % 2));
            quantities[i] = money ? 0 : 10 + i;
        }

        using OwnAuctionsReply status = new()
        {
            FeePercent = 2,
            TaxPercent = 5,
            MinFee = 1,
            MinPrice = 1,
            MaxPrice = 100_000_000,
            MaxListings = 10,
            Listings =
            [
                .. Enumerable.Range(0, listings).Select(i => new OwnListingWire
                {
                    ListingId = ids[i],
                    Price = gold[i],
                    SecondsLeft = seconds[i],
                    Stack = new ItemStackWire { ItemId = items[i], Quantity = quantities[i] },
                }),
            ],
            Claims =
            [
                .. Enumerable.Range(listings, claims).Select(i => new AuctionClaimWire
                {
                    ListingId = ids[i],
                    Gold = gold[i],
                    Stack = new ItemStackWire { ItemId = items[i], Quantity = quantities[i] },
                }),
            ],
        };
        auction.OnOwnStatus(status);
    }
}
