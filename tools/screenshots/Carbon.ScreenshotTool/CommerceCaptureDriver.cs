// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Auction;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Opens the windows that need the server's state before a headless capture (<c>CARBON_CAPTURE_MODAL</c>):
/// <c>chest</c> places a wood chest beside the player, opens it and puts a few stacks in (<c>chest_double</c> places a second
/// one against it first); <c>auction</c> asks the
/// auctioneer in view for the house, lists two stacks and arms the cancel button of the first one. Both use the ordinary
/// requests, so the server decides everything shown. <c>sale_warning</c> stages the bag in the open trader window, so an enhanced piece
/// shows its warning; nothing is sold.
/// </summary>
internal sealed class CommerceCaptureDriver(IWorldSession session, HudOverlayRenderer hud, string modal)
{
    private const int LastFrame = 400;
    private const int Step = 20;
    private static readonly (int X, int Y)[] s_around = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (2, 0), (0, 2)];

    private readonly bool _chest = modal is "chest" or "chest_double";
    private readonly bool _double = modal == "chest_double";
    private readonly bool _auction = modal is "auction" or "auction_search";
    private readonly bool _search = modal == "auction_search";
    private readonly bool _sale = modal == "sale_warning";
    private readonly List<(int X, int Y)> _chests = [];
    private int _done;
    private int _tries;
    private int _nextFrame = 20;
    private int _tileX;
    private int _tileY;
    private bool _ready;

    /// <summary>Gets whether <paramref name="knob"/> names a window this driver opens.</summary>
    public static bool Opens(string knob) => knob is "chest" or "chest_double" or "auction" or "auction_search" or "sale_warning";

    /// <summary>Once per frame: takes the next step when it is due.</summary>
    public void Update(int frame, IReadOnlyList<RemoteEntityView> remotes)
    {
        if ((!_chest && !_auction && !_sale) || _ready || frame < _nextFrame)
        {
            return;
        }

        _nextFrame = frame + Step;
        if (_chest)
        {
            this.StepChest();
        }
        else if (_auction)
        {
            this.StepAuction(remotes);
        }
        else
        {
            this.StepSale();
        }
    }

    /// <summary>Gets whether the capture should still wait for the window.</summary>
    public bool IsCaptureWaiting(int frame) => this.IsUnfinished && frame < LastFrame;

    /// <summary>Gets what the driver was asked to stage and has not, or <see langword="null"/>.</summary>
    public string? Failure => this.IsUnfinished ? "the chest, auction or sale window" : null;

    private bool IsUnfinished => (_chest || _auction || _sale) && !_ready;

    private void StepChest()
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(bag);
        if (_done == 0)
        {
            int found = this.FindChests();
            if (found > 0 && (!_double || this.HasPartner()))
            {
                _ = session.Storage.TryOpen(_tileX, _tileY);
                _done = 1;
                return;
            }

            // A tree or water may be in the way: the next try takes the next tile around the player, and for a double
            // chest the next tile beside each chest already standing.
            if (found > 0 && _tries % 2 == 0)
            {
                (int sx, int sy) = s_around[_tries / 2 / found % 4];
                _ = session.Building.TryPlaceStructure(_chests[_tries / 2 % found].X + sx, _chests[_tries / 2 % found].Y + sy, StructureKind.WoodChest);
                _tries++;
                return;
            }

            float tile = session.ChunkWorld.TileSize;
            Vector2 me = session.LocalPlayerInterpolatedPosition;
            (int dx, int dy) = s_around[_tries++ % s_around.Length];
            _ = session.Building.TryPlaceStructure((int)MathF.Floor(me.X / tile) + dx, (int)MathF.Floor(me.Y / tile) + dy, StructureKind.WoodChest);
        }
        else if (hud.ChestWindow.Content is null)
        {
            Console.WriteLine($"[Subject] MISSING chest at {_tileX},{_tileY}");
            _done = 0;
        }
        else if (_done < 3)
        {
            // Two stacks in, so the chest and the bag both show goods.
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                if (!bag[i].IsEmpty)
                {
                    _ = session.Storage.TryPut(byte.MaxValue, (ushort)i, 0, (ushort)bag[i].ItemId);
                    break;
                }
            }

            _done++;
        }
        else
        {
            _ready = true;
        }
    }

    private bool HasPartner() => this.HasPartner(_tileX, _tileY);

    private bool HasPartner(int x, int y) => this.IsChest(x + 1, y) || this.IsChest(x - 1, y) || this.IsChest(x, y + 1) || this.IsChest(x, y - 1);

    private bool IsChest(int x, int y) =>
        session.ChunkWorld.Buildings.TryGetStructure(x, y, out StructureTile built) && built.Type == StructureKind.WoodChest;

    private void StepSale()
    {
        if (hud.TradeWindow.Content is not TraderView trader)
        {
            return;
        }

        if (_done == 0)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            session.CopyInventorySlots(bag);
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                _ = hud.TradeWindow.Basket.Sale.AddFromBag(i, bag[i], trader, wholeStack: true);
            }

            _done = 1;
            return;
        }

        Console.WriteLine($"[Subject] sale warning framed: {hud.TradeWindow.Basket.Sale.Lines.Count} lines");
        _ready = true;
    }

    // Lists the chests around the player and takes one with a partner as the one to open.
    private int FindChests()
    {
        float tile = session.ChunkWorld.TileSize;
        Vector2 me = session.LocalPlayerInterpolatedPosition;
        int px = (int)MathF.Floor(me.X / tile);
        int py = (int)MathF.Floor(me.Y / tile);
        _chests.Clear();
        for (int y = py - 2; y <= py + 2; y++)
        {
            for (int x = px - 2; x <= px + 2; x++)
            {
                if (this.IsChest(x, y))
                {
                    _chests.Add((x, y));
                    if (_chests.Count == 1 || this.HasPartner(x, y))
                    {
                        (_tileX, _tileY) = (x, y);
                    }
                }
            }
        }

        return _chests.Count;
    }
    // CARBON_AUCTION_PRICE=n: the price of the first listing, to review long prices beside the time left.
    private static long UnitPrice() =>
        long.TryParse(Environment.GetEnvironmentVariable("CARBON_AUCTION_PRICE"), NumberStyles.None, CultureInfo.InvariantCulture, out long price) && price > 0L
            ? price
            : 250L;

    private void StepAuction(IReadOnlyList<RemoteEntityView> remotes)
    {
        AuctionContents? contents = hud.AuctionWindow.Content;
        if (contents is null)
        {
            for (int i = 0; i < remotes.Count; i++)
            {
                if (remotes[i].Kind == EntityKind.Npc && remotes[i].ArchetypeId == WorldActorCatalog.Auctioneer)
                {
                    _ = session.Auction.TryOpen();
                    return;
                }
            }

            return;
        }

        if (_done < 2)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            session.CopyInventorySlots(bag);
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                if (!bag[i].IsEmpty)
                {
                    _ = session.Auction.TryCreate((ushort)i, (ushort)bag[i].ItemId, bag[i].Quantity, UnitPrice() * (_done + 1));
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

        hud.AuctionWindow.View.Tab = AuctionTab.Mine;
        if (contents.Mine.Count > 0)
        {
            hud.AuctionWindow.View.ConfirmCancel = contents.Mine[0].Id;
        }

        hud.AuctionWindow.View.Touch();
        if (_done == 2)
        {
            // One more step, so the captured frame has drawn the tab.
            _done = 3;
            return;
        }

        Console.WriteLine($"[Subject] auction framed: {contents.Mine.Count} listings, {session.LocalPlayerGold} gold");
        _ready = true;
    }

    // The browse tab after a search, so the listings just made are on it.
    private void FrameSearch(AuctionContents contents)
    {
        if (_done == 2)
        {
            _ = session.Auction.TrySearch(new AuctionSearch(0, AuctionLimits.Any, AuctionLimits.Any, AuctionSort.EndingSoon, []));
            _done = 3;
            return;
        }

        if (contents.Found.Count > 0)
        {
            Console.WriteLine($"[Subject] auction search framed: {contents.Found.Count} listings");
            _ready = true;
        }
    }
}
