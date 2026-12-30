// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.ItemCells.Cards;

/// <summary>Draws a measured card into <c>box</c>: a skin pass, a geometry pass for the icon and a text pass.</summary>
internal static class ItemCardPainter
{
    private static readonly ColorRgba s_better = new(96, 168, 128, 255);
    private static readonly ColorRgba s_worse = new(240, 82, 82, 255);

    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, ItemCardContent content, ItemCardLayout layout, in RectangleF box, float alpha = 1f)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(layout);
        UiLineCard.Draw(spriteBatch, skin, in box, content.Accent, alpha);
        skin.DrawFill(spriteBatch, WellRect(in box), content.Accent.WithAlpha(36).WithAlphaFactor(alpha));

        for (int i = 0; i < content.Rows.Count; i++)
        {
            ItemCardRow row = content.Rows[i];
            float top = box.Y + layout.Tops[i];
            if (row.Kind == ItemCardRowKind.Rule)
            {
                Rule(spriteBatch, skin, in box, top, alpha);
            }
            else if (row.Sign != 0)
            {
                UiPixelGlyphs.Draw(
                    spriteBatch,
                    skin,
                    row.Sign > 0 ? UiPixelGlyph.ArrowUp : UiPixelGlyph.ArrowDown,
                    new Vector2(box.Right - ItemCardLayout.SidePad - ItemCardLayout.DeltaWidth + 14f, top + (ItemCardLayout.RowHeight * 0.5f)),
                    (row.Better ? s_better : s_worse).WithAlphaFactor(alpha));
            }
        }

        if (layout.CapsRule > 0f)
        {
            Rule(spriteBatch, skin, in box, box.Y + layout.CapsRule, alpha);
            foreach ((float x, float y, float width, float _, float _) in layout.Caps)
            {
                UiKeyCap.Draw(spriteBatch, skin, new RectangleF(box.X + x, box.Y + y, width, UiKeyCap.Height), alpha);
            }
        }
    }

    public static void DrawIcon(
        GeometryBatch batch, IVectorArtLibrary? art, ItemCardContent content, in RectangleF box, float time, GraphicsQuality quality, float alpha = 1f)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (art is not null && art.TryGetItem(content.ItemId, out CompiledItemVectorArt? icon))
        {
            RectangleF well = WellRect(in box);
            Vector2 center = new(well.X + (well.Width * 0.5f), well.Y + (well.Height * 0.5f));
            InterfaceArt.Gear(batch, icon, center, ItemCardLayout.IconSide, content.Level, content.Glow, time, quality, (byte)Math.Clamp(alpha * 255f, 0f, 255f));
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, ItemCardContent content, ItemCardLayout layout, in RectangleF box, float alpha = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(layout);
        BitmapFont font = fonts.Ui;
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(alpha);
        float nameX = box.X + ItemCardLayout.SidePad + ItemCardLayout.Well + UiMetrics.Space2;
        TextLayoutOptions nameWrap = new(layout.NameWidth, wordWrap: true);
        spriteBatch.DrawOutlinedString(
            font, content.Name, new Vector2(nameX, box.Y + ItemCardLayout.SidePad), in nameWrap, content.NameColor.WithAlphaFactor(alpha), outline, UiMetrics.TitleScale);
        spriteBatch.DrawOutlinedString(
            font,
            content.Kind,
            new Vector2(nameX, box.Y + ItemCardLayout.SidePad + layout.NameHeight + 2f),
            in nameWrap,
            UiPalette.TextMuted.WithAlphaFactor(alpha),
            outline,
            UiMetrics.CaptionScale);

        float left = box.X + ItemCardLayout.SidePad;
        TextLayoutOptions wrap = new(ItemCardLayout.Width - (ItemCardLayout.SidePad * 2f), wordWrap: true);
        for (int i = 0; i < content.Rows.Count; i++)
        {
            ItemCardRow row = content.Rows[i];
            float top = box.Y + layout.Tops[i];
            switch (row.Kind)
            {
                case ItemCardRowKind.Note:
                    spriteBatch.DrawOutlinedString(font, row.Text, new Vector2(left, top), in wrap, row.Color.WithAlphaFactor(alpha), outline, UiMetrics.CaptionScale);
                    break;
                case ItemCardRowKind.Text:
                    spriteBatch.DrawOutlinedString(font, row.Text, new Vector2(left, top), in wrap, row.Color.WithAlphaFactor(alpha), outline, UiMetrics.BodyScale);
                    break;
                case ItemCardRowKind.Stat:
                    float y = MathF.Floor(top + ((ItemCardLayout.RowHeight - (font.LineHeight * UiMetrics.BodyScale)) * 0.5f));
                    spriteBatch.DrawOutlinedString(font, row.Text, new Vector2(left, y), UiPalette.TextMuted.WithAlphaFactor(alpha), outline, UiMetrics.BodyScale);
                    break;
                case ItemCardRowKind.Rule:
                default:
                    break;
            }
        }

        for (int i = 0; i < layout.Caps.Count; i++)
        {
            (float x, float y, float width, float labelX, float _) = layout.Caps[i];
            (string key, string label) = content.Actions[i];
            UiKeyCap.DrawText(spriteBatch, font, key, new RectangleF(box.X + x, box.Y + y, width, UiKeyCap.Height), alpha);
            spriteBatch.DrawOutlinedString(
                font,
                label,
                new Vector2(box.X + labelX, MathF.Floor(box.Y + y + ((UiKeyCap.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f))),
                UiPalette.TextMuted.WithAlphaFactor(alpha),
                outline,
                UiMetrics.CaptionScale);
        }

        DrawValues(spriteBatch, fonts, content, layout, in box, alpha);
    }

    // The numbers go after all the words: each font is its own texture, and going back and forth costs a draw per line.
    private static void DrawValues(
        SpriteBatch spriteBatch, GameFontSet fonts, ItemCardContent content, ItemCardLayout layout, in RectangleF box, float alpha)
    {
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(alpha);
        float right = box.Right - ItemCardLayout.SidePad;
        float valueRight = content.Compares ? right - ItemCardLayout.DeltaWidth : right;
        for (int i = 0; i < content.Rows.Count; i++)
        {
            ItemCardRow row = content.Rows[i];
            if (row.Kind != ItemCardRowKind.Stat)
            {
                continue;
            }

            float y = MathF.Floor(box.Y + layout.Tops[i] + ((ItemCardLayout.RowHeight - (fonts.Ui.LineHeight * UiMetrics.BodyScale)) * 0.5f));
            float width = fonts.Numeric.MeasureString(row.Value, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
            spriteBatch.DrawOutlinedString(
                fonts.Numeric, row.Value, new Vector2(MathF.Floor(valueRight - width), y), row.Color.WithAlphaFactor(alpha), outline, UiMetrics.BodyScale);
            if (row.Sign != 0)
            {
                ColorRgba delta = row.Better ? s_better : s_worse;
                float deltaWidth = fonts.Numeric.MeasureString(row.Delta, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
                spriteBatch.DrawOutlinedString(
                    fonts.Numeric, row.Delta, new Vector2(MathF.Floor(right - deltaWidth), y), delta.WithAlphaFactor(alpha), outline, UiMetrics.BodyScale);
            }
        }
    }

    private static RectangleF WellRect(in RectangleF box) =>
        new(box.X + ItemCardLayout.SidePad, box.Y + ItemCardLayout.SidePad, ItemCardLayout.Well, ItemCardLayout.Well);

    private static void Rule(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF box, float top, float alpha)
    {
        RectangleF line = new(box.X + ItemCardLayout.SidePad, top + 4f, box.Width - (ItemCardLayout.SidePad * 2f), 1f);
        skin.DrawEdge(spriteBatch, in line, UiSide.Top, 1f, UiPalette.Hairline.WithAlphaFactor(alpha));
    }
}
