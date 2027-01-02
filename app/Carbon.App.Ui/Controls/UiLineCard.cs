// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Ui.Controls;

/// <summary>
/// The card of something that is not an item (a skill, a wheel wedge, a creative tab): the item card's plate and placement
/// around wrapped lines, the first one the title.
/// </summary>
internal static class UiLineCard
{
    public const float Width = 320f;
    public const float BarWidth = 3f;

    private const float SidePad = 12f;
    private const float TopPad = 10f;
    private const float LineGap = 4f;

    public static RectangleF Place(
        IReadOnlyList<UiTextLine> lines,
        GameFontSet fonts,
        in RectangleF anchor,
        int viewportWidth,
        int viewportHeight,
        in RectangleF keepClear = default)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(fonts);
        float height = TopPad * 2f;
        for (int i = 0; i < lines.Count; i++)
        {
            height += LineHeight(fonts, lines[i], i) + (i + 1 < lines.Count ? LineGap : 0f);
        }

        return CardPlacement.Place(new Vector2(Width, MathF.Ceiling(height)), in anchor, viewportWidth, viewportHeight, in keepClear);
    }

    /// <summary>Draws the plate in a skin pass; <paramref name="bar"/> is the colour down its left side.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF box, ColorRgba bar, float alpha = 1f)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, new RectangleF(box.X, box.Bottom, box.Width, HudPlate.ShadowOffset), UiPalette.Scrim.WithAlphaFactor(alpha));
        skin.DrawFill(spriteBatch, in box, skin.Mood.Glass(UiPalette.CardSolid).WithAlphaFactor(alpha));
        MoodLines.Hairline(spriteBatch, skin, in box, UiPalette.Hairline.WithAlphaFactor(alpha));
        if (bar.A > 0)
        {
            skin.DrawEdge(spriteBatch, in box, UiSide.Left, BarWidth, bar.WithAlphaFactor(alpha));
        }
    }

    /// <summary>Draws the same plate in a geometry pass, for a widget whose card goes under no other skin pass.</summary>
    public static void Draw(GeometryBatch batch, in RectangleF box, ColorRgba bar)
    {
        ArgumentNullException.ThrowIfNull(batch);
        batch.FillRectangle(new RectangleF(box.X, box.Bottom, box.Width, HudPlate.ShadowOffset), UiPalette.Scrim);
        batch.FillRectangle(box, UiPalette.CardSolid);
        batch.DrawRectangle(box, UiPalette.Hairline, 1f);
        if (bar.A > 0)
        {
            batch.FillRectangle(new RectangleF(box.X, box.Y, BarWidth, box.Height), bar);
        }
    }

    /// <summary>Draws the lines in a text pass.</summary>
    public static void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, IReadOnlyList<UiTextLine> lines, in RectangleF box, float alpha = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(lines);
        float y = box.Y + TopPad;
        TextLayoutOptions wrap = new(box.Width - (SidePad * 2f), wordWrap: true);
        for (int i = 0; i < lines.Count; i++)
        {
            spriteBatch.DrawOutlinedString(
                fonts.Resolve(lines[i].FontRole),
                lines[i].Text,
                new Vector2(box.X + SidePad, y),
                in wrap,
                lines[i].Color.WithAlphaFactor(alpha),
                UiPalette.TextOutline.WithAlphaFactor(alpha),
                Scale(i));
            y += LineHeight(fonts, lines[i], i) + LineGap;
        }
    }

    private static float Scale(int line) => line == 0 ? UiMetrics.TitleScale : UiMetrics.BodyScale;

    private static float LineHeight(GameFontSet fonts, in UiTextLine line, int index) =>
        MathF.Ceiling(fonts.Resolve(line.FontRole).MeasureString(line.Text, Width - (SidePad * 2f), wordWrap: true, Scale(index)).Height);
}
