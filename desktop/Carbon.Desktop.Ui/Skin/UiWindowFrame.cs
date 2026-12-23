// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// The frame of in-world windows and dialogs, direction B "Kính đêm" (docs/art/hud-ui.md): a flat dark panel with an
/// ember line on top, a large left title and a bare close cross.
/// </summary>
public static class UiWindowFrame
{
    private const float HeaderHeight = 38f;
    private const float EmberHeight = 3f;
    private const float SideInset = 16f;
    private const float CloseSize = 30f;

    /// <summary>The close button of a window, used both to draw it and to hit-test it.</summary>
    public static RectangleF CloseRect(in RectangleF window, float scale = 1f) =>
        new(window.Right - MathF.Round((CloseSize + 8f) * scale), window.Y + MathF.Round(6f * scale), MathF.Round(CloseSize * scale), MathF.Round(CloseSize * scale));

    /// <summary>Dims the world behind a window, faded by <paramref name="fade"/> in the range 0 to 1.</summary>
    public static void DrawScrim(GeometryBatch batch, int viewportWidth, int viewportHeight, float fade = 1f)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ColorRgba scrim = UiPalette.Scrim with { A = (byte)MathF.Round(UiPalette.Scrim.A * Math.Clamp(fade, 0f, 1f)) };
        batch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), scrim);
    }

    /// <summary>Draws the panel, the header divider and the close button's highlight in the skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF window, UiButtonState close, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in window, UiPalette.GlassWindow);
        skin.DrawOutline(spriteBatch, in window, UiPalette.Hairline);
        skin.DrawFill(spriteBatch, new RectangleF(window.X, window.Y, window.Width, EmberHeight), UiPalette.Ember);
        float inset = MathF.Round(SideInset * scale);
        skin.DrawFill(spriteBatch, new RectangleF(window.X + inset, window.Y + MathF.Round(HeaderHeight * scale), window.Width - (inset * 2f), 1f), UiPalette.Hairline);
        if (close is UiButtonState.Hover or UiButtonState.Pressed)
        {
            RectangleF button = CloseRect(in window, scale);
            UiButton.Draw(spriteBatch, skin, in button, UiButtonKind.Secondary, close);
        }
    }

    /// <summary>Draws the close cross in the geometry pass.</summary>
    public static void DrawCloseGlyph(GeometryBatch batch, in RectangleF window, float scale = 1f)
    {
        RectangleF button = CloseRect(in window, scale);
        UiGlyphs.DrawClose(batch, in button, UiPalette.TextPrimary);
    }

    /// <summary>Draws a confirm dialog's panel in a skin pass, with the same edge and ember line as a window.</summary>
    public static void DrawDialog(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF box)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in box, UiPalette.GlassWindow);
        skin.DrawOutline(spriteBatch, in box, UiPalette.Hairline);
        skin.DrawFill(spriteBatch, new RectangleF(box.X, box.Y, box.Width, EmberHeight), UiPalette.Ember);
    }

    /// <summary>Draws the close cross in a skin pass, for a window that has no geometry pass of its own.</summary>
    public static void DrawCloseCross(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF window, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF button = CloseRect(in window, scale);
        float half = MathF.Round(button.Width * 0.2f);
        float cx = button.X + (button.Width * 0.5f);
        float cy = button.Y + (button.Height * 0.5f);
        for (float step = -half; step <= half; step += 1f)
        {
            skin.DrawFill(spriteBatch, new RectangleF(cx + step - 1f, cy + step - 1f, 2f, 2f), UiPalette.TextPrimary);
            skin.DrawFill(spriteBatch, new RectangleF(cx + step - 1f, cy - step - 1f, 2f, 2f), UiPalette.TextPrimary);
        }
    }

    /// <summary>Draws the title at <paramref name="left"/> in the header, cut at <paramref name="maxWidth"/>.</summary>
    public static void DrawTitle(SpriteBatch spriteBatch, BitmapFont font, string title, float left, float top, float maxWidth, float scale = 1f) =>
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            title,
            new Vector2(left, top + MathF.Round(10f * scale)),
            maxWidth,
            UiPalette.TextPrimary,
            UiPalette.TextOutline,
            UiMetrics.TitleScale);

    /// <summary>Draws a confirm dialog's panel in the geometry pass, with the same edge and ember line as a window.</summary>
    public static void DrawDialog(GeometryBatch batch, in RectangleF box)
    {
        ArgumentNullException.ThrowIfNull(batch);
        batch.FillRectangle(in box, UiPalette.GlassWindow);
        batch.DrawRectangle(in box, UiPalette.Hairline, 1f);
        batch.FillRectangle(new RectangleF(box.X, box.Y, box.Width, EmberHeight), UiPalette.Ember);
    }
}
