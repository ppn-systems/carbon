// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.PlayerTrade;

/// <summary>
/// The player trade window (ADR-059), drawn from the server's last <see cref="PlayerTradeView"/>: the two offer cards, the
/// bag to offer from and the buttons, with the item card of whatever the pointer is on.
/// </summary>
internal sealed class PlayerTradeModalWidget
{
    private readonly IWorldInventoryView _inventory;

    internal PlayerTradeModalWidget(IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _inventory = inventory;
        _card = cards.Card();
    }

    private readonly ItemCardPopup _card;
    private readonly PlayerTradeOfferCard _mine = new(mine: true);
    private readonly PlayerTradeOfferCard _theirs = new(mine: false);
    private readonly PlayerTradeActions _actions = new();
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly ItemCellState[] _bag = new ItemCellState[PlayerInventoryLayout.BagLimit];
    private readonly CachedLabel<(string Name, int Version)> _title = new();

    public void Render(in HudWindowFrame f, PlayerTradeView trade, DateTimeOffset now, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(trade);
        PlayerTradeLayout layout = PlayerTradeLayout.For(f.ViewportWidth, f.ViewportHeight);
        _inventory.CopyInventorySlots(_slots);
        _mine.Read(_inventory.Items.Rules, trade, in layout, f.Mouse);
        _theirs.Read(_inventory.Items.Rules, trade, in layout, f.Mouse);
        this.ReadBag(_inventory.Items.Rules, trade, in layout, f.Mouse);

        f.DrawScrim(UiPalette.Scrim.A);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, layout.Window, UiButton.Resolve(layout.Close, f.Mouse, pointerDown));
        _mine.DrawSkin(in f, in layout, trade);
        _theirs.DrawSkin(in f, in layout, trade);
        layout.Bag.Draw(f.SpriteBatch, f.Skin, _bag);
        _actions.DrawSkin(in f, in layout, trade, now, pointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, layout.Window);
        _mine.DrawIcons(in f, in layout);
        _theirs.DrawIcons(in f, in layout);
        layout.Bag.DrawIcons(f.Geometry, f.Art, _bag, f.AnimTime, f.Quality);
        _actions.DrawGeometry(in f, in layout, trade, now);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        string title = _title.Get(
            (trade.PartnerName, GameText.Current.Version),
            static key => GameText.Format("player_trade.title", new TextArg("name", key.Name)));
        UiWindowFrame.DrawTitle(
            f.SpriteBatch, f.Font, title, layout.Window.X + UiMetrics.WindowInset + UiMetrics.Space1, layout.Window.Y,
            layout.Close.X - layout.Window.X - 32f);
        _mine.DrawText(in f, in layout, trade);
        _theirs.DrawText(in f, in layout, trade);
        layout.Bag.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _bag, _slots.AsSpan(0, _bag.Length));
        _actions.DrawText(in f, in layout, trade, now, pointerDown);
        f.SpriteBatch.End();

        if (f.Mouse is { } at && TryGetHovered(trade, _slots, in layout, at, out ItemSlot item, out int index, out RectangleF anchor))
        {
            // Never over the partner's offer: that is what the player is checking.
            _card.Render(f.CardSurface, in item, in anchor, index, layout.OfferCard(mine: false));
        }
        else
        {
            _card.Hide();
        }
    }

    /// <summary>
    /// The item under <paramref name="mouse"/>: an offered line of either side or a bag stack. <paramref name="bagSlot"/> is
    /// mine, or -1 for the partner's line.
    /// </summary>
    internal static bool TryGetHovered(
        PlayerTradeView trade, ReadOnlySpan<ItemSlot> bag, in PlayerTradeLayout layout, Vector2 mouse,
        out ItemSlot item, out int bagSlot, out RectangleF anchor)
    {
        item = default;
        bagSlot = -1;
        anchor = default;
        if (layout.Offer(mine: true).TryHit(mouse, out int line) && line < trade.MyLines.Count)
        {
            item = trade.MyLines[line].Item;
            bagSlot = trade.MyLines[line].BagSlot;
            anchor = layout.Offer(mine: true).SlotRect(line);
        }
        else if (layout.Offer(mine: false).TryHit(mouse, out line) && line < trade.TheirLines.Count)
        {
            // The partner's bag slot says nothing about mine.
            item = trade.TheirLines[line].Item;
            anchor = layout.Offer(mine: false).SlotRect(line);
        }
        else if (layout.Bag.TryHit(mouse, out int slot))
        {
            item = bag[slot];
            bagSlot = slot;
            anchor = layout.Bag.SlotRect(slot);
        }

        return !item.IsEmpty;
    }

    // What stays in the bag: a stack with something on offer is marked set aside, and a fully offered one has no amount.
    private void ReadBag(ItemRules rules, PlayerTradeView trade, in PlayerTradeLayout layout, Vector2? mouse)
    {
        Span<int> offered = stackalloc int[PlayerInventoryLayout.BagLimit];
        for (int i = 0; i < trade.MyLines.Count; i++)
        {
            if (trade.MyLines[i].BagSlot < offered.Length)
            {
                offered[trade.MyLines[i].BagSlot] = trade.MyLines[i].Item.Quantity;
            }
        }

        BagPane pane = layout.Bag;
        for (int i = 0; i < _bag.Length; i++)
        {
            bool hover = !_slots[i].IsEmpty && !trade.MyLocked && mouse is { } at && pane.SlotRect(i).Contains(at);
            _bag[i] = ItemCellState.Of(rules, in _slots[i]) with
            {
                Amount = _slots[i].Quantity - offered[i],
                SetAside = offered[i] > 0,
                Hover = hover,
            };
        }
    }
}
