// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Controls.Text;

/// <summary>A small tip of one text, wrapped at 280 units, placed like a card.</summary>
internal static class TextTip
{
    public const float MaxWidth = 280f;

    private const float SidePad = 8f;
    private const float TopPad = 5f;

    public static RectangleF Place(BitmapFont font, ReadOnlySpan<char> text, in RectangleF anchor, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(font);
        TextMeasureOutcome size = font.MeasureString(text, MaxWidth - (SidePad * 2f), wordWrap: true, UiMetrics.CaptionScale);
        return CardPlacement.Place(
            new Vector2(MathF.Ceiling(size.Width) + (SidePad * 2f), MathF.Ceiling(size.Height) + (TopPad * 2f)), in anchor, viewportWidth, viewportHeight);
    }

    /// <summary>Draws the tip in a window's text pass; call it last.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, ReadOnlySpan<char> text, in RectangleF anchor, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF box = Place(font, text, in anchor, viewportWidth, viewportHeight);
        HudPlate.Draw(spriteBatch, skin, in box);
        skin.DrawFill(spriteBatch, in box, UiPalette.CardSolid);
        TextLayoutOptions wrap = new(box.Width - (SidePad * 2f), wordWrap: true);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(box.X + SidePad, box.Y + TopPad), in wrap, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
    }
}
