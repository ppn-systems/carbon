// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>
/// The band at the foot of the anvil's stage that tells a series (ADR-197 D4): the sentence of what happened, and under it
/// what it cost: the gold, each material and the scrolls.
/// </summary>
internal sealed class ForgeReceiptView
{
    private const float BandHeight = 48f;
    private const float SentenceHeight = 24f;
    private const float Icon = 18f;
    private const float IconGap = 3f;
    private const float GroupGap = 10f;

    // The gold, the materials of a step and the scroll.
    private const int MostParts = ForgeAnvilLayout.MaxMaterialRows + 2;

    private static readonly ColorRgba s_band = new(6, 8, 13, 214);

    private readonly CachedText _sentence = new();
    private readonly CachedLabel<int>[] _counts = CachedLabel<int>.Rows(MostParts);

    public void DrawGeometry(in ForgeFrame frame, ForgeSeriesView series)
    {
        RectangleF band = Band(frame.Forge);
        frame.Window.Geometry.FillRectangle(in band, s_band);
        frame.Window.Geometry.FillRectangle(new RectangleF(band.X, band.Y, band.Width, 1f), ForgeOutcomeStyle.OutcomeTextColor(series.Net));
        if (frame.Window.Art is not { } art)
        {
            return;
        }

        float x = this.Left(in frame, series);
        float middle = band.Y + SentenceHeight + ((BandHeight - SentenceHeight) * 0.5f);
        x += this.GoldWidth(in frame, series);
        for (int i = 0; i < Parts(series); i++)
        {
            x += GroupGap;
            if (art.TryGetItem(Part(series, i).ItemId, out CompiledItemVectorArt? picture))
            {
                InterfaceArt.Gear(frame.Window.Geometry, picture, new Vector2(x + (Icon * 0.5f), middle), Icon, 0, default, frame.Window.AnimTime, frame.Sheen);
            }

            x += Icon + IconGap + this.CountWidth(in frame, series, i);
        }
    }

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs, ForgeSeriesView series)
    {
        RectangleF band = Band(frame.Forge);
        BitmapFont font = frame.Window.Font;
        RectangleF sentence = new(band.X, band.Y + 2f, band.Width, SentenceHeight - 2f);
        UiText.DrawCenteredTruncatedText(
            frame.Window.SpriteBatch,
            font,
            ForgeSeriesText.Describe(_sentence, series),
            in sentence,
            band.Width - UiMetrics.Space2,
            ForgeOutcomeStyle.OutcomeTextColor(series.Net),
            UiPalette.TextOutline,
            UiMetrics.BodyScale);

        float x = this.Left(in frame, series);
        float middle = MathF.Floor(band.Y + SentenceHeight + ((BandHeight - SentenceHeight) * 0.5f));
        MoneyText.QueueSign(signs, frame.Window.Skin, new Vector2(x, middle), diamond: false);
        MoneyText.DrawText(frame.Window.SpriteBatch, frame.Window.Skin, font, series.GoldSpent, new Vector2(x, middle), diamond: false, scale: UiMetrics.CaptionScale);
        x += this.GoldWidth(in frame, series);
        for (int i = 0; i < Parts(series); i++)
        {
            x += GroupGap + Icon + IconGap;
            frame.Window.SpriteBatch.DrawOutlinedString(
                font,
                this.Count(series, i),
                new Vector2(MathF.Floor(x), MathF.Floor(middle - (font.LineHeight * UiMetrics.CaptionScale * 0.5f))),
                UiPalette.TextPrimary,
                UiPalette.TextOutline,
                UiMetrics.CaptionScale);
            x += this.CountWidth(in frame, series, i);
        }
    }

    private static RectangleF Band(in ForgeContext context)
    {
        RectangleF stage = ForgeAnvilLayout.GetStageRect(context.Ox, context.Oy);
        return new RectangleF(stage.X, stage.Bottom - BandHeight, stage.Width, BandHeight);
    }

    // The materials, then the scrolls when any were spent.
    private static int Parts(ForgeSeriesView series) =>
        Math.Min(series.Materials.Length, MostParts - 1) + (series.ScrollsSpent > 0 ? 1 : 0);

    private static (ushort ItemId, int Count) Part(ForgeSeriesView series, int index) => index < Math.Min(series.Materials.Length, MostParts - 1)
        ? (series.Materials[index].ItemId, series.Materials[index].Quantity)
        : (series.ProtectionItemId, series.ScrollsSpent);

    private string Count(ForgeSeriesView series, int index) => _counts[index].Get(Part(series, index).Count, static n => $"x{n}");

    private float CountWidth(in ForgeFrame frame, ForgeSeriesView series, int index) =>
        frame.Window.Font.MeasureString(this.Count(series, index), TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;

    private float GoldWidth(in ForgeFrame frame, ForgeSeriesView series) =>
        MoneyText.Measure(frame.Window.Skin, frame.Window.Font, series.GoldSpent, UiMetrics.CaptionScale);

    private float Left(in ForgeFrame frame, ForgeSeriesView series)
    {
        float width = this.GoldWidth(in frame, series);
        for (int i = 0; i < Parts(series); i++)
        {
            width += GroupGap + Icon + IconGap + this.CountWidth(in frame, series, i);
        }

        RectangleF band = Band(frame.Forge);
        return MathF.Floor(band.X + ((band.Width - width) * 0.5f));
    }
}
