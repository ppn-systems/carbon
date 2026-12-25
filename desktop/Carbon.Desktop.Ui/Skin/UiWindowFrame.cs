// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// The frame of in-world windows and dialogs, "night glass" (docs/art/hud-ui.md): a dark panel that casts a soft shadow,
/// with an ember line on top, a header band, a large left title and a bare close cross.
/// </summary>
public static class UiWindowFrame
{
    private const float HeaderHeight = 38f;
    private const float EmberHalf = 2f;
    private const float CloseSize = 30f;
    private const float ShadowOffsetY = 6f;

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

    /// <summary>Draws the shadow, the panel, the header band and the close button's highlight in the skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF window, UiButtonState close, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.Footprint.Add(in window);
        DrawShadow(spriteBatch, skin, in window);
        skin.DrawFill(spriteBatch, in window, UiPalette.GlassWindow);
        float header = MathF.Round(HeaderHeight * scale);
        skin.DrawFill(spriteBatch, new RectangleF(window.X, window.Y, window.Width, header), UiPalette.HeaderBand);
        skin.DrawEdge(spriteBatch, new RectangleF(window.X, window.Y + header, window.Width, 1f), UiSide.Top, 1f, UiPalette.HeaderShade);
        skin.DrawOutline(spriteBatch, in window, UiPalette.Hairline);
        DrawEmberLine(spriteBatch, skin, in window);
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

    /// <summary>Draws a confirm dialog's panel in a skin pass, with the same shadow, edge and ember line as a window.</summary>
    public static void DrawDialog(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF box)
    {
        ArgumentNullException.ThrowIfNull(skin);
        DrawShadow(spriteBatch, skin, in box);
        skin.DrawFill(spriteBatch, in box, UiPalette.GlassWindow);
        skin.DrawOutline(spriteBatch, in box, UiPalette.Hairline);
        DrawEmberLine(spriteBatch, skin, in box);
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

    /// <summary>Draws a confirm dialog's panel in the geometry pass, with the same shadow, edge and ember line as a window.</summary>
    /// <param name="batch">The begun geometry batch.</param>
    /// <param name="box">The dialog's panel.</param>
    /// <param name="softShadows">Whether it casts a shadow (<see cref="NineSliceUiSkin.SoftShadows"/>).</param>
    public static void DrawDialog(GeometryBatch batch, in RectangleF box, bool softShadows)
    {
        ArgumentNullException.ThrowIfNull(batch);
        Span<RectangleF> strips = stackalloc RectangleF[ShadowStrips];
        ShadowRects(in box, strips);
        for (int i = 0; softShadows && i < strips.Length; i++)
        {
            batch.FillRectangle(in strips[i], ShadowColor(i));
        }

        batch.FillRectangle(in box, UiPalette.GlassWindow);
        batch.DrawRectangle(in box, UiPalette.Hairline, 1f);
        batch.FillRectangle(new RectangleF(box.X, box.Y, box.Width, EmberHalf), UiPalette.EmberLight);
        batch.FillRectangle(new RectangleF(box.X, box.Y + EmberHalf, box.Width, EmberHalf), UiPalette.EmberDark);
    }

    // Three soft layers, widest and faintest last. Only what shows around the panel is filled, not the area under it.
    private const int ShadowLayers = 3;
    private const int ShadowStrips = ShadowLayers * 4;

    private static ColorRgba ShadowColor(int strip) => new(0, 0, 0, (strip / 4) switch { 0 => 60, 1 => 34, _ => 16 });

    private static void ShadowRects(in RectangleF panel, Span<RectangleF> strips)
    {
        ReadOnlySpan<float> spread = [4f, 8f, 14f];
        for (int layer = 0; layer < ShadowLayers; layer++)
        {
            float e = spread[layer];
            float left = panel.X - e;
            float top = panel.Y + ShadowOffsetY - e;
            float right = panel.Right + e;
            float bottom = panel.Bottom + ShadowOffsetY + e;
            int at = layer * 4;
            strips[at] = new RectangleF(left, top, right - left, MathF.Max(0f, panel.Y - top));
            strips[at + 1] = new RectangleF(left, panel.Bottom, right - left, bottom - panel.Bottom);
            float sideTop = MathF.Max(top, panel.Y);
            strips[at + 2] = new RectangleF(left, sideTop, panel.X - left, panel.Bottom - sideTop);
            strips[at + 3] = new RectangleF(panel.Right, sideTop, right - panel.Right, panel.Bottom - sideTop);
        }
    }

    private static void DrawShadow(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF panel)
    {
        if (!skin.SoftShadows)
        {
            return;
        }

        Span<RectangleF> strips = stackalloc RectangleF[ShadowStrips];
        ShadowRects(in panel, strips);
        for (int i = 0; i < strips.Length; i++)
        {
            if (strips[i].Width > 0f && strips[i].Height > 0f)
            {
                skin.DrawFill(spriteBatch, in strips[i], ShadowColor(i));
            }
        }
    }

    private static void DrawEmberLine(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF panel)
    {
        skin.DrawEdge(spriteBatch, in panel, UiSide.Top, EmberHalf, UiPalette.EmberLight);
        skin.DrawEdge(spriteBatch, new RectangleF(panel.X, panel.Y + EmberHalf, panel.Width, EmberHalf), UiSide.Top, EmberHalf, UiPalette.EmberDark);
    }
}
