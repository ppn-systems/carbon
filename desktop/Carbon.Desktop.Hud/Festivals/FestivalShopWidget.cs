// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Economy.Seasons;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Festivals;

/// <summary>The festival keeper's window (ADR-109 D3): the running event's goods and their price in tokens.</summary>
internal sealed class FestivalShopWidget
{
    private readonly CachedLabel<(uint Item, int Version)>[] _names = CachedLabel<(uint Item, int Version)>.Rows(FestivalWindowLayout.MaxRows);
    private readonly CachedLabel<(int Price, int Version)>[] _prices = CachedLabel<(int Price, int Version)>.Rows(FestivalWindowLayout.MaxRows);
    private readonly CachedLabel<(SeasonKind Season, int Count, int Version)> _tokens = new();
    private readonly CachedLabel<(long Ends, int Version)> _ends = new();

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

    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        bool pointerDown)
    {
        SeasonView season = world.Season;
        Festival? festival = world.Festivals.Get(season.Season);
        RectangleF panel = FestivalWindowLayout.Panel(viewportWidth, viewportHeight);
        int held = festival is null ? 0 : CountHeld(world, festival.TokenItemId);
        int rows = festival is null ? 0 : Math.Min(festival.Offers.Length, FestivalWindowLayout.MaxRows);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        RectangleF close = FestivalWindowLayout.Close(in panel);
        UiWindowFrame.Draw(spriteBatch, skin, in panel, UiButton.Resolve(in close, mouse, pointerDown));
        for (int i = 0; i < rows; i++)
        {
            RectangleF row = FestivalWindowLayout.Row(in panel, i);
            UiSurface.DrawCard(spriteBatch, skin, in row);
            RectangleF buy = FestivalWindowLayout.Buy(in row);
            UiButton.Draw(spriteBatch, skin, in buy, UiButtonKind.Primary, UiButton.Resolve(in buy, mouse, pointerDown, held >= festival!.Offers[i].Tokens));
        }

        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawCloseGlyph(geometryBatch, in panel);
        for (int i = 0; art is not null && i < rows; i++)
        {
            RectangleF row = FestivalWindowLayout.Row(in panel, i);
            if (art.TryGetItem(festival!.Offers[i].ItemId, out CompiledItemVectorArt? icon))
            {
                VectorRigRenderer.DrawItemIcon(geometryBatch, icon, new Vector2(row.X + 24f, row.Y + (row.Height * 0.5f)), 28f);
            }
        }

        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawText(spriteBatch, font, world, season, festival, in panel, held, rows);
        spriteBatch.End();
    }

    private static int CountHeld(IWorldReadModel world, uint itemId)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[Carbon.Items.Catalog.PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        return InventoryContainer.CountItem(slots[..Carbon.Items.Catalog.PlayerInventoryLayout.BagLimit], itemId);
    }

    private void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        SeasonView season,
        Festival? festival,
        in RectangleF panel,
        int held,
        int rows)
    {
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        float width = panel.Width - 40f;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("season.shop.title"), panel.X + 16f, panel.Y, width - 40f);
        RectangleF footer = FestivalWindowLayout.Footer(in panel);
        if (festival is null)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("season.shop.closed"), in footer, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
            return;
        }

        string tokens = _tokens.Get(
            (season.Season, held, version),
            k => GameText.Format("season.shop.tokens", new TextArg("count", k.Count), new TextArg("token", world.Items.GetDisplayName(festival.TokenItemId))));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, tokens, new Vector2(panel.X + 20f, panel.Y + 46f), width, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
        if (season.EndsAtUnixSeconds > 0L)
        {
            // Vietnam time, as the calendar is written; the last moment of the event belongs to the day before the end.
            string ends = _ends.Get(
                (season.EndsAtUnixSeconds, version),
                static k => GameText.Format("season.shop.ends", new TextArg(
                    "date",
                    DateTimeOffset.FromUnixTimeSeconds(k.Ends - 1L).ToOffset(SeasonCalendar.VietnamOffset).ToString("dd/MM", CultureInfo.InvariantCulture))));
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, ends, new Vector2(panel.X + 20f, panel.Y + 64f), width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        }

        for (int i = 0; i < rows; i++)
        {
            FestivalOffer offer = festival.Offers[i];
            RectangleF row = FestivalWindowLayout.Row(in panel, i);
            string name = _names[i].Get((offer.ItemId, version), k => world.Items.GetDisplayName(k.Item));
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, name, new Vector2(row.X + 48f, row.Y + 5f), 260f, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
            string price = _prices[i].Get((offer.Tokens, version), static k => GameText.Format("season.shop.price", new TextArg("count", k.Price)));
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, price, new Vector2(row.X + 48f, row.Y + 25f), 260f, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
            RectangleF buy = FestivalWindowLayout.Buy(in row);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("season.shop.buy"), in buy, held >= offer.Tokens ? UiPalette.TextPrimary : UiPalette.TextDisabled, outline, UiMetrics.BodyScale);
        }

        string foot = GameText.Get(season.MessageKey ?? "season.shop.keys");
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, foot, in footer, season.MessageKey is null ? UiPalette.TextMuted : UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
    }
}
