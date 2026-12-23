// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Vitals;

/// <summary>The room indicator above the rest gauge: a house glyph and the cosiness level (ADR-092 D6).</summary>
internal static class CosinessBadge
{
    private const float Width = 132f;
    private const float Height = 20f;
    private const float Gap = 6f;

    private static readonly ColorRgba s_fill = new(44, 34, 14, 235);

    internal static RectangleF Bounds(in RectangleF anchor) => new(anchor.Right - Width, anchor.Y - Height - Gap, Width, Height);

    internal static void DrawGeometry(GeometryBatch batch, byte level, in RectangleF anchor)
    {
        if (level == 0)
        {
            return;
        }

        RectangleF rect = Bounds(in anchor);
        batch.FillRectangle(in rect, s_fill);
        batch.DrawRectangle(in rect, UiPalette.BorderActive, 1f);
        float x = rect.X + 11f;
        float y = rect.Y + (Height * 0.5f);
        batch.DrawLine(new Vector2(x - 6f, y - 1f), new Vector2(x, y - 6f), UiPalette.TextWarm, 1.6f);
        batch.DrawLine(new Vector2(x, y - 6f), new Vector2(x + 6f, y - 1f), UiPalette.TextWarm, 1.6f);
        batch.FillRectangle(new RectangleF(x - 4f, y - 1f, 8f, 7f), UiPalette.TextWarm);
    }

    internal static void DrawText(SpriteBatch spriteBatch, BitmapFont font, byte level, in RectangleF anchor)
    {
        if (level == 0)
        {
            return;
        }

        RectangleF rect = Bounds(in anchor);
        string label = GameText.Get(level switch
        {
            1 => "hud.cosiness.warm",
            2 => "hud.cosiness.cosy",
            _ => "hud.cosiness.luxurious",
        });
        NineSliceUiSkin.DrawCenteredText(
            spriteBatch, font, label, new RectangleF(rect.X + 16f, rect.Y, rect.Width - 16f, rect.Height), UiPalette.TextWarm, UiPalette.TextOutline, 1f);
    }
}
