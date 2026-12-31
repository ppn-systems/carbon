// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>
/// Trader window (ADR-025): the trader's goods on the left, the player's bag on the right and under it what is to be sold.
/// A click on a good puts it in the cart, a click or a drag on a bag item offers it, and only Buy and Sell send anything.
/// Everything priced comes from the server's stock. A blacksmith adds Repair and Enhance to the header (ADR-028, ADR-024),
/// and a scroll merchant the way to the skill master. This type draws the parts in three passes; each part draws itself.
/// </summary>
public sealed class TradeModalWidget
{
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldEconomyView _economy;

    internal TradeModalWidget(IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _inventory = inventory;
        _economy = economy;
        _goods = new TradeGoodsCard(inventory);
        _sale = new TradeSaleCard(inventory);
    }

    private readonly TradeHeader _header = new();
    private readonly TradeGoodsCard _goods;
    private readonly TradeBagCard _bag = new();
    private readonly TradeSaleCard _sale;
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

    /// <summary>Gets the scroll bars of the two lists.</summary>
    internal TradeScrollBars ScrollBars { get; } = new();

    /// <summary>Gets whether a point is inside the window.</summary>
    public static bool ContainsPoint(Vector2 mouse, int viewportWidth, int viewportHeight) =>
        TradeModalLayout.For(viewportWidth, viewportHeight, 0, 0).Window.Contains(mouse);

    /// <summary>Gets whether the close button was hit.</summary>
    public static bool TryHitTestCloseButton(Vector2 mouse, int viewportWidth, int viewportHeight) =>
        TradeModalLayout.For(viewportWidth, viewportHeight, 0, 0).Close.Contains(mouse);

    /// <summary>Gets what the pointer is over: a button, a stepper, a good, an occupied bag cell or a card.</summary>
    public static TradeWindowHit HitTest(Vector2 mouse, TraderView trader, TradeBasket basket, IWorldInventoryView inventory, int viewportWidth, int viewportHeight, int stockScrollOffset = 0)
    {
        ArgumentNullException.ThrowIfNull(trader);
        ArgumentNullException.ThrowIfNull(basket);
        TradeModalLayout layout = Layout(viewportWidth, viewportHeight, trader, basket, stockScrollOffset);
        return TradeHitTest.At(mouse, in layout, trader, basket, inventory);
    }

    /// <summary>Gets the window title of a trader kind.</summary>
    public static string Title(TraderKind kind) => kind switch
    {
        TraderKind.Merchant => GameText.Get("trade.title_merchant"),
        TraderKind.Blacksmith => GameText.Get("trade.title_blacksmith"),
        TraderKind.OreBroker => GameText.Get("trade.title_ore_broker"),
        TraderKind.Provisioner => GameText.Get("trade.title_provisioner"),
        TraderKind.ScrollMerchant => GameText.Get("trade.title_scroll_merchant"),
        TraderKind.Innkeeper => GameText.Get("trade.title_innkeeper"),
        TraderKind.Angler => GameText.Get("trade.title_angler"),
        // Only the wandering trader has no kind of its own (ADR-089 D5: it sells and never buys).
        TraderKind.None => GameText.Get("trade.title_wanderer"),
        TraderKind.General or _ => GameText.Get("trade.title_general"),
    };

    /// <summary>Lays the window out for what is staged and how far both lists are scrolled.</summary>
    internal static TradeModalLayout Layout(int viewportWidth, int viewportHeight, TraderView trader, TradeBasket basket, int stockScrollOffset) =>
        TradeModalLayout.For(viewportWidth, viewportHeight, trader.Offers.Length, stockScrollOffset, basket.Sale.Lines.Count, basket.Sale.Scroll);

    /// <summary>Finds the item under <paramref name="mouse"/>: a good (as the piece a purchase gives) or an occupied bag cell.</summary>
    internal static bool TryGetHovered(
        Vector2 mouse, TraderView trader, IWorldInventoryView inventory, int viewportWidth, int viewportHeight, int stockScrollOffset,
        out ItemSlot item, out RectangleF anchor, out int bagSlot)
    {
        bagSlot = -1;
        TradeModalLayout layout = TradeModalLayout.For(viewportWidth, viewportHeight, trader.Offers.Length, stockScrollOffset);
        for (int i = 0; i < layout.StockRows; i++)
        {
            anchor = layout.StockRow(i);
            if (anchor.Contains(mouse))
            {
                uint id = trader.Offers[layout.FirstStock + i].ItemId;
                float durability = inventory.Items.Rules.Items.TryGet(id, out ItemArchetype? def) && def is not null ? def.MaxDurability : 0f;
                item = new ItemSlot(id, 1, Durability: durability);
                return true;
            }
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        if (layout.Bag.TryHit(mouse, out int slot) && !slots[slot].IsEmpty)
        {
            item = slots[slot];
            anchor = layout.BagCell(slot);
            bagSlot = slot;
            return true;
        }

        item = ItemSlot.Empty;
        anchor = default;
        return false;
    }

    /// <summary>Draws the window over a dimmed screen, then the bag item being dragged (or -1) under the pointer.</summary>
    internal void Render(in HudWindowFrame f, TraderView trader, TradeBasket basket, int draggedSlot, int stockScrollOffset, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(trader);
        ArgumentNullException.ThrowIfNull(basket);
        TradeModalLayout layout = Layout(f.ViewportWidth, f.ViewportHeight, trader, basket, stockScrollOffset);
        _inventory.CopyInventorySlots(_slots);
        _bag.Read(_inventory.Items.Rules, trader, basket, _slots, in layout, f.Mouse);
        this.ScrollBars.Follow(in layout);
        long balance = trader.UsesDiamonds ? _economy.LocalPlayerDiamonds : _economy.LocalPlayerGold;
        TradeView view = new(layout, trader, basket, balance, f.Mouse, pointerDown);

        f.DrawScrim(UiPalette.Scrim.A);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _header.DrawSkin(in f, in view);
        _goods.DrawSkin(in f, in view, this.ScrollBars);
        _bag.DrawSkin(in f, in view);
        _sale.DrawSkin(in f, in view, this.ScrollBars);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, layout.Window);
        _goods.DrawIcons(in f, in view);
        _bag.DrawIcons(in f, in view);
        _sale.DrawIcons(in f, in view);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _header.DrawText(in f, in view);
        _goods.DrawText(in f, in view);
        _bag.DrawText(in f, in view);
        _sale.DrawText(in f, in view);
        f.SpriteBatch.End();

        if (f.Mouse is { } mouse && (uint)draggedSlot < PlayerInventoryLayout.BagLimit && !_slots[draggedSlot].IsEmpty)
        {
            f.Geometry.Begin(f.ScreenProj);
            DragGhost.DrawIcon(f.Geometry, f.Art, ItemCellState.Of(_inventory.Items.Rules, in _slots[draggedSlot]), mouse, f.AnimTime, f.Quality);
            f.Geometry.End();
            f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
            DragGhost.DrawText(f.SpriteBatch, f.Font, _slots[draggedSlot].Quantity, mouse);
            f.SpriteBatch.End();
        }
    }
}
