// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.Auction.Selling;
using Carbon.Desktop.Ui.Skin;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

/// <summary>
/// The pane beside the goods: the stage and, under it, whichever of the four faces is due: what was just done, a listing to
/// buy, a listing of one's own, or the sale being made.
/// </summary>
internal sealed class AuctionPane(IHudDisplay surface, IWorldInventoryView inventory, IWorldEconomyView economy)
{
    private readonly AuctionStage _stage = new(surface, inventory);
    private readonly AuctionBuyPane _buy = new(economy);
    private readonly AuctionOwnPane _own = new();
    private readonly AuctionSalePanel _sale = new();
    private readonly ItemSlot[] _named = new ItemSlot[1];
    private AuctionEntry? _listing;
    private bool _done;
    private int _version;
    private string _name = string.Empty;

    public void Read(in HudWindowFrame f, AuctionContents contents, AuctionViewState view, ReadOnlySpan<ItemSlot> bag)
    {
        bool search = view.Tab == AuctionTab.Search;
        AuctionDone done = view.Done;
        _done = done.StandsOn(view.Tab);
        _listing = _done ? null : search ? AuctionPick.Found(contents, view) : AuctionPick.Own(contents, view);
        ItemSlot item = _done ? done.Item
            : _listing is { } entry ? entry.Item
            : search ? ItemSlot.Empty
            : AuctionSalePanel.Chosen(view, bag);
        if (item != _named[0] || _version != GameText.Current.Version)
        {
            _named[0] = item;
            _version = GameText.Current.Version;
            _name = item.IsEmpty ? string.Empty : AuctionLabels.Counted(inventory, in item);
        }

        _stage.Read(in f, in item, _name, done);
        if (search)
        {
            _buy.Read(_done ? null : _listing);
        }
        else if (_listing is { } own)
        {
            _own.Read(own);
        }
        else
        {
            _sale.Read(contents, view, bag);
        }
    }

    public void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, bool pointerDown)
    {
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.Pane);
        AuctionStage.DrawSkin(in f, in layout);
        if (_done)
        {
            AuctionDonePane.DrawSkin(in f, in layout, view.Done);
        }
        else if (view.Tab == AuctionTab.Search)
        {
            _buy.DrawSkin(in f, in layout, view, pointerDown);
        }
        else if (_listing is { } own)
        {
            AuctionOwnPane.DrawSkin(in f, in layout, own, view, pointerDown);
        }
        else
        {
            _sale.DrawSkin(in f, in layout, view, pointerDown);
        }
    }

    public void DrawIcons(in HudWindowFrame f, in AuctionLayout layout) => _stage.DrawIcons(in f, in layout);

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, bool pointerDown)
    {
        _stage.DrawText(in f, in layout);
        if (_done)
        {
            AuctionDonePane.DrawText(in f, in layout, view.Done);
        }
        else if (view.Tab == AuctionTab.Search)
        {
            _buy.DrawText(in f, in layout, view, pointerDown);
        }
        else if (_listing is { } own)
        {
            _own.DrawText(in f, in layout, own, view, pointerDown);
        }
        else
        {
            _sale.DrawText(in f, in layout, view, pointerDown);
        }
    }
}
