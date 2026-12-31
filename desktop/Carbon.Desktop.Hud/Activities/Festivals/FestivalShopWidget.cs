// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Economy.Seasons;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Activities.Festivals;

/// <summary>The festival keeper's window (ADR-109 D3): the running event's goods and their price in tokens.</summary>
internal sealed class FestivalShopWidget
{
    private readonly ISeasonSession _season;
    private readonly IWorldInventoryView _inventory;

    internal FestivalShopWidget(ISeasonSession season, IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _season = season;
        _inventory = inventory;
        _card = cards.Card();
    }

    private readonly FestivalShopLabels _labels = new();
    private readonly ItemCardPopup _card;
    private readonly ItemCellState[] _cells = new ItemCellState[FestivalWindowLayout.MaxRows];
    private int _visit;
    private int _answersBeforeVisit;

    /// <summary>
    /// Returns the answer to show: only one that arrived since the shop was opened for the <paramref name="visit"/>th
    /// time, or <see langword="null"/>.
    /// </summary>
    public string? Answer(int visit, in SeasonView season)
    {
        if (visit != _visit)
        {
            _visit = visit;
            _answersBeforeVisit = season.Answer;
        }

        return season.Answer != _answersBeforeVisit ? season.MessageKey : null;
    }

    /// <summary>The item of the Trade button under the click, or 0.</summary>
    public static uint HitTest(Festival? festival, in RectangleF panel, Vector2 mouse)
    {
        for (int i = 0; festival is not null && i < festival.Offers.Length && i < FestivalWindowLayout.MaxRows; i++)
        {
            RectangleF row = FestivalWindowLayout.Row(in panel, i);
            if (FestivalWindowLayout.Buy(in row).Contains(mouse))
            {
                return festival.Offers[i].ItemId;
            }
        }

        return 0U;
    }

    public void Render(in HudWindowFrame f, bool pointerDown, int visit)
    {
        SeasonView season = _season.View;
        Festival? festival = _season.Festivals.Get(season.Season);
        int held = festival is null ? 0 : CountHeld(_inventory, festival.TokenItemId);
        int rows = festival is null ? 0 : Math.Min(festival.Offers.Length, FestivalWindowLayout.MaxRows);
        RectangleF panel = FestivalWindowLayout.Panel(f.ViewportWidth, f.ViewportHeight, rows);
        int hovered = -1;
        for (int i = 0; i < rows; i++)
        {
            _cells[i] = ItemCellState.Of(_inventory.Items.Rules, new ItemSlot(festival!.Offers[i].ItemId, 1));
            if (f.Mouse is { } at && FestivalWindowLayout.Row(in panel, i).Contains(at))
            {
                hovered = i;
            }
        }

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        RectangleF close = FestivalWindowLayout.Close(in panel);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in panel, UiButton.Resolve(in close, f.Mouse, pointerDown));
        for (int i = 0; i < rows; i++)
        {
            RectangleF row = FestivalWindowLayout.Row(in panel, i);
            ItemRow.Draw(f.SpriteBatch, f.Skin, in row, in _cells[i], i == hovered, chosen: false);
            RectangleF buy = FestivalWindowLayout.Buy(in row);
            UiButton.Draw(
                f.SpriteBatch, f.Skin, in buy, UiButtonKind.Primary,
                UiButton.Resolve(in buy, f.Mouse, pointerDown, held >= festival!.Offers[i].Tokens));
        }

        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        for (int i = 0; i < rows; i++)
        {
            ItemRow.DrawIcon(f.Geometry, f.Art, FestivalWindowLayout.Row(in panel, i), in _cells[i], f.AnimTime, f.Quality);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawText(in f, season, this.Answer(visit, in season), festival, in panel, held, rows, pointerDown);
        f.SpriteBatch.End();

        // The card of the goods under the pointer, beside its row.
        if (hovered >= 0)
        {
            ItemSlot goods = new(festival!.Offers[hovered].ItemId, 1);
            _card.Render(f.CardSurface, in goods, FestivalWindowLayout.Row(in panel, hovered));
        }
        else
        {
            _card.Hide();
        }
    }

    private static int CountHeld(IWorldInventoryView inventory, uint itemId)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        return InventoryContainer.CountItem(slots[..PlayerInventoryLayout.BagLimit], itemId);
    }

    private void DrawText(
        in HudWindowFrame f,
        SeasonView season,
        string? answer,
        Festival? festival,
        in RectangleF panel,
        int held,
        int rows,
        bool pointerDown)
    {
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        float x = panel.X + UiMetrics.WindowInset + UiMetrics.Space1;
        float width = panel.Width - (2f * (UiMetrics.WindowInset + UiMetrics.Space1));
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, GameText.Get("season.shop.title"), x, panel.Y, width - 40f);
        RectangleF footer = FestivalWindowLayout.Footer(in panel);
        if (festival is null)
        {
            UiText.DrawCenteredText(f.SpriteBatch, f.Font, GameText.Get("season.shop.closed"), in footer, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
            return;
        }

        string tokens = _labels.Tokens(_inventory.Items, festival, season.Season, held, version);
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, tokens, new Vector2(x, panel.Y + UiMetrics.WindowContentTop), width, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
        if (season.EndsAtUnixSeconds > 0L)
        {
            string ends = _labels.Ends(season.EndsAtUnixSeconds, version);
            UiText.DrawTruncatedOutlinedString(
                f.SpriteBatch, f.Font, ends, new Vector2(x, panel.Y + UiMetrics.WindowContentTop + 22f), width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        }

        for (int i = 0; i < rows; i++)
        {
            FestivalOffer offer = festival.Offers[i];
            RectangleF row = FestivalWindowLayout.Row(in panel, i);
            RectangleF buy = FestivalWindowLayout.Buy(in row);
            string name = _labels.Name(_inventory.Items, i, offer.ItemId, version);
            string price = _labels.Price(_inventory.Items, festival, i, offer.Tokens, version);
            ItemRow.DrawText(f.SpriteBatch, f.Skin, f.Fonts, in row, in _cells[i], name, price, row.Right - buy.X);
            UiButton.DrawLabel(
                f.SpriteBatch, f.Font, GameText.Get("season.shop.buy"), in buy,
                UiButton.Resolve(in buy, f.Mouse, pointerDown, held >= offer.Tokens));
        }

        string foot = GameText.Get(answer ?? "season.shop.keys");
        UiText.DrawCenteredText(
            f.SpriteBatch, f.Font, foot, in footer, answer is null ? UiPalette.TextMuted : UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
    }
}
