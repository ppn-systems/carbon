// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>What is to be sold: a compact row for each chosen stack with its stepper and sum, and the sale's total.</summary>
internal sealed class TradeSaleCard
{
    private readonly IWorldInventoryView _inventory;

    internal TradeSaleCard(IWorldInventoryView inventory) => _inventory = inventory;

    private readonly CachedLabel<(string Name, int Level, int Version)>[] _names =
        CachedLabel<(string Name, int Level, int Version)>.Rows(TradeModalLayout.MaxSaleRows);

    public void DrawSkin(in HudWindowFrame f, in TradeView view, TradeScrollBars bars)
    {
        TradeModalLayout layout = view.Layout;
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.Sale);
        if (!view.Sells)
        {
            return;
        }

        RectangleF materials = layout.Materials;
        UiChip.Draw(f.SpriteBatch, f.Skin, in materials, on: false, view.Over(in materials) && TradeWindowRules.CanAddMaterials(view.Basket));
        for (int i = 0; i < layout.SaleRows; i++)
        {
            TradeBasketLine line = view.Basket.Sale.Lines[layout.FirstSale + i];
            RectangleF row = layout.SaleRow(i);
            ItemCellState item = this.Item(in line);
            ItemRow.Draw(f.SpriteBatch, f.Skin, in row, in item, view.Over(in row), chosen: false);
            UiStepper.Draw(
                f.SpriteBatch, f.Skin, TradeModalLayout.SaleStepper(in row), line.Quantity, 0, int.MaxValue, hasMax: false, view.Mouse, view.PointerDown);
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, new Vector2(SumLeft(in f, in row, line.Subtotal), Middle(in row)), view.Trader.UsesDiamonds);
        }

        bars.DrawSale(in f, in view);
        TradeFooter.DrawSkin(in f, in view, TradeSide.Selling(in view));
    }

    public void DrawIcons(in HudWindowFrame f, in TradeView view)
    {
        for (int i = 0; view.Sells && i < view.Layout.SaleRows; i++)
        {
            ItemCellState item = this.Item(view.Basket.Sale.Lines[view.Layout.FirstSale + i]);
            ItemRow.DrawIcon(f.Geometry, f.Art, view.Layout.SaleRow(i), in item, f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, in TradeView view)
    {
        TradeModalLayout layout = view.Layout;
        RectangleF caption = layout.SaleCaption;
        CaptionLine.Draw(f.SpriteBatch, f.Font, in caption, GameText.Get("trade_basket.to_sell"));
        if (!view.Sells)
        {
            Muted(in f, GameText.Get("trade_basket.not_bought"), caption.X, caption.Bottom + UiMetrics.Space2, caption.Width);
            return;
        }

        RectangleF materials = layout.Materials;
        UiChip.DrawText(f.SpriteBatch, f.Font, GameText.Get("trade_basket.add_materials"), in materials, on: false);
        if (view.Basket.Sale.Lines.Count == 0)
        {
            Muted(in f, GameText.Get("trade_basket.empty_sale"), caption.X, caption.Bottom + UiMetrics.Space2, caption.Width);
        }

        Span<char> number = stackalloc char[12];
        for (int i = 0; i < layout.SaleRows; i++)
        {
            TradeBasketLine line = view.Basket.Sale.Lines[layout.FirstSale + i];
            RectangleF row = layout.SaleRow(i);
            string name = _inventory.Items.GetDisplayName(line.ItemId);
            if (line.UpgradeLevel > 0)
            {
                name = _names[i].Get(
                    (name, line.UpgradeLevel, GameText.Current.Version),
                    static k => GameText.Format("inventory.enhanced_name", new TextArg("name", k.Name), new TextArg("level", k.Level)));
            }

            ItemCellState item = this.Item(in line);
            ItemRow.DrawText(f.SpriteBatch, f.Skin, f.Fonts, in row, in item, name, default, TradeModalLayout.SaleRowEnd);
            int length = GameText.Numbers.Quantity(line.Quantity, number);
            UiStepper.DrawText(f.SpriteBatch, f.Font, TradeModalLayout.SaleStepper(in row), number[..length], default);
            MoneyText.DrawText(
                f.SpriteBatch, f.Skin, f.Font, line.Subtotal, new Vector2(SumLeft(in f, in row, line.Subtotal), Middle(in row)), view.Trader.UsesDiamonds);
        }

        TradeFooter.DrawText(in f, in view, TradeSide.Selling(in view));
    }

    // A favourite or a forged piece keeps its name's colour, so the player sees what the warning is about.
    private ItemCellState Item(in TradeBasketLine line) =>
        ItemCellState.OfStack(_inventory.Items.Rules, line.ItemId, line.Quantity) with { Level = line.UpgradeLevel };

    private static float Middle(in RectangleF row) => row.Y + (row.Height * 0.5f);

    private static float SumLeft(in HudWindowFrame f, in RectangleF row, long sum) =>
        MathF.Floor(row.Right - UiMetrics.Space1 - MoneyText.Measure(f.Skin, f.Font, sum));

    private static void Muted(in HudWindowFrame f, string text, float x, float y, float width) =>
        TradeText.Draw(f.SpriteBatch, f.Font, text, x, y, width, UiPalette.TextMuted);
}
