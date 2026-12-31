// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.PlayerTrade;

/// <summary>
/// One side of a trade: whose offer it is and what that side has done in the caption line, the offered items, and the
/// offered gold.
/// </summary>
internal sealed class PlayerTradeOfferCard(bool mine)
{
    private const float TickRoom = 14f;

    private readonly ItemCellState[] _cells = new ItemCellState[PlayerTradeLayout.OfferLines];
    private readonly CachedLabel<(string Name, float Width, BitmapFont Font, int Version)> _name = new();

    public void Read(ItemRules rules, PlayerTradeView trade, in PlayerTradeLayout layout, Vector2? mouse)
    {
        IReadOnlyList<PlayerTradeLine> lines = mine ? trade.MyLines : trade.TheirLines;
        bool locked = mine ? trade.MyLocked : trade.TheirLocked;
        CellGrid grid = layout.Offer(mine);
        for (int i = 0; i < _cells.Length; i++)
        {
            _cells[i] = i < lines.Count
                ? ItemCellState.Of(rules, lines[i].Item) with { Chosen = locked, Hover = mouse is { } at && grid.SlotRect(i).Contains(at) }
                : new ItemCellState { Empty = true };
        }
    }

    public void DrawSkin(in HudWindowFrame f, in PlayerTradeLayout layout, PlayerTradeView trade)
    {
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.OfferCard(mine));
        layout.Offer(mine).Draw(f.SpriteBatch, f.Skin, _cells);
        RectangleF gold = layout.Gold(mine);
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, new Vector2(gold.X, gold.Y + (gold.Height * 0.5f)), diamond: false);
        if (this.IsDone(trade))
        {
            RectangleF caption = layout.Caption(mine);
            float word = f.Font.MeasureString(this.State(trade), TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            UiPixelGlyphs.Draw(
                f.SpriteBatch, f.Skin, UiPixelGlyph.Tick,
                new Vector2(MathF.Floor(caption.Right - word - (TickRoom * 0.5f) - 2f), caption.Y + (caption.Height * 0.5f)),
                UiPalette.SuccessText);
        }
    }

    public void DrawIcons(in HudWindowFrame f, in PlayerTradeLayout layout) =>
        layout.Offer(mine).DrawIcons(f.Geometry, f.Art, _cells, f.AnimTime, f.Quality);

    public void DrawText(in HudWindowFrame f, in PlayerTradeLayout layout, PlayerTradeView trade)
    {
        RectangleF caption = layout.Caption(mine);
        string state = this.State(trade);
        float stateWidth = f.Font.MeasureString(state, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        float nameWidth = caption.Width - stateWidth - TickRoom - UiMetrics.Space2;
        BitmapFont font = f.Font;
        string name = mine
            ? GameText.Get("player_trade.you")
            : _name.Get(
                (trade.PartnerName, nameWidth, font, GameText.Current.Version),
                static key => UiText.TruncateToWidth(key.Font, key.Name, key.Width, UiMetrics.CaptionScale));
        CaptionLine.Draw(f.SpriteBatch, font, caption, name, state);
        layout.Offer(mine).DrawText(f.SpriteBatch, f.Skin, f.Fonts, _cells);
        RectangleF gold = layout.Gold(mine);
        MoneyText.DrawText(
            f.SpriteBatch, f.Skin, font, mine ? trade.MyGold : trade.TheirGold,
            new Vector2(gold.X, gold.Y + (gold.Height * 0.5f)), diamond: false);
    }

    private bool IsDone(PlayerTradeView trade) => mine ? trade.MyLocked || trade.MyConfirmed : trade.TheirLocked || trade.TheirConfirmed;

    private string State(PlayerTradeView trade) => GameText.Get(
        (mine ? trade.MyConfirmed : trade.TheirConfirmed) ? "player_trade.confirmed"
        : (mine ? trade.MyLocked : trade.TheirLocked) ? "player_trade.locked"
        : "player_trade.choosing");
}
