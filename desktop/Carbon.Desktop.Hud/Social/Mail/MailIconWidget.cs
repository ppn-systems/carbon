// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>The envelope left of the clock while unopened letters wait (ADR-110 D1); nothing is drawn without any.</summary>
internal sealed class MailIconWidget
{
    private const float Size = 34f;
    private int _count = -1;
    private int _version;
    private string _label = string.Empty;

    /// <summary>Gets the icon's square beside the clock.</summary>
    public static RectangleF Rect(in RectangleF clock) => new(clock.X - Size - 8f, clock.Y, Size, Size);

    /// <summary>Draws the backing card.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF clock)
    {
        RectangleF rect = Rect(in clock);
        UiSurface.DrawCard(spriteBatch, skin, rect);
    }

    /// <summary>Draws the envelope.</summary>
    public static void DrawGeometry(GeometryBatch batch, in RectangleF clock)
    {
        ArgumentNullException.ThrowIfNull(batch);
        RectangleF rect = Rect(in clock);
        float x = rect.X + 7f;
        float y = rect.Y + 10f;
        batch.FillRectangle(new RectangleF(x, y, 20f, 14f), UiPalette.TextPrimary);
        for (int i = 0; i < 10; i++)
        {
            // The flap, as two falling edges.
            batch.FillRectangle(new RectangleF(x + i, y + (i * 0.7f), 2f, 2f), UiPalette.TextOutline);
            batch.FillRectangle(new RectangleF(x + 19f - i, y + (i * 0.7f), 2f, 2f), UiPalette.TextOutline);
        }
    }

    /// <summary>Draws the number of unopened letters.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF clock, int unread)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (unread != _count || _version != GameText.Current.Version)
        {
            _count = unread;
            _version = GameText.Current.Version;
            _label = GameText.Numbers.Quantity(unread);
        }

        RectangleF rect = Rect(in clock);
        TextMeasureOutcome size = font.MeasureString(_label, TextLayoutOptions.Default);
        spriteBatch.DrawOutlinedString(
            font, _label, new System.Numerics.Vector2(rect.Right - size.Width - 2f, rect.Bottom - size.Height), UiPalette.TextWarm, UiPalette.TextOutline, 1f);
    }
}
