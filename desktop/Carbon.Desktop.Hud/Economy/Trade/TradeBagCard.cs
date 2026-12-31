// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>The player's bag as the trader sees it: what it does not take is dimmed, and each cell it buys shows the price.</summary>
internal sealed class TradeBagCard
{
    private readonly ItemCellState[] _cells = new ItemCellState[PlayerInventoryLayout.BagLimit];
    private readonly ItemSlot[] _bag = new ItemSlot[PlayerInventoryLayout.BagLimit];

    /// <summary>Takes this frame's cells; the amount shown is what is not already offered.</summary>
    public void Read(ItemRules rules, TraderView trader, TradeBasket basket, ReadOnlySpan<ItemSlot> slots, in TradeModalLayout layout, Vector2? mouse)
    {
        for (int i = 0; i < _cells.Length; i++)
        {
            ItemSlot slot = slots[i];
            _bag[i] = slot;
            int reserved = basket.Sale.ReservedAt(i);
            bool active = TradeWindowRules.IsBagSlotActive(trader, basket, in slot, i);
            ItemCellState state = ItemCellState.Of(rules, in slot);
            _cells[i] = slot.IsEmpty
                ? state
                : state with
                {
                    Amount = slot.Quantity - reserved,
                    Refused = !active,
                    SetAside = reserved > 0,
                    Hover = active && mouse is { } point && layout.BagCell(i).Contains(point),
                };
        }
    }

    public void DrawSkin(in HudWindowFrame f, in TradeView view) => view.Layout.Bag.Draw(f.SpriteBatch, f.Skin, _cells);

    public void DrawIcons(in HudWindowFrame f, in TradeView view) => view.Layout.Bag.DrawIcons(f.Geometry, f.Art, _cells, f.AnimTime, f.Quality);

    public void DrawText(in HudWindowFrame f, in TradeView view)
    {
        view.Layout.Bag.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _cells, _bag);
        Span<char> number = stackalloc char[16];
        for (int i = 0; i < _cells.Length; i++)
        {
            if (_bag[i].IsEmpty)
            {
                continue;
            }

            RectangleF cell = view.Layout.BagCell(i);
            int price = view.Trader.SellPriceOf(_bag[i].ItemId);
            if (price > 0 && view.Sells)
            {
                int length = GameText.Numbers.Quantity(price, number);
                TradeText.Draw(f.SpriteBatch, f.Fonts.NumericCaption, number[..length], cell.X + 3f, cell.Y + 3f, cell.Width - 4f, UiPalette.GoldText, 1f);
            }

            // One left of a stack partly offered is still told; a lone item needs no number.
            if (_cells[i].SetAside && _cells[i].Amount == 1)
            {
                TradeText.Draw(f.SpriteBatch, f.Fonts.NumericCaption, "1", cell.Right - 12f, cell.Bottom - 18f, 12f, UiPalette.ReservedMark, 1f);
            }
        }
    }
}
